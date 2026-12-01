using AssetRipper.IO.Endian;

namespace AssetRipper.IO.Files.BundleFiles.FileStream;

/// <summary>
/// Contains compression information about a block<br/>
/// Blocks are similar to chunk structure in that it contains a data blob but without file entries
/// </summary>
public sealed record class StorageBlock
{
	private static bool HasOffset(BundleVersion version) => version >= BundleVersion.BF_StorageBlockOffsets;

	internal static int GetSerializedSize(BundleVersion version) => 2 * sizeof(uint) + sizeof(ushort) + (HasOffset(version) ? sizeof(long) : 0);

	public static StorageBlock Read(EndianReader reader, BundleVersion version, long implicitOffset)
	{
		return new()
		{
			UncompressedSize = reader.ReadUInt32(),
			CompressedSize = reader.ReadUInt32(),
			Flags = (StorageBlockFlags)reader.ReadUInt16(),
			Offset = HasOffset(version) ? reader.ReadInt64() : implicitOffset,
		};
	}

	public void Write(EndianWriter writer, BundleVersion version)
	{
		writer.Write(UncompressedSize);
		writer.Write(CompressedSize);
		writer.Write((ushort)Flags);
		if (HasOffset(version))
		{
			writer.Write(Offset);
		}
	}

	public uint UncompressedSize { get; private set; }
	public uint CompressedSize { get; private set; }
	public StorageBlockFlags Flags { get; private set; }
	public long Offset { get; private set; }
	public CompressionType CompressionType
	{
		get
		{
			return Flags.CompressionType;
		}
		private set
		{
			Flags = Flags.WithCompressionType(value);
		}
	}
}
