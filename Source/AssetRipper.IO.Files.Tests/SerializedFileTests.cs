using AssetRipper.IO.Endian;
using AssetRipper.IO.Files.ResourceFiles;
using AssetRipper.IO.Files.SerializedFiles;
using AssetRipper.IO.Files.SerializedFiles.Parser;
using AssetRipper.IO.Files.SerializedFiles.Parser.TypeTrees;
using AssetRipper.IO.Files.Streams.Smart;

namespace AssetRipper.IO.Files.Tests;

internal class SerializedFileTests
{
	[Test]
	[CombinedDataSources]
	public async Task WritingSerializedFileDoesNotThrow([MethodDataSource(nameof(GetFormatVersions))] FormatVersion generation)
	{
		await Assert.That(() =>
		{
			SerializedFileBuilder builder = new() { Generation = generation };
			SerializedFile file = builder.Build();
			using SmartStream stream = SmartStream.CreateMemory();
			file.Write(stream);
		}).ThrowsNothing();
	}

	[Test]
	[CombinedDataSources]
	public async Task WrittenSerializedFileCanBeRead([MethodDataSource(nameof(GetFormatVersions))] FormatVersion generation)
	{
		SerializedFileBuilder builder = new() { Generation = generation };
		SerializedFile file = builder.Build();
		using SmartStream stream = SmartStream.CreateMemory();
		file.Write(stream);
		stream.Flush();
		stream.Position = 0;
		await Assert.That(SerializedFileScheme.Default.CanRead(stream)).IsTrue();
	}

	[Test]
	[CombinedDataSources]
	public async Task ReadingAndWritingAreConsistent([MethodDataSource(nameof(GetFormatVersions))] FormatVersion generation)
	{
		SerializedFileBuilder builder = new() { Generation = generation };
		SerializedFile original = builder.Build();
		await AssertReadingAndWritingAreConsistent(original);
	}

	private static async Task AssertReadingAndWritingAreConsistent(SerializedFile original)
	{
		SerializedFile read;
		{
			using SmartStream stream = SmartStream.CreateMemory();
			original.Write(stream);
			stream.Flush();
			stream.Position = 0;
			read = SerializedFileScheme.Default.Read(stream, original.FilePath, original.Name);
		}

		// Copy FilePath and Name from original to read for comparison since they are not written to the stream
		read.FilePath = original.FilePath;
		read.Name = original.Name;


		{
			await Assert.That(read.Generation).IsEqualTo(original.Generation);
			await Assert.That(read.Version).IsEqualTo(original.Version);
			await Assert.That(read.Platform).IsEqualTo(original.Platform);
			await Assert.That(read.EndianType).IsEqualTo(original.EndianType);
			await Assert.That(read.Flags).IsEqualTo(original.Flags);
			await Assert.That(read.Dependencies.ToArray().SequenceEqual(original.Dependencies.ToArray())).IsTrue();
			await Assert.That(read.Objects.ToArray().SequenceEqual(original.Objects.ToArray())).IsTrue();
			await Assert.That(read.ScriptTypes.ToArray().SequenceEqual(original.ScriptTypes.ToArray())).IsTrue();
			await Assert.That(read.Types.ToArray().SequenceEqual(original.Types.ToArray())).IsTrue();
			await Assert.That(read.RefTypes.SequenceEqual(original.RefTypes)).IsTrue();
			await Assert.That(read.SharedSubtrees.ToArray().SequenceEqual(original.SharedSubtrees.ToArray())).IsTrue();
			await Assert.That(read.DataComponentOwners.ToArray().SequenceEqual(original.DataComponentOwners.ToArray())).IsTrue();
			await Assert.That(read.DataComponentPrefabFields.ToArray().SequenceEqual(original.DataComponentPrefabFields.ToArray())).IsTrue();
			await Assert.That(read.UserInformation).IsEqualTo(original.UserInformation);
		}
	}

	[Test]
	public async Task ConstructedSerializedFileCanBeWrittenAndReadCorrectly()
	{
		SerializedFileBuilder builder = new()
		{
			Generation = FormatVersion.LargeFilesSupport,
			Version = new(6000, 1, 0),
			Platform = BuildTarget.StandaloneWin64Player,
			EndianType = EndianType.LittleEndian,
			HasTypeTree = false,
		};
		SerializedType type = new()
		{
			TypeID = 1,
			IsStrippedType = false,
			ScriptTypeIndex = -1,
		};
		ObjectInfo obj = new(type)
		{
			FileID = 1,
			SerializedTypeIndex = 0,
			ObjectData = new Random(42).NextBytes(100),
		};
		builder.Types.Add(type);
		builder.Objects.Add(obj);

		SerializedFile original = builder.Build();
		await AssertReadingAndWritingAreConsistent(original);
	}

