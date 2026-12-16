namespace AssetRipper.IO.Files.SerializedFiles.Parser;

/// <summary>
/// An on-disk prefab fields row for a data component. Unity ignores these rows in format 28.
/// </summary>
/// <param name="FileID">The data component in this file.</param>
/// <param name="CorrespondingSourceOwnerFileIndex">Zero for this file, otherwise a one-based index into the externals list.</param>
/// <param name="CorrespondingSourceOwnerPathID">The source data component's owner GameObject.</param>
/// <param name="PrefabInstanceFileID">The prefab instance in this file.</param>
/// <param name="PrefabAssetFileID">The prefab asset in this file.</param>
/// <param name="HideFlags">Only stored in the metadata in format 28.</param>
public readonly record struct DataComponentPrefabFields(long FileID, int CorrespondingSourceOwnerFileIndex,
	long CorrespondingSourceOwnerPathID, long PrefabInstanceFileID, long PrefabAssetFileID, uint HideFlags = 0);
