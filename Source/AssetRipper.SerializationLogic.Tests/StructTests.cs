using AsmResolver.PE.DotNet.Metadata.Tables;
using AssetRipper.Primitives;

namespace AssetRipper.SerializationLogic.Tests;

public class StructTests
{
	[Serializable]
	private struct StructWithIntField
	{
		public int value;
	}

	[Test]
	public async Task DeserializationSupportsStructsWithIntField()
	{
		SerializableType serializableType = SerializableTypes.Create<StructWithIntField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		SerializableType.Field field = serializableType.Fields[0];
		{
			await Assert.That(field.Name).IsEqualTo(nameof(StructWithIntField.value));
			await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Int);
			await Assert.That(field.ArrayDepth).IsEqualTo(0);
		}
	}

	[Serializable]
	private unsafe struct StructWithFixedSizeBuffer
	{
		public fixed int values[4];
	}

	[Test]
	public async Task DeserializationSupportsStructsWithFixedSizeBuffer()
	{
		SerializableType serializableType = SerializableTypes.Create<StructWithFixedSizeBuffer>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		SerializableType.Field field = serializableType.Fields[0];
		{
			await Assert.That(field.Name).IsEqualTo(nameof(StructWithFixedSizeBuffer.values));
			await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Int);
			await Assert.That(field.ArrayDepth).IsEqualTo(1);
		}
	}

	[Serializable]
	private class ClassWithStructField
	{
		public StructWithIntField value;
	}

	[Test]
	[Arguments("4.4", false)]
	[Arguments("4.6", true)]
	public async Task StructSerializationStartedWithUnity4_5(string version, bool serialize)
	{
		// https://github.com/AssetRipper/AssetRipper/issues/1534
		SerializableType serializableType = SerializableTypes.Create<ClassWithStructField>(UnityVersion.Parse(version));
		if (serialize)
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
			SerializableType.Field field = serializableType.Fields[0];
			{
				await Assert.That(field.Name).IsEqualTo(nameof(ClassWithStructField.value));
				await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Complex);
				await Assert.That(field.ArrayDepth).IsEqualTo(0);
			}
		}
		else
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(0);
		}
	}

	[Test]
	[Arguments(typeof(UnityEngine.Vector2))]
	[Arguments(typeof(UnityEngine.Vector3))]
	[Arguments(typeof(UnityEngine.Vector4))]
	[Arguments(typeof(UnityEngine.Rect))]
	[Arguments(typeof(UnityEngine.RectInt))]
	[Arguments(typeof(UnityEngine.Quaternion))]
	[Arguments(typeof(UnityEngine.Matrix4x4))]
	[Arguments(typeof(UnityEngine.Color))]
	[Arguments(typeof(UnityEngine.Color32))]
	[Arguments(typeof(UnityEngine.LayerMask))]
	[Arguments(typeof(UnityEngine.Bounds))]
	[Arguments(typeof(UnityEngine.BoundsInt))]
	[Arguments(typeof(UnityEngine.Vector3Int))]
	[Arguments(typeof(UnityEngine.Vector2Int))]
	public async Task DeserializationSupportsEngineStructsWithoutSerializableAttributeOnUnity4(Type type)
	{
		TypeDefinition typeDefinition = SerializableClassGenerator.CreateEmptySerializableClass();
		FieldDefinition fieldDefinition = new("engineStructField", FieldAttributes.Public, new FieldSignature(ReferenceAssemblies.GetType(type).ToTypeSignature()));
		typeDefinition.Fields.Add(fieldDefinition);

		SerializableType serializableType = SerializableTypes.Create(typeDefinition, new(4));
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
	}
}
