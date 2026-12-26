using AssetRipper.AssemblyDumper.Utils;
using AssetRipper.Tpk;
using AssetRipper.Tpk.TypeTrees;
using System.Diagnostics;

namespace AssetRipper.AssemblyDumper.Passes;

internal static class Pass000_ProcessTpk
{
	private static UnityVersion MinimumVersion { get; } = new UnityVersion(3, 5, 0);

	public static void IntitializeSharedState(string tpkPath)
	{
		TpkTypeTreeBlob blob = ReadAndProcessTpkFile(tpkPath);
		Console.WriteLine($"\tCreation time: {blob.CreationTime.ToLocalTime()}");
		Dictionary<int, VersionedList<UniversalClass>> classes = new();
		foreach (TpkClassInformation classInfo in blob.ClassInformation)
		{
			int id = classInfo.ID;

			if (id is 129) // PlayerSettings
			{
				continue;
			}

			VersionedList<UniversalClass> classList = new();
			classes.Add(id, classList);
			for (int i = 0; i < classInfo.Classes.Count; i++)
			{
				KeyValuePair<UnityVersion, TpkUnityClass?> pair = classInfo.Classes[i];
				if (pair.Value is not null)
				{
					UniversalClass universalClass = UniversalClass.FromTpkUnityClass(pair.Value, id, blob.StringBuffer, blob.NodeBuffer);
					if (classList.Count > 0 && UniversalNodeComparer.Equals(classList[^1].Value, universalClass))
					{
						//The class is identical to the previous version, so we don't need to add it again.
						continue;
					}
					classList.Add(pair.Key, universalClass);
				}
				else
				{
					classList.Add(pair.Key, null);
				}
			}
		}
		UnityVersion[] usedVersions = blob.Versions.Where(v => v >= MinimumVersion).ToArray();
		SharedState.Initialize(usedVersions, classes, WriteTpkFile(blob));
	}

	private static TpkTypeTreeBlob ReadAndProcessTpkFile(string tpkPath)
	{
		TpkTypeTreeBlob blob = ReadTpkFile(tpkPath);
		RemoveUnity500BetaVersions(blob);
		Dictionary<UnityVersion, UnityVersion> versionRedirectDictionary = MakeVersionRedirectDictionary(blob.Versions);
		for (int i = blob.ClassInformation.Count - 1; i >= 0; i--)
		{
			TpkClassInformation classInfo = blob.ClassInformation[i];

			if (IsUnacceptable(classInfo.ID) || HasNoDataAfterMinimumVersion(classInfo))
			{
				blob.ClassInformation.RemoveAt(i);
			}
		}
		foreach (TpkClassInformation classInfo in blob.ClassInformation)
		{
			int i = 0;
			while (i < classInfo.Classes.Count)
			{
				KeyValuePair<UnityVersion, TpkUnityClass?> pair = classInfo.Classes[i];
				UnityVersion version = versionRedirectDictionary[pair.Key];
				if (version == MinimumVersion && i < classInfo.Classes.Count - 1 && versionRedirectDictionary[classInfo.Classes[i + 1].Key] == MinimumVersion)
				{
					//Delete. This TpkUnityClass conflicts with the next one because they're both redirected to the minimum version.
					classInfo.Classes.RemoveAt(i);
				}
				else
				{
					classInfo.Classes[i] = new(version, pair.Value);
					i++;
				}
			}

			while (classInfo.Classes.Count > 0 && classInfo.Classes[0].Value is null)
			{
				classInfo.Classes.RemoveAt(0);
			}
			Debug.Assert(classInfo.Classes.Count > 0, $"Class {classInfo.ID} has no data after processing.");
		}
		return blob;

		static bool IsUnacceptable(int typeId) => typeId is >= 100000 and <= 100011;

		static bool HasNoDataAfterMinimumVersion(TpkClassInformation info)
		{
			KeyValuePair<UnityVersion, TpkUnityClass?> lastPair = info.Classes[info.Classes.Count - 1];
			return lastPair.Key < MinimumVersion && lastPair.Value is null;
		}
	}

