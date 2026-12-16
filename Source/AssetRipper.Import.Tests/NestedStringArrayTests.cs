using AssetRipper.Assets.IO.Writing;
using AssetRipper.Import.Structure.Assembly.Serializable;
using AssetRipper.IO.Endian;
using AssetRipper.Primitives;
using AssetRipper.SerializationLogic;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Import.Tests;

/// <summary>
/// Tests for string arrays inside nested serializable classes.
/// </summary>
/// <remarks>
/// A nested class or struct is created with default field values before it is read, so the default of a string array
/// must already use the <see cref="Utf8String"/> storage that reading assigns.
/// </remarks>
internal class NestedStringArrayTests
{
	[Test]
	public async Task NestedStringArrayDefaultUsesUtf8StringStorage()
	{
		SerializableStructure inner = (SerializableStructure)new InnerType().CreateInstance(1, new UnityVersion(6000));

		await Assert.That(inner["texts"].CValue).IsTypeOf<Utf8String[]>();
	}

	[Test]
	public async Task StringArrayInANestedClassIsReadAndWrittenBack()
	{
		UnityVersion version = new(6000);
		SerializableStructure structure = new OuterType().CreateSerializableStructure();
		byte[] data = Convert.FromHexString("010000000400000061626364");
		EndianSpanReader reader = new(data, EndianType.LittleEndian);
		structure.Read(ref reader, version, default, ITypeResolver.Null);
		int position = reader.Position;

		SerializableStructure inner = (SerializableStructure)structure["inner"].AsAsset;
		using (Assert.Multiple())
		{
			await Assert.That(inner["texts"].AsStringArray.Single().String).IsEqualTo("abcd");
			await Assert.That(position).IsEqualTo(data.Length);
		}

		using MemoryStream stream = new();
		using AssetWriter writer = new(stream, AssetCreator.CreateCollection(version));
		structure.Write(writer);
		await Assert.That(stream.ToArray().SequenceEqual(data)).IsTrue();
	}

	private sealed class OuterType : SerializableType
	{
		public OuterType() : base("Example", PrimitiveType.Complex, "Outer")
		{
			Fields = [new(new InnerType(), 0, "inner", false)];
			MaxDepth = 2;
		}
	}

	private sealed class InnerType : SerializableType
	{
		public InnerType() : base("Example", PrimitiveType.Complex, "Inner")
		{
			Fields = [new(new StringType(), 1, "texts", false)];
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