	[Test]
	[Arguments(FormatVersion.ExtractedTypeTreeSupport, 23u)]
	[Arguments(FormatVersion.IndependentTypeTreeVersion, 32u)]
	[Arguments(FormatVersion.ManagedReferenceRegistryFrame, 32u)]
	[Arguments(FormatVersion.SharedSubtreeSupport, 33u)]
	[Arguments(FormatVersion.DataComponentOwners, 34u)]
	[Arguments(FormatVersion.DataComponentHideFlagsInPayload, 35u)]
	public async Task InlineAndExtractedTreesPreserveTheFollowingMetadata(FormatVersion generation, uint blobVersion)
	{
		SerializedFileBuilder builder = new() { Generation = generation, HasTypeTree = true, UserInformation = "tail" };
		SerializedType type = new() { TypeID = 1, ScriptTypeIndex = -1, TypeDependencies = [0] };
		type.OldType.BlobVersion = blobVersion;
		type.OldType.ContentHash = new(1, 2, 3, 4);
		type.OldType.Nodes.Add(new("int", "Base", 0, false) { TypeStrOffset = 0x800000DE, NameStrOffset = 0x80000037 });
		builder.Types.Add(type);
		SerializedTypeReference external = new() { TypeID = -1, ClassName = "Data", Namespace = "Game", AsmName = "Assembly-CSharp" };
		external.OldType.ContentHash = new(4, 3, 2, 1);
		builder.RefTypes.Add(external);
		builder.Objects.Add(new(type) { ObjectData = [42] });
		await AssertReadingAndWritingAreConsistent(builder.Build());
	}

	[Test]
	[Arguments(FormatVersion.DataComponentOwners, "")]
	[Arguments(FormatVersion.DataComponentPrefabFields, "010000000807060504030201D4C3B2A10200000011100F0E0D0C0B0A191817161514131221201F1E1D1C1B1A")]
	[Arguments(FormatVersion.DataComponentHideFlagsInPayload, "0100000008070605040302010200000011100F0E0D0C0B0A191817161514131221201F1E1D1C1B1A")]
	public async Task DataComponentTablesMatchOnDiskLayout(FormatVersion generation, string prefabTable)
	{
		byte[] metadata = Convert.FromHexString(
			"373030302E302E30623200" + // Unity version
			"1300000000" + // Platform and type tree flag
			"000000000000000000000000000000000000000000000000" + // Six empty tables
			"78000100000000000807060504030201FFFFFFFFFFFFFFFF" + prefabTable);
		using SmartStream stream = CreateSerializedFile(generation, metadata, metadata.Length);

		SerializedFile read = SerializedFileScheme.Default.Read(stream, "", "");
		await Assert.That(read.UserInformation.ToString()).IsEqualTo("x");
		await Assert.That(read.DataComponentOwners.ToArray().SequenceEqual([new(0x0102030405060708, -1)])).IsTrue();
		if (generation >= FormatVersion.DataComponentPrefabFields)
		{
			uint hideFlags = generation == FormatVersion.DataComponentPrefabFields ? 0xA1B2C3D4 : 0;
			await Assert.That(read.DataComponentPrefabFields.ToArray().SequenceEqual(
				[new(0x0102030405060708, 2, 0x0A0B0C0D0E0F1011, 0x1213141516171819, 0x1A1B1C1D1E1F2021, hideFlags)])).IsTrue();
		}
		else
		{
			await Assert.That(read.DataComponentPrefabFields.Length).IsEqualTo(0);
		}

		using SmartStream rewritten = SmartStream.CreateMemory();
		read.Write(rewritten);
		await Assert.That(rewritten.ToArray().SequenceEqual(stream.ToArray())).IsTrue();
	}

	[Test]
	public async Task DataComponentCountCannotUseBytesOutsideMetadata()
	{
		byte[] metadata = Convert.FromHexString(
			"373030302E302E306232001300000000000000000000000000000000000000000000000000000000" +
			"78000100000000000807060504030201FFFFFFFFFFFFFFFF");
		using SmartStream stream = CreateSerializedFile(FormatVersion.DataComponentOwners, metadata, metadata.Length - 1);
		await Assert.That(() => SerializedFileScheme.Default.Read(stream, "", "")).Throws<InvalidDataException>();
	}

