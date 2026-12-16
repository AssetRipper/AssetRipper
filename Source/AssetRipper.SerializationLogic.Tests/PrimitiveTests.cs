using AssetRipper.Primitives;

namespace AssetRipper.SerializationLogic.Tests;

public class PrimitiveTests
{
	[Serializable]
	private class ClassWithLongField
	{
		public long value;
	}

	[Test]
	[Arguments("4.4", false)]
	[Arguments("5.3", false)]
	[Arguments("5.9", false)]
	[Arguments("2017.1", true)]
	public async Task LongIntegerSerializationStartedWithUnity2017(string version, bool serialize)
	{
		// https://github.com/AssetRipper/AssetRipper/issues/647
		SerializableType serializableType = SerializableTypes.Create<ClassWithLongField>(UnityVersion.Parse(version));
		if (serialize)
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
			SerializableType.Field field = serializableType.Fields[0];
			{
				await Assert.That(field.Name).IsEqualTo(nameof(ClassWithLongField.value));
				await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Long);
				await Assert.That(field.ArrayDepth).IsEqualTo(0);
			}
		}
		else
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(0);
		}
	}

	[Serializable]
	private class ClassWithVolatileField
	{
		public volatile bool value;
	}

	[Test]
	public async Task DeserializationSupportsVolatileFields()
	{
		SerializableType serializableType = SerializableTypes.Create<ClassWithVolatileField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		SerializableType.Field field = serializableType.Fields[0];
		{
			await Assert.That(field.Name).IsEqualTo(nameof(ClassWithVolatileField.value));
			await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Bool);
			await Assert.That(field.ArrayDepth).IsEqualTo(0);
		}
	}
}
