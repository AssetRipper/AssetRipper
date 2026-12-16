namespace AssetRipper.SerializationLogic.Tests;

public class AbstractTests
{
	[Serializable]
	private abstract class AbstractSerializableClass
	{
		public int value;
	}

	[Serializable]
	private class ClassWithAbstractField
	{
		public AbstractSerializableClass? value;
	}

	[Test]
	public async Task FieldsWithAbstractTypesShouldNotBeSerialized()
	{
		SerializableType serializableType = SerializableTypes.Create<ClassWithAbstractField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(0);
	}

	[Serializable]
	private class ClassWithAbstractListField
	{
		public AbstractSerializableClass? value;
	}

	[Test]
	public async Task ListFieldsWithAbstractTypesShouldNotBeSerialized()
	{
		SerializableType serializableType = SerializableTypes.Create<ClassWithAbstractListField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(0);
	}
}