	private static SmartStream CreateSerializedFile(FormatVersion generation, byte[] metadata, int metadataSize)
	{
		const int headerSize = 48;
		int dataOffset = (headerSize + metadata.Length + 15) & ~15;
		SmartStream stream = SmartStream.CreateMemory();
		new SerializedFileHeader
		{
			Version = generation,
			MetadataSize = metadataSize,
			FileSize = dataOffset,
			DataOffset = dataOffset,
		}.Write(stream);
		stream.Write(metadata);
		stream.Write(new byte[dataOffset - headerSize - metadata.Length]);
		stream.Position = 0;
		return stream;
	}

	[Test]
	public async Task SharedSubtreeUsesLocalHashIndexAndPreservesFieldIdentity()
	{
		SerializedFileBuilder builder = new() { Generation = FormatVersion.SharedSubtreeSupport, HasTypeTree = true };
		TypeTree shared = new() { BlobVersion = 33, ContentHash = new(4, 3, 2, 1) };
		shared.Nodes.Add(new("AABB", "Base", 0, false) { TypeStrOffset = 0x80000000, NameStrOffset = 0x80000037 });
		shared.Nodes.Add(new("int", "size", 1, false) { TypeStrOffset = 0x800000DE, NameStrOffset = 0x8000031B, Index = 1 });
		builder.SharedSubtrees.Add(new() { ContentHash = new(1, 2, 3, 4) });
		builder.SharedSubtrees.Add(shared);
		SerializedType type = new() { TypeID = 1, ScriptTypeIndex = -1 };
		type.OldType.BlobVersion = 33;
		type.OldType.SubtreeHashes = [shared.ContentHash];
		type.OldType.Nodes.Add(new("GameObject", "Base", 0, false) { TypeStrOffset = 0x800000AC, NameStrOffset = 0x80000037 });
		type.OldType.Nodes.Add(new("AABB", "data", 1, false) { TypeStrOffset = 0x80000000, NameStrOffset = 0x8000006A, TypeFlags = 0x20, Index = 1 });
		builder.Types.Add(type);

		using SmartStream stream = SmartStream.CreateMemory();
		builder.Build().Write(stream);
		stream.Position = 0;
		SerializedFile read = SerializedFileScheme.Default.Read(stream, "", "");
		TypeTree tree = read.Types[0].OldType;
		await Assert.That(tree.Nodes.Count).IsEqualTo(2);
		await Assert.That(tree.GetExpandedNodes().Select(n => (n.Name, (int)n.Level, n.Index))
			.SequenceEqual([("Base", 0, 0), ("data", 1, 1), ("size", 2, 2)])).IsTrue();
		await AssertReadingAndWritingAreConsistent(read);
	}

	[Test]
	[CombinedDataSources]
	public async Task SerializeFileHeaderReadingMatchesWriting([MethodDataSource(nameof(GetFormatVersions))] FormatVersion generation)
	{
		SerializedFileHeader header = new()
		{
			Version = generation,
			MetadataSize = 256,//arbitrary number greater than 0
		};
		using MemoryStream stream = new();
		using (EndianWriter writer = new(stream, EndianType.BigEndian))
		{
			header.Write(writer);
		}
		stream.Flush();
		await Assert.That(stream.Position).IsGreaterThan(0);
		stream.Position = 0;
		SerializedFileHeader readHeader = new();
		using (EndianReader reader = new(stream, EndianType.BigEndian))
		{
			readHeader.Read(reader);
		}


		{
			await Assert.That(stream.Position).IsEqualTo(stream.Length);
			await Assert.That(readHeader).IsEqualTo(header);
		}
	}

	[Test]
	public async Task ResolvingExternalBlobDoesNotInlineItOnWrite()
	{
		SerializedFileBuilder builder = new() { Generation = FormatVersion.ExtractedTypeTreeSupport, HasTypeTree = true };
		SerializedType type = new() { TypeID = 1, ScriptTypeIndex = -1 };
		type.OldType.ContentHash = new(0x04030201, 0, 0, 0);
		builder.Types.Add(type);
		SerializedFile file = builder.Build();
		using SmartStream original = SmartStream.CreateMemory();
		file.Write(original);

		byte[] blob = Convert.FromHexString("6D687474170000000100000000000000" +
			"01000000DE000080370000800400000000000000000000000000000000000000");
		using ResourceFile resource = new(blob, "", "01020304000000000000000000000000");
		file.ResolveExternalTypeTrees(new Dictionary<string, ResourceFile> { [resource.Name] = resource });
		await Assert.That(type.OldType.GetExpandedNodes().Single().Type).IsEqualTo("int");
		using SmartStream rewritten = SmartStream.CreateMemory();
		file.Write(rewritten);
		await Assert.That(rewritten.ToArray().SequenceEqual(original.ToArray())).IsTrue();
	}

	public static FormatVersion[] GetFormatVersions() => Enum.GetValues<FormatVersion>();
}
