namespace AssetRipper.IO.Files.SerializedFiles.Parser;

/// <summary>
/// Maps a data component to its owner GameObject in the same serialized file.
/// </summary>
public readonly record struct DataComponentOwner(long FileID, long OwnerFileID);
