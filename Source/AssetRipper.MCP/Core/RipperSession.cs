using AssetRipper.Assets;
using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Assets.Metadata;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.PrimaryContent;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Import.Logging;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.IO.Files;
using AssetRipper.Processing;

namespace AssetRipper.MCP.Core;

public readonly record struct ReverseReferenceEntry(
	string FieldPath,
	IUnityObjectBase SourceAsset);

/// <summary>
/// Holds the loaded Unity game session, settings, and lazily built reverse-dependency index.
/// </summary>
public sealed class RipperSession
{
	private readonly object _stateLock = new();
	private readonly object _indexLock = new();
	private GameData? _gameData;
	private string[] _loadedPaths = [];
	private Dictionary<(AssetCollection Collection, long PathId), List<ReverseReferenceEntry>>? _reverseIndex;

	public FullConfiguration Settings { get; }

	public RipperSession(bool loadPersistedSettings = true)
	{
		Settings = new FullConfiguration();
		if (loadPersistedSettings)
		{
			try
			{
				Settings.LoadFromDefaultPath();
			}
			catch (Exception ex)
			{
				Logger.Warning(LogCategory.General, $"Could not load persisted settings; using defaults: {ex.Message}");
			}
		}
	}

	public bool IsLoaded
	{
		get
		{
			lock (_stateLock)
			{
				return _gameData is not null;
			}
		}
	}

	public IReadOnlyList<string> LoadedPaths
	{
		get
		{
			lock (_stateLock)
			{
				return _loadedPaths;
			}
		}
	}

	public GameData RequireLoaded()
	{
		lock (_stateLock)
		{
			return _gameData ?? throw new InvalidOperationException("No game files are currently loaded. Call load_game first and wait for the job to succeed.");
		}
	}

	public GameData? TryGetGameData()
	{
		lock (_stateLock)
		{
			return _gameData;
		}
	}

	public void Reset()
	{
		lock (_stateLock)
		{
			if (_gameData is not null)
			{
				_gameData = null;
				_loadedPaths = [];
				InvalidateReverseIndex();
				GC.Collect();
				Logger.Info(LogCategory.General, "Session data was reset.");
			}
		}
	}

	public string LoadAndProcess(IReadOnlyList<string> paths, CancellationToken cancellationToken, Action<string> reportStatus)
	{
		if (paths.Count == 0)
		{
			throw new ArgumentException("At least one file or directory path must be provided.", nameof(paths));
		}

		List<string> normalizedPaths = new(paths.Count);
		foreach (string rawPath in paths)
		{
			if (string.IsNullOrWhiteSpace(rawPath))
			{
				continue;
			}

			string fullPath = Path.GetFullPath(rawPath.Trim());
			if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
			{
				throw new FileNotFoundException($"Input path does not exist: {fullPath}", fullPath);
			}
			normalizedPaths.Add(fullPath);
		}

		if (normalizedPaths.Count == 0)
		{
			throw new ArgumentException("No valid input paths were provided.", nameof(paths));
		}

		cancellationToken.ThrowIfCancellationRequested();
		reportStatus("Resetting previous session...");
		Reset();

		cancellationToken.ThrowIfCancellationRequested();
		reportStatus("Loading and processing game files...");
		Settings.LogConfigurationValues();

		ExportHandler handler = new(Settings);
		GameData loaded = handler.LoadAndProcess(normalizedPaths, LocalFileSystem.Instance);

		cancellationToken.ThrowIfCancellationRequested();

		lock (_stateLock)
		{
			_gameData = loaded;
			_loadedPaths = normalizedPaths.ToArray();
			InvalidateReverseIndex();
		}

		int collectionCount = 0;
		int assetCount = 0;
		foreach (AssetCollection collection in loaded.GameBundle.FetchAssetCollections())
		{
			collectionCount++;
			assetCount += collection.Count;
		}

		int failedCount = CountFailedFiles(loaded.GameBundle);
		int sceneCount = loaded.GameBundle.Scenes.Count();
		string backend = loaded.AssemblyManager.ScriptingBackend.ToString();

		return $"Loaded {normalizedPaths.Count} input path(s): {collectionCount} collections, {assetCount} assets, {sceneCount} scenes, {failedCount} failed files, ScriptingBackend={backend}.";
	}

