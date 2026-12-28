using AssetRipper.Export.Configuration;
using AssetRipper.Import.Configuration;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.Primitives;
using AssetRipper.Processing.Configuration;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace AssetRipper.MCP.Tools;

[McpServerToolType]
public sealed class ConfigurationAndExportTools(RipperSession session, JobManager jobs)
{
	[McpServerTool(Name = "get_settings", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Settings")]
	[Description("Returns current Import, Processing, and Export settings along with all valid enum options.")]
	public SettingsSnapshotDto GetSettings()
	{
		return BuildSnapshot(session.Settings);
	}

	[McpServerTool(Name = "update_settings", ReadOnly = false, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Update Settings")]
	[Description("Updates one or more AssetRipper Import, Processing, or Export settings. Note: changes to Import/Processing settings take effect on the next load_game; Export settings take effect immediately on the next export.")]
	public SettingsUpdateResultDto UpdateSettings(
		// ImportSettings
		[Description("Import: ScriptContentLevel (Level0, Level1, Level2, Level3, Level4).")]
		string? scriptContentLevel = null,
		[Description("Import: StreamingAssetsMode (Ignore, Extract).")]
		string? streamingAssetsMode = null,
		[Description("Import: DefaultVersion string (e.g. '2022.3.10f1' or '' to clear).")]
		string? defaultVersion = null,
		[Description("Import: TargetVersion string (experimental, e.g. '2022.3.10f1' or '' to clear).")]
		string? targetVersion = null,
		// ProcessingSettings
		[Description("Processing: EnablePrefabOutlining.")]
		bool? enablePrefabOutlining = null,
		[Description("Processing: EnableStaticMeshSeparation.")]
		bool? enableStaticMeshSeparation = null,
		[Description("Processing: EnableAssetDeduplication.")]
		bool? enableAssetDeduplication = null,
		[Description("Processing: RemoveNullableAttributes.")]
		bool? removeNullableAttributes = null,
		[Description("Processing: PublicizeAssemblies.")]
		bool? publicizeAssemblies = null,
		[Description("Processing: BundledAssetsExportMode (GroupByAssetType, GroupByBundleName, DirectExport).")]
		string? bundledAssetsExportMode = null,
		// ExportSettings
		[Description("Export: AudioExportFormat (Yaml, Native, Default, PreferWav).")]
		string? audioExportFormat = null,
		[Description("Export: ImageExportFormat (Bmp, Exr, Hdr, Jpeg, Png, Tga).")]
		string? imageExportFormat = null,
		[Description("Export: LightmapTextureExportFormat (Yaml, Image).")]
		string? lightmapTextureExportFormat = null,
		[Description("Export: ScriptExportMode (Decompiled, DllExportWithRenaming, DllExportWithoutRenaming, Hybrid).")]
		string? scriptExportMode = null,
		[Description("Export: ScriptLanguageVersion (AutoExperimental, AutoSafe, CSharp1..CSharp12, Latest).")]
		string? scriptLanguageVersion = null,
		[Description("Export: ScriptTypesFullyQualified.")]
		bool? scriptTypesFullyQualified = null,
		[Description("Export: ShaderExportMode (Dummy, Yaml, Disassembly, Decompile).")]
		string? shaderExportMode = null,
		[Description("Export: SpriteExportMode (Yaml, Native, Texture2D).")]
		string? spriteExportMode = null,
		[Description("Export: TextExportMode (Bytes, Txt, Parse).")]
		string? textExportMode = null,
		[Description("Export: ExportUnreadableAssets.")]
		bool? exportUnreadableAssets = null,
		[Description("Export: PreferOriginalTextureExtension.")]
		bool? preferOriginalTextureExtension = null,
		[Description("Export: SaveSettingsToDisk.")]
		bool? saveSettingsToDisk = null,
		[Description("Export: LanguageCode (optional localization code).")]
		string? languageCode = null,
		[Description("If true, persist settings immediately to AssetRipper.Settings.json (default false).")]
		bool persistNow = false)
	{
		if (jobs.HasActiveJob)
		{
			throw new InvalidOperationException("Cannot update settings while a load or export job is running.");
		}

		FullConfiguration cfg = session.Settings;
		List<string> updated = [];
		bool reloadRecommended = false;

		if (scriptContentLevel is not null)
		{
			cfg.ImportSettings.ScriptContentLevel = ParseEnum<ScriptContentLevel>(scriptContentLevel, nameof(scriptContentLevel));
			updated.Add(nameof(ImportSettings.ScriptContentLevel));
			reloadRecommended = true;
		}
		if (streamingAssetsMode is not null)
		{
			cfg.ImportSettings.StreamingAssetsMode = ParseEnum<StreamingAssetsMode>(streamingAssetsMode, nameof(streamingAssetsMode));
			updated.Add(nameof(ImportSettings.StreamingAssetsMode));
			reloadRecommended = true;
		}
		if (defaultVersion is not null)
		{
			cfg.ImportSettings.DefaultVersion = ParseUnityVersion(defaultVersion);
			updated.Add(nameof(ImportSettings.DefaultVersion));
			reloadRecommended = true;
		}
		if (targetVersion is not null)
		{
			cfg.ImportSettings.TargetVersion = ParseUnityVersion(targetVersion);
			updated.Add(nameof(ImportSettings.TargetVersion));
			reloadRecommended = true;
		}

		if (enablePrefabOutlining.HasValue)
		{
			cfg.ProcessingSettings.EnablePrefabOutlining = enablePrefabOutlining.Value;
			updated.Add(nameof(ProcessingSettings.EnablePrefabOutlining));
			reloadRecommended = true;
		}
		if (enableStaticMeshSeparation.HasValue)
		{
			cfg.ProcessingSettings.EnableStaticMeshSeparation = enableStaticMeshSeparation.Value;
			updated.Add(nameof(ProcessingSettings.EnableStaticMeshSeparation));
			reloadRecommended = true;
		}
		if (enableAssetDeduplication.HasValue)
		{
			cfg.ProcessingSettings.EnableAssetDeduplication = enableAssetDeduplication.Value;
			updated.Add(nameof(ProcessingSettings.EnableAssetDeduplication));
			reloadRecommended = true;
		}
		if (removeNullableAttributes.HasValue)
		{
			cfg.ProcessingSettings.RemoveNullableAttributes = removeNullableAttributes.Value;
			updated.Add(nameof(ProcessingSettings.RemoveNullableAttributes));
			reloadRecommended = true;
		}
		if (publicizeAssemblies.HasValue)
		{
			cfg.ProcessingSettings.PublicizeAssemblies = publicizeAssemblies.Value;
			updated.Add(nameof(ProcessingSettings.PublicizeAssemblies));
			reloadRecommended = true;
		}
		if (bundledAssetsExportMode is not null)
		{
			cfg.ProcessingSettings.BundledAssetsExportMode = ParseEnum<BundledAssetsExportMode>(bundledAssetsExportMode, nameof(bundledAssetsExportMode));
			updated.Add(nameof(ProcessingSettings.BundledAssetsExportMode));
			reloadRecommended = true;
		}

		if (audioExportFormat is not null)
		{
			cfg.ExportSettings.AudioExportFormat = ParseEnum<AudioExportFormat>(audioExportFormat, nameof(audioExportFormat));
			updated.Add(nameof(ExportSettings.AudioExportFormat));
		}
		if (imageExportFormat is not null)
		{
			cfg.ExportSettings.ImageExportFormat = ParseEnum<ImageExportFormat>(imageExportFormat, nameof(imageExportFormat));
			updated.Add(nameof(ExportSettings.ImageExportFormat));
		}
		if (lightmapTextureExportFormat is not null)
		{
			cfg.ExportSettings.LightmapTextureExportFormat = ParseEnum<LightmapTextureExportFormat>(lightmapTextureExportFormat, nameof(lightmapTextureExportFormat));
			updated.Add(nameof(ExportSettings.LightmapTextureExportFormat));
		}
		if (scriptExportMode is not null)
		{
			cfg.ExportSettings.ScriptExportMode = ParseEnum<ScriptExportMode>(scriptExportMode, nameof(scriptExportMode));
			updated.Add(nameof(ExportSettings.ScriptExportMode));
		}
		if (scriptLanguageVersion is not null)
		{
			cfg.ExportSettings.ScriptLanguageVersion = ParseEnum<ScriptLanguageVersion>(scriptLanguageVersion, nameof(scriptLanguageVersion));
			updated.Add(nameof(ExportSettings.ScriptLanguageVersion));
		}
		if (scriptTypesFullyQualified.HasValue)
		{
			cfg.ExportSettings.ScriptTypesFullyQualified = scriptTypesFullyQualified.Value;
			updated.Add(nameof(ExportSettings.ScriptTypesFullyQualified));
		}
		if (shaderExportMode is not null)
		{
			cfg.ExportSettings.ShaderExportMode = ParseEnum<ShaderExportMode>(shaderExportMode, nameof(shaderExportMode));
			updated.Add(nameof(ExportSettings.ShaderExportMode));
		}
		if (spriteExportMode is not null)
		{
			cfg.ExportSettings.SpriteExportMode = ParseEnum<SpriteExportMode>(spriteExportMode, nameof(spriteExportMode));
			updated.Add(nameof(ExportSettings.SpriteExportMode));
		}
		if (textExportMode is not null)
		{
			cfg.ExportSettings.TextExportMode = ParseEnum<TextExportMode>(textExportMode, nameof(textExportMode));
			updated.Add(nameof(ExportSettings.TextExportMode));
		}
		if (exportUnreadableAssets.HasValue)
		{
			cfg.ExportSettings.ExportUnreadableAssets = exportUnreadableAssets.Value;
			updated.Add(nameof(ExportSettings.ExportUnreadableAssets));
		}
		if (preferOriginalTextureExtension.HasValue)
		{
			cfg.ExportSettings.PreferOriginalTextureExtension = preferOriginalTextureExtension.Value;
			updated.Add(nameof(ExportSettings.PreferOriginalTextureExtension));
		}
		if (saveSettingsToDisk.HasValue)
		{
			cfg.ExportSettings.SaveSettingsToDisk = saveSettingsToDisk.Value;
			updated.Add(nameof(ExportSettings.SaveSettingsToDisk));
		}
		if (languageCode is not null)
		{
			cfg.ExportSettings.LanguageCode = string.IsNullOrWhiteSpace(languageCode) ? null : languageCode.Trim();
			updated.Add(nameof(ExportSettings.LanguageCode));
		}

		bool saved = false;
		if (persistNow || cfg.SaveSettingsToDisk)
		{
			cfg.SaveToDefaultPath();
			saved = true;
		}

		return new SettingsUpdateResultDto(
			true,
			updated,
			saved,
			reloadRecommended && session.IsLoaded,
			BuildSnapshot(cfg));
	}

	[McpServerTool(Name = "reset_settings", ReadOnly = false, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Reset Settings")]
	[Description("Resets Import, Processing, and Export settings back to AssetRipper default values.")]
	public SettingsSnapshotDto ResetSettings()
	{
		if (jobs.HasActiveJob)
		{
			throw new InvalidOperationException("Cannot reset settings while a load or export job is running.");
		}

		session.Settings.ImportSettings = new ImportSettings();
		session.Settings.ProcessingSettings = new ProcessingSettings();
		session.Settings.ExportSettings = new ExportSettings();
		return BuildSnapshot(session.Settings);
	}

	[McpServerTool(Name = "export_unity_project", ReadOnly = false, Idempotent = false, Destructive = true, OpenWorld = false, Title = "Export Unity Project (Async)")]
	[Description("Starts an asynchronous job to export the loaded game as a full Unity project to outputDirectory. Follows native AssetRipper headless policy (existing non-empty target directory will be cleared). Returns jobId immediately; poll get_job_status.")]
	public JobSummaryDto ExportUnityProject(
		[Description("Target directory path where the exported Unity project will be written.")]
		string outputDirectory)
	{
		_ = session.RequireLoaded();
		if (string.IsNullOrWhiteSpace(outputDirectory))
		{
			throw new ArgumentException("outputDirectory cannot be empty.", nameof(outputDirectory));
		}

		string fullPath = Path.GetFullPath(outputDirectory.Trim());
		return jobs.StartExclusiveJob(
			kind: "ExportUnityProject",
			targetPaths: [fullPath],
			work: (ct, reportStatus) => Task.FromResult(session.ExportUnityProject(fullPath, ct, reportStatus)));
	}

	[McpServerTool(Name = "export_primary_content", ReadOnly = false, Idempotent = false, Destructive = true, OpenWorld = false, Title = "Export Primary Content (Async)")]
	[Description("Starts an asynchronous job to export primary asset files (textures, audio, models, text, etc.) without full Unity project scaffolding. Follows native AssetRipper headless policy (existing non-empty target directory will be cleared). Returns jobId immediately; poll get_job_status.")]
	public JobSummaryDto ExportPrimaryContent(
		[Description("Target directory path where primary content files will be written.")]
		string outputDirectory)
	{
		_ = session.RequireLoaded();
		if (string.IsNullOrWhiteSpace(outputDirectory))
		{
			throw new ArgumentException("outputDirectory cannot be empty.", nameof(outputDirectory));
		}

		string fullPath = Path.GetFullPath(outputDirectory.Trim());
		return jobs.StartExclusiveJob(
			kind: "ExportPrimaryContent",
			targetPaths: [fullPath],
			work: (ct, reportStatus) => Task.FromResult(session.ExportPrimaryContent(fullPath, ct, reportStatus)));
	}

	private static SettingsSnapshotDto BuildSnapshot(FullConfiguration cfg)
	{
		ImportSettings imp = cfg.ImportSettings;
		ProcessingSettings proc = cfg.ProcessingSettings;
		ExportSettings exp = cfg.ExportSettings;

		Dictionary<string, IReadOnlyList<string>> enums = new(StringComparer.Ordinal)
		{
			[nameof(ImportSettings.ScriptContentLevel)] = Enum.GetNames<ScriptContentLevel>(),
			[nameof(ImportSettings.StreamingAssetsMode)] = Enum.GetNames<StreamingAssetsMode>(),
			[nameof(ProcessingSettings.BundledAssetsExportMode)] = Enum.GetNames<BundledAssetsExportMode>(),
			[nameof(ExportSettings.AudioExportFormat)] = Enum.GetNames<AudioExportFormat>(),
			[nameof(ExportSettings.ImageExportFormat)] = Enum.GetNames<ImageExportFormat>(),
			[nameof(ExportSettings.LightmapTextureExportFormat)] = Enum.GetNames<LightmapTextureExportFormat>(),
			[nameof(ExportSettings.ScriptExportMode)] = Enum.GetNames<ScriptExportMode>(),
			[nameof(ExportSettings.ScriptLanguageVersion)] = Enum.GetNames<ScriptLanguageVersion>(),
			[nameof(ExportSettings.ShaderExportMode)] = Enum.GetNames<ShaderExportMode>(),
			[nameof(ExportSettings.SpriteExportMode)] = Enum.GetNames<SpriteExportMode>(),
			[nameof(ExportSettings.TextExportMode)] = Enum.GetNames<TextExportMode>(),
		};

		return new SettingsSnapshotDto(
			new ImportSettingsDto(
				imp.ScriptContentLevel.ToString(),
				imp.StreamingAssetsMode.ToString(),
				imp.DefaultVersion.ToString(),
				imp.TargetVersion.ToString()),
			new ProcessingSettingsDto(
				proc.EnablePrefabOutlining,
				proc.EnableStaticMeshSeparation,
				proc.EnableAssetDeduplication,
				proc.RemoveNullableAttributes,
				proc.PublicizeAssemblies,
				proc.BundledAssetsExportMode.ToString()),
			new ExportSettingsDto(
				exp.AudioExportFormat.ToString(),
				exp.ImageExportFormat.ToString(),
				exp.LightmapTextureExportFormat.ToString(),
				exp.ScriptExportMode.ToString(),
				exp.ScriptLanguageVersion.ToString(),
				exp.ScriptTypesFullyQualified,
				exp.ShaderExportMode.ToString(),
				exp.SpriteExportMode.ToString(),
				exp.TextExportMode.ToString(),
				exp.ExportUnreadableAssets,
				exp.PreferOriginalTextureExtension,
				exp.SaveSettingsToDisk,
				exp.LanguageCode),
			enums,
			"Import and Processing settings apply during load_game; Export settings apply during export_unity_project and export_primary_content.");
	}

	private static TEnum ParseEnum<TEnum>(string raw, string paramName) where TEnum : struct, Enum
	{
		if (Enum.TryParse(raw.Trim(), ignoreCase: true, out TEnum parsed) && Enum.IsDefined(parsed))
		{
			return parsed;
		}

		string valid = string.Join(", ", Enum.GetNames<TEnum>());
		throw new ArgumentException($"Invalid value '{raw}' for {paramName}. Allowed values: {valid}.", paramName);
	}

	private static UnityVersion ParseUnityVersion(string raw)
	{
		string trimmed = raw.Trim();
		if (string.IsNullOrEmpty(trimmed) || trimmed is "0" or "0.0.0" or "0.0.0a0")
		{
			return default;
		}

		return UnityVersion.Parse(trimmed);
	}
}
