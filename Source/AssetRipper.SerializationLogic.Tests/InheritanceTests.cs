namespace AssetRipper.SerializationLogic.Tests;

public class InheritanceTests
{
	[Serializable]
	private class ClassWithLongField
	{
		public long value;
	}

	[Serializable]
	private class DerivedClassWithNewField : ClassWithLongField
	{
		public new float value;
	}

	[Test]
	public async Task DeserializationSupportsFieldsWithSameName()
	{
		SerializableType serializableType = SerializableTypes.Create<DerivedClassWithNewField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(2);
		SerializableType.Field field1 = serializableType.Fields[0];
		SerializableType.Field field2 = serializableType.Fields[1];
		{
			await Assert.That(field1.Name).IsEqualTo(field2.Name);

			await Assert.That(field1.Name).IsEqualTo(nameof(ClassWithLongField.value));
			await Assert.That(field1.Type.Type).IsEqualTo(PrimitiveType.Long);
			await Assert.That(field1.ArrayDepth).IsEqualTo(0);

			await Assert.That(field2.Name).IsEqualTo(nameof(DerivedClassWithNewField.value));
			await Assert.That(field2.Type.Type).IsEqualTo(PrimitiveType.Single);
			await Assert.That(field2.ArrayDepth).IsEqualTo(0);
		}
	}

	[Serializable]
	private class BaseClassWithSelfField
	{
		public int baseField;
		public BaseClassWithSelfField? nonSerializedField;
	}

	[Serializable]
	private class DerivedClassWithBaseClassField : BaseClassWithSelfField
	{
		public BaseClassWithSelfField? serializedField;
	}

	[Test]
	public async Task FieldWhoseTypeIsBaseShouldBeSerialized()
	{
		SerializableType serializableType = SerializableTypes.Create<DerivedClassWithBaseClassField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(2);
	}

	private class BaseClassWithoutSerializableAttribute
	{
		public int baseField;
	}

	[Serializable]
	private class DerivedClassWithSerializableAttribute : BaseClassWithoutSerializableAttribute
	{
		public int derivedField;
	}

	[Test]
	public async Task FieldsFromBaseTypesAreStillSerializedEvenWithoutSerializableAttributeOnBaseType()
	{
		SerializableType serializableType = SerializableTypes.Create<DerivedClassWithSerializableAttribute>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(2);
	}
}
