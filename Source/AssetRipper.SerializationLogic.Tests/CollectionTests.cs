namespace AssetRipper.SerializationLogic.Tests;

public class CollectionTests
{
	private class CustomMonoBehaviourWithListField : UnityEngine.MonoBehaviour
	{
		public List<string>? listOfStrings;
	}

	[Serializable]
	private class ClassWithArrayFields
	{
		public int[]? singleDimensional1;
		public int[][]? jagged1;
		public int[,]? multidimensional1;
		public UnityEngine.Object[]? singleDimensional2;
		public UnityEngine.Object[][]? jagged2;
		public UnityEngine.Object[,]? multidimensional2;
	}

	[Test]
	public async Task JaggedAndMultidimensionalArraysAreNotSerialized()
	{
		SerializableType serializableType = SerializableTypes.Create<ClassWithArrayFields>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(2);
		SerializableType.Field field = serializableType.Fields[0];
		await Assert.That(field.Name).IsEqualTo(nameof(ClassWithArrayFields.singleDimensional1));
		await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Int);
		await Assert.That(field.ArrayDepth).IsEqualTo(1);
		await Assert.That(serializableType.Fields[1].Name).IsEqualTo(nameof(ClassWithArrayFields.singleDimensional2));
		await Assert.That(serializableType.Fields[1].Type.Type).IsEqualTo(PrimitiveType.Complex);
		await Assert.That(serializableType.Fields[1].ArrayDepth).IsEqualTo(1);
	}

	[Test]
	public async Task ResolutionForUnityTypesWorksAsExpected()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithListField>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		SerializableType.Field field = serializableType.Fields[0];
		{
			await Assert.That(field.Name).IsEqualTo(nameof(CustomMonoBehaviourWithListField.listOfStrings));
			await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.String);
			await Assert.That(field.ArrayDepth).IsEqualTo(1);
		}
	}
}