	private static TpkTypeTreeBlob ReadTpkFile(string path)
	{
		TpkDataBlob blob = TpkFile.FromFile(path).GetDataBlob();
		return blob is TpkTypeTreeBlob typeTreeBlob
			? typeTreeBlob
			: throw new NotSupportedException($"Blob cannot be type {blob.GetType()}");
	}

	private static byte[] WriteTpkFile(TpkTypeTreeBlob blob)
	{
		return TpkFile.FromBlob(blob, TpkCompressionType.Brotli).WriteToMemory();
	}

	private static void RemoveUnity500BetaVersions(TpkTypeTreeBlob blob)
	{
		// Unity 5.0.0 beta versions have a bunch of weird changes, so AssetRipper doesn't support that narrow version range.
		blob.Versions.RemoveAll(IsUnity500AlphaOrBeta);
		Debug.Assert(!blob.Versions.Any(IsUnity500AlphaOrBeta), "Unity 5.0.0 beta versions were not removed from the TPK file.");
		UnityVersion firstUnity500 = blob.Versions.FirstOrDefault(IsUnity500);
		NormalizeUnity500Versions(blob.CommonString.VersionInformation, firstUnity500);
		foreach (TpkClassInformation classInfo in blob.ClassInformation)
		{
			NormalizeUnity500Versions(classInfo.Classes, firstUnity500);
		}

		static bool IsUnity500(UnityVersion version) => version.Equals(5, 0, 0);

		static bool IsUnity500AlphaOrBeta(UnityVersion version) => IsUnity500(version) && version.Type is UnityVersionType.Alpha or UnityVersionType.Beta;

		static void NormalizeUnity500Versions<T>(List<KeyValuePair<UnityVersion, T>> list, UnityVersion firstUnity500)
		{
			int i = 0;
			bool removedPrerelease = false;
			while (i < list.Count)
			{
				KeyValuePair<UnityVersion, T> pair = list[i];
				if (IsUnity500AlphaOrBeta(pair.Key))
				{
					if (i + 1 < list.Count && IsUnity500(list[i + 1].Key))
					{
						list.RemoveAt(i);
						removedPrerelease = true;
					}
					else
					{
						list[i] = new(firstUnity500, pair.Value);
						removedPrerelease = false;
						i++;
					}
				}
				else
				{
					// Use the replacement value for the removed prerelease range.
					if (removedPrerelease)
					{
						list[i] = new(firstUnity500, pair.Value);
						removedPrerelease = false;
					}
					i++;
				}
			}
			Debug.Assert(!list.Any(pair => IsUnity500AlphaOrBeta(pair.Key)), "Unity 5.0.0 beta versions were not removed from the TPK file.");
		}
	}

	private static Dictionary<UnityVersion, UnityVersion> MakeVersionRedirectDictionary(List<UnityVersion> list)
	{
		Dictionary<UnityVersion, UnityVersion> dict = new();

		UnityVersion first = list.First(v => v >= MinimumVersion);
		dict.Add(first, first.StripType());

		int firstIndex = list.IndexOf(first);
		for (int i = 0; i < firstIndex; i++)
		{
			dict.Add(list[i], MinimumVersion);
		}
		for (int i = firstIndex + 1; i < list.Count; i++)
		{
			UnityVersion previous = list[i - 1];
			UnityVersion current = list[i];
			if (current.Major != previous.Major)
			{
				dict.Add(current, current.StripMinor());
			}
			else if (current.Minor != previous.Minor)
			{
				dict.Add(current, current.StripBuild());
			}
			else if (current.Build != previous.Build)
			{
				dict.Add(current, current.StripType());
			}
			else if (current.Type != previous.Type)
			{
				dict.Add(current, current.StripTypeNumber());
			}
			else
			{
				dict.Add(current, current);
			}
		}
		return dict;
	}
}
