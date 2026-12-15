using AsmResolver.DotNet;
using AssetRipper.Import.Structure.Assembly.Serializable;
using AssetRipper.Assets.IO.Writing;
using AssetRipper.Import.Structure.Assembly.TypeTrees;
using AssetRipper.IO.Endian;
using AssetRipper.IO.Files.SerializedFiles.Parser.TypeTrees;
using AssetRipper.Primitives;
using AssetRipper.SerializationLogic;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Import.Tests;

internal class SerializableStructureTests
{
	private class MonoBehaviourWithSerializeReferenceObject : UnityEngine.MonoBehaviour
	{
		[UnityEngine.SerializeReference]
		public UnityEngine.GameObject? gameObject = null;

		public int after = 0;
	}

	[Test]
	public async Task SerializeReferenceUnityObjectReadsAsPointer()
	{
		UnityVersion version = new(6000, 0, 67);
		ModuleDefinition module = ModuleDefinition.FromFile(typeof(MonoBehaviourWithSerializeReferenceObject).Assembly.Location);
		TypeDefinition type = module.GetAllTypes().Single(type => type.FullName == typeof(MonoBehaviourWithSerializeReferenceObject).FullName);
		FieldSerializer serializer = new(version, module.RuntimeContext);
		if (!serializer.TryCreateSerializableType(type, out SerializableType? serializableType, out string? failureReason))
		{
			throw new InvalidOperationException(failureReason);
		}

		SerializableStructure structure = serializableType.CreateSerializableStructure();
		byte[] data = Convert.FromHexString("01000000020000000000000003000000");
		EndianSpanReader reader = new(data, EndianType.LittleEndian);
		structure.Read(ref reader, version, default, ITypeResolver.Null);
		int position = reader.Position;
		await Assert.That(structure["gameObject"].AsPPtr.FileID).IsEqualTo(1);
		await Assert.That(structure["gameObject"].AsPPtr.PathID).IsEqualTo(2);
		await Assert.That(structure["after"].AsInt32).IsEqualTo(3);
		await Assert.That(position).IsEqualTo(data.Length);

		using MemoryStream stream = new();
		using AssetWriter writer = new(stream, AssetCreator.CreateCollection(version));
		structure.Write(writer);
		await Assert.That(stream.ToArray().SequenceEqual(data)).IsTrue();
	}

	[Test]
	public async Task StringValuesUseUtf8StringStorage()
	{
		SerializableStructure structure = new StringStorageType().CreateSerializableStructure();
		byte[] data = Convert.FromHexString("0100000061000000010000000400000061626364");
		EndianSpanReader reader = new(data, EndianType.LittleEndian);
		structure.Read(ref reader, new UnityVersion(6000), default, ITypeResolver.Null);
		await Assert.That(structure["text"].CValue).IsTypeOf<Utf8String>();
		await Assert.That(structure["text"].AsString.String).IsEqualTo("a");
		await Assert.That(structure["texts"].CValue).IsTypeOf<Utf8String[]>();
		await Assert.That(structure["texts"].AsStringArray[0].String).IsEqualTo("abcd");

		using MemoryStream stream = new();
		using AssetWriter writer = new(stream, AssetCreator.CreateCollection(new UnityVersion(6000)));
		structure.Write(writer);
		await Assert.That(stream.ToArray().SequenceEqual(data)).IsTrue();
	}

	[Test]
	public async Task NestedStringArraysUseUtf8StringStorage()
	{
		SerializableType stringType = new StringType();
		SerializableType type = new StringArrayArrayStorageType(stringType);
		SerializableStructure structure = type.CreateSerializableStructure();
		byte[] data = Convert.FromHexString("0100000001000000010000007A000000");
		EndianSpanReader reader = new(data, EndianType.LittleEndian);
		structure.Read(ref reader, new UnityVersion(6000), default, ITypeResolver.Null);

		await Assert.That(structure["texts"].CValue).IsTypeOf<Utf8String[][]>();
		await Assert.That(structure["texts"].AsStringArrayArray[0][0].String).IsEqualTo("z");
	}

