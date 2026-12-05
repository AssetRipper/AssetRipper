using AssetRipper.IO.Endian;

namespace AssetRipper.IO.Files.BundleFiles.FileStream;

public sealed record class BlocksInfo
{
	public BlocksInfo()
	{
		UncompressedDataHash = new();
		StorageBlocks = Array.Empty<StorageBlock>();
	}

	public BlocksInfo(Hash128 uncompressedDataHash, StorageBlock[] storageBlocks)
	{
		UncompressedDataHash = uncompressedDataHash;
		StorageBlocks = storageBlocks;
	}

	public static BlocksInfo Read(EndianReader reader, BundleVersion version)
	{
		Hash128 hash = reader.ReadEndian<Hash128>();
		int count = reader.ReadInt32();
		if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / StorageBlock.GetSerializedSize(version))
		{
			throw new InvalidDataException($"Invalid storage block count: {count}.");
		}
		StorageBlock[] blocks = new StorageBlock[count];
		long end = 0;
		for (int i = 0; i < blocks.Length; i++)
		{
			StorageBlock block = StorageBlock.Read(reader, version, end);
			if (block.Offset < end)
			{
				throw new InvalidDataException($"Storage block {i} starts at {block.Offset}, before {end}.");
			}
			end = block.Offset + block.CompressedSize;
			blocks[i] = block;
		}
		if (reader.IsAlignArray)
		{
			reader.AlignStream();
		}
		return new BlocksInfo(hash, blocks);
	}

	public void Write(EndianWriter writer, BundleVersion version)
	{
		UncompressedDataHash.Write(writer);
		writer.Write(StorageBlocks.Length);
		foreach (StorageBlock block in StorageBlocks)
		{
			block.Write(writer, version);
		}
		if (writer.IsAlignArray)
		{
			writer.AlignStream();
		}
	}

	public Hash128 UncompressedDataHash { get; }
	public StorageBlock[] StorageBlocks { get; set; }
}