	public string ExportUnityProject(string outputDirectory, CancellationToken cancellationToken, Action<string> reportStatus)
	{
		GameData gameData = RequireLoaded();
		string fullPath = ValidateAndPrepareExportDirectory(outputDirectory);

		cancellationToken.ThrowIfCancellationRequested();
		reportStatus($"Exporting Unity project to {fullPath}...");

		ExportHandler handler = new(Settings);
		handler.Export(gameData, fullPath, LocalFileSystem.Instance);

		return $"Exported Unity project to '{fullPath}'.";
	}

	public string ExportPrimaryContent(string outputDirectory, CancellationToken cancellationToken, Action<string> reportStatus)
	{
		GameData gameData = RequireLoaded();
		string fullPath = ValidateAndPrepareExportDirectory(outputDirectory);

		cancellationToken.ThrowIfCancellationRequested();
		reportStatus($"Exporting primary content to {fullPath}...");

		Settings.ExportRootPath = fullPath;
		PrimaryContentExporter.CreateDefault(gameData, Settings).Export(gameData.GameBundle, Settings, LocalFileSystem.Instance);

		return $"Exported primary content to '{fullPath}'.";
	}

	/// <summary>
	/// Follows native AssetRipper headless policy: rejects empty paths and top-level
	/// Desktop/Documents/Downloads folders, and clears existing non-empty output directories.
	/// </summary>
	public static string ValidateAndPrepareExportDirectory(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			throw new ArgumentException("Export directory path cannot be empty.", nameof(path));
		}

		string fullPath = Path.GetFullPath(path.Trim());
		string trimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		string directoryName = Path.GetFileName(trimmed);
		if (directoryName is "Desktop" or "Documents" or "Downloads")
		{
			throw new InvalidOperationException($"Export path '{fullPath}' is a protected system directory.");
		}

		if (Directory.Exists(fullPath) && Directory.EnumerateFileSystemEntries(fullPath).Any())
		{
			Logger.Info(LogCategory.Export, $"Deleting existing non-empty export directory (native policy): {fullPath}");
			Directory.Delete(fullPath, recursive: true);
		}

		Directory.CreateDirectory(fullPath);
		return fullPath;
	}

	public IReadOnlyList<ReverseReferenceEntry> GetReferencers(IUnityObjectBase target)
	{
		GameData gameData = RequireLoaded();
		Dictionary<(AssetCollection, long), List<ReverseReferenceEntry>> index = GetOrBuildReverseIndex(gameData);
		return index.TryGetValue((target.Collection, target.PathID), out List<ReverseReferenceEntry>? list)
			? list
			: [];
	}

	private Dictionary<(AssetCollection, long), List<ReverseReferenceEntry>> GetOrBuildReverseIndex(GameData gameData)
	{
		lock (_indexLock)
		{
			if (_reverseIndex is not null)
			{
				return _reverseIndex;
			}

			Logger.Info(LogCategory.General, "Building reverse dependency index...");
			Dictionary<(AssetCollection, long), List<ReverseReferenceEntry>> built = new();

			foreach (AssetCollection collection in gameData.GameBundle.FetchAssetCollections())
			{
				foreach (IUnityObjectBase asset in collection)
				{
					foreach ((string fieldPath, PPtr pptr) in asset.FetchDependencies())
					{
						if (pptr.IsNull)
						{
							continue;
						}

						IUnityObjectBase? target = asset.Collection.TryGetAsset(pptr);
						if (target is null)
						{
							continue;
						}

						(AssetCollection, long) key = (target.Collection, target.PathID);
						if (!built.TryGetValue(key, out List<ReverseReferenceEntry>? refs))
						{
							refs = new List<ReverseReferenceEntry>();
							built[key] = refs;
						}
						refs.Add(new ReverseReferenceEntry(fieldPath, asset));
					}
				}
			}

			_reverseIndex = built;
			Logger.Info(LogCategory.General, $"Reverse dependency index built ({built.Count} referenced assets).");
			return built;
		}
	}

	private void InvalidateReverseIndex()
	{
		lock (_indexLock)
		{
			_reverseIndex = null;
		}
	}

	private static int CountFailedFiles(Bundle bundle)
	{
		int count = bundle.FailedFiles.Count;
		foreach (Bundle child in bundle.Bundles)
		{
			count += CountFailedFiles(child);
		}
		return count;
	}
}