	[Test]
	public async Task RegistryFramePrecedesTheMarkedFieldAndPreservesNullRecords()
	{
		TypeTree tree = new();
		tree.Nodes.Add(new("MonoBehaviour", "Base", 0, false));
		tree.Nodes.Add(new("int", "before", 1, false));
		tree.Nodes.Add(new("int", "after", 1, false) { TypeFlags = 0x10 });
		TypeTreeNodeStruct.TryMakeFromTypeTree(tree, out TypeTreeNodeStruct root);
		SerializableStructure structure = SerializableTreeType.FromRootNode(root).CreateSerializableStructure();
		byte[] data = Convert.FromHexString("0B000000" + "0300000018000000" + "0000000001000000" + "FEFFFFFFFFFFFFFFFFFFFFFF00000000" + "16000000");
		UnityVersion version = new(6000, 7);
		EndianSpanReader reader = new(data, EndianType.LittleEndian);
		structure.Read(ref reader, version, default, ITypeResolver.Null);
		await Assert.That(structure["before"].AsInt32).IsEqualTo(11);
		await Assert.That(structure["after"].AsInt32).IsEqualTo(22);
		SerializableStructure entry = (SerializableStructure)structure["references"].AsStructure["RefIds"].AsAssetArray.Single();
		await Assert.That(entry["rid"].AsInt64).IsEqualTo(-2);

		using MemoryStream stream = new();
		using AssetWriter writer = new(stream, AssetCreator.CreateCollection(version));
		structure.Write(writer);
		await Assert.That(stream.ToArray().SequenceEqual(data)).IsTrue();
	}

	[Test]
	public async Task LeadingRegistryLayoutPreservesTheOriginalScriptLayout()
	{
		SerializableType script = new ScriptWithReferences();
		SerializableType leading = script.WithLeadingManagedReferenceRegistry();

		await Assert.That(leading.Fields.Select(f => f.Name).SequenceEqual(["references", "first", "second"])).IsTrue();
		await Assert.That(script.Fields.Select(f => f.Name).SequenceEqual(["first", "second", "references"])).IsTrue();
		await Assert.That((leading.FullName, leading.MaxDepth, leading.Version, leading.FlowMappedInYaml))
			.IsEqualTo((script.FullName, script.MaxDepth, script.Version, script.FlowMappedInYaml));
	}

	private sealed class ScriptWithReferences : SerializableType
	{
		public ScriptWithReferences() : base("Example", PrimitiveType.Complex, "Script")
		{
			Fields = [new(ManagedReferenceTypes.ManagedReference, 0, "first", false),
				new(ManagedReferenceTypes.ManagedReference, 0, "second", false), ManagedReferenceTypes.RegistryField];
			MaxDepth = ManagedReferenceTypes.Registry.MaxDepth + 1;
		}

		public override int Version => 2;
		public override bool FlowMappedInYaml => true;
	}

	[Test]
	public async Task SphericalHarmonicsL2CanBeRead()
	{
		// https://github.com/AssetRipper/AssetRipper/issues/1970
		SerializableType serializableType = new ParentType();
		await Assert.That(serializableType.Fields).Count().IsEqualTo(1);
		SerializableStructure structure = serializableType.CreateSerializableStructure();
		byte[] data = new byte[27 * sizeof(float)];
		EndianSpanReader reader = new(data, EndianType.LittleEndian);
		structure.Read(ref reader, new UnityVersion(6000), default, ITypeResolver.Null);
		await Assert.That(reader.Position).IsEqualTo(data.Length);
	}

	private class ParentType : SerializableType
	{
		public ParentType() : base("Namespace", PrimitiveType.Complex, "Name")
		{
			Fields = [new Field(new SphericalHarmonicsType(), 0, "field", false)];
			MaxDepth = 1;
		}
	}

	private class SphericalHarmonicsType : SerializableType
	{
		public SphericalHarmonicsType() : base("UnityEngine.Rendering", PrimitiveType.Complex, "SphericalHarmonicsL2")
		{
			// Even though its fields are serialized, they don't show up in our algorithm as they are private and have no SerializeField attribute.
			MaxDepth = 0;
		}
	}

	private sealed class StringStorageType : SerializableType
	{
		public StringStorageType() : base("Example", PrimitiveType.Complex, "StringStorage")
		{
			SerializableType stringType = new StringType();
			Fields = [new(stringType, 0, "text", false), new(stringType, 1, "texts", false)];
			MaxDepth = 1;
		}
	}
	private sealed class StringArrayArrayStorageType : SerializableType
	{
		public StringArrayArrayStorageType(SerializableType stringType) : base("Example", PrimitiveType.Complex, "StringArrayArrayStorage")
		{
			Fields = [new(stringType, 2, "texts", false)];
			MaxDepth = 1;
		}
	}

	private sealed class StringType : SerializableType
	{
		public StringType() : base(null, PrimitiveType.String, "string")
		{
			MaxDepth = 0;
		}
	}
}
