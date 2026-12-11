using AssetRipper.IO.Endian;
using AssetRipper.IO.Files.BundleFiles;
using AssetRipper.IO.Files.BundleFiles.FileStream;
using AssetRipper.IO.Files.Streams.Smart;

namespace AssetRipper.IO.Files.Tests;

public class FileStreamTests
{
	[Test]
	[Arguments(BundleVersion.BF_260_340, "3.4.0")]
	[Arguments(BundleVersion.BF_350_4x, "4.2.0")]
	[Arguments(BundleVersion.BF_520a1, "5.2.0a1")]
	[Arguments(BundleVersion.BF_520aunk, "5.2.0a10")]
	[Arguments(BundleVersion.BF_520_x, "5.3.0f1")]
	[Arguments(BundleVersion.BF_520_x, "2018.4.40f1")]
	[Arguments(BundleVersion.BF_LargeFilesSupport, "2022.1.0f1")]
	[Arguments(BundleVersion.BF_LargeFilesSupport, "2022.1.10f1")]
	[Arguments(BundleVersion.BF_2022_2, "2022.2.0f1")]
	[Arguments(BundleVersion.BF_StorageBlockOffsets, "6000.7.0b2")]
	public async Task ReadIsSymmetricToWriteForEmptyBundle(BundleVersion bundleVersion, string unityVersion)
	{
		FileStreamBundleScheme scheme = new();
		FileStreamBundleFile bundle = MakeEmptyBundle(bundleVersion, unityVersion);
		using SmartStream stream = SmartStream.CreateMemory();

		bundle.Write(stream);
		long positionAfterWrite = stream.Position;
		stream.Position = 0;

		{
			await Assert.That(positionAfterWrite).IsGreaterThan(0);
			await Assert.That(scheme.CanRead(stream)).IsTrue();
		}

		FileStreamBundleFile readBundle = scheme.Read(stream, bundle.FilePath, bundle.Name);
		long positionAfterRead = stream.Position;

		{
			await Assert.That(readBundle.Header).IsEqualTo(bundle.Header);
			await Assert.That(positionAfterRead).IsEqualTo(positionAfterWrite);
		}
	}

	[Test]
	[Arguments(1)]
	[Arguments(2)]
	public async Task UnityFS9ReadsBlocksAtTheirStoredOffsets(int blockCount)
	{
		using SmartStream stream = SmartStream.CreateMemory();
		using EndianWriter writer = new(stream, EndianType.BigEndian);
		int metadataSize = 16 + 4 + 18 * blockCount + 4 + 22;
		new FileStreamBundleHeader
		{
			Version = BundleVersion.BF_StorageBlockOffsets,
			Flags = BundleFlags.BlocksAndDirectoryInfoCombined,
			UncompressedBlocksInfoSize = metadataSize,
			CompressedBlocksInfoSize = metadataSize,
		}.Write(writer);
		stream.Position = (stream.Position + 15) & ~15L;
		writer.Write(new byte[16]);
		writer.Write(blockCount);
		for (int i = 0; i < blockCount; i++)
		{
			writer.Write(2u);
			writer.Write(2u);
			writer.Write((ushort)0);
			writer.Write(2L + i * 4);
		}
		writer.Write(1);
		new FileStreamNode { Path = "x", Offset = 1, Size = 2 * blockCount - 1 }.Write(writer);
		writer.Write(new byte[] { 0, 0, 1, 2, 0, 0, 3, 4 });

		stream.Position = 0;
		using FileStreamBundleFile bundle = new();
		bundle.Read(stream);
		byte[] expected = blockCount == 1 ? [2] : [2, 3, 4];
		await Assert.That(bundle.ResourceFiles.Single().ToByteArray().SequenceEqual(expected)).IsTrue();
	}

	[Test]
	public async Task CompressTypeWorks()
	{
		FileStreamBundleHeader header = new();
		header.Flags = BundleFlags.BlockInfoNeedPaddingAtStart | BundleFlags.BlocksInfoAtTheEnd;
		await Assert.That(header.CompressionType).IsEqualTo(CompressionType.None);
		header.CompressionType = CompressionType.Lzma;

		{
			await Assert.That(header.CompressionType).IsEqualTo(CompressionType.Lzma);
			await Assert.That(header.Flags).IsEqualTo(BundleFlags.BlockInfoNeedPaddingAtStart | BundleFlags.BlocksInfoAtTheEnd | BundleFlags.CompressionBit1);
		}
		header.CompressionType = CompressionType.Lz4;

		{
			await Assert.That(header.CompressionType).IsEqualTo(CompressionType.Lz4);
			await Assert.That(header.Flags).IsEqualTo(BundleFlags.BlockInfoNeedPaddingAtStart | BundleFlags.BlocksInfoAtTheEnd | BundleFlags.CompressionBit2);
		}
	}

	[Test]
	[Arguments(BundleVersion.BF_2022_2, "00000004000000030002", 7L)]
	[Arguments(BundleVersion.BF_StorageBlockOffsets, "000000040000000300020000000100000008", 0x100000008L)]
	public async Task StorageBlockOffsetFollowsRecordVersion(BundleVersion version, string hex, long expectedOffset)
	{
		byte[] record = Convert.FromHexString(hex);
		using MemoryStream input = new(record);
		using EndianReader reader = new(input, EndianType.BigEndian);
		StorageBlock block = StorageBlock.Read(reader, version, implicitOffset: 7);
		await Assert.That(block.Offset).IsEqualTo(expectedOffset);

		using MemoryStream output = new();
		using EndianWriter writer = new(output, EndianType.BigEndian);
		block.Write(writer, version);
		await Assert.That(output.ToArray().SequenceEqual(record)).IsTrue();
	}

	[Test]
	[Arguments(BundleVersion.BF_2022_2, 32L)]
	[Arguments(BundleVersion.BF_StorageBlockOffsets, 40L)]
	public async Task BlockTableHonorsArrayAlignment(BundleVersion version, long expectedLength)
	{
		using MemoryStream stream = new();
		using AlignedWriter writer = new(stream);
		new BlocksInfo(new(), [new()]).Write(writer, version);
		await Assert.That(stream.Position).IsEqualTo(expectedLength);
		writer.Write(42);
		stream.Position = 0;
		using AlignedReader reader = new(stream);
		BlocksInfo.Read(reader, version);
		await Assert.That(reader.ReadInt32()).IsEqualTo(42);
	}

	private sealed class AlignedReader(Stream stream) : EndianReader(stream, EndianType.BigEndian, true);
	private sealed class AlignedWriter(Stream stream) : EndianWriter(stream, EndianType.BigEndian, true);

	private static FileStreamBundleFile MakeEmptyBundle(BundleVersion bundleVersion, string unityVersion)
	{
		FileStreamBundleFile bundle = new();
		FileStreamBundleHeader header = bundle.Header;
		header.Version = bundleVersion;
		header.UnityWebBundleVersion = "5.x.x";
		header.UnityWebMinimumRevision = unityVersion;
		return bundle;
	}
}
