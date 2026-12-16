using AssetRipper.Primitives;

namespace AssetRipper.SerializationLogic.Tests;

public class GenericTests
{
	[Serializable]
	private class TestGenericClass<T>
	{
		public List<T>? listOfT;
	}

	private class CustomMonoBehaviourWithGenericField : UnityEngine.MonoBehaviour
	{
		public TestGenericClass<string>? testGenericClass;
	}

	[Test]
	public async Task DeserializationSupportsGenericTypes()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithGenericField>();

		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		SerializableType.Field field = serializableType.Fields[0];
		{
			await Assert.That(field.Name).IsEqualTo(nameof(CustomMonoBehaviourWithGenericField.testGenericClass));
			await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Complex);
			await Assert.That(field.ArrayDepth).IsEqualTo(0);
			await Assert.That(field.Type.Fields.Count).IsEqualTo(1);
		}
		SerializableType.Field subField = field.Type.Fields[0];
		{
			await Assert.That(subField.Name).IsEqualTo(nameof(TestGenericClass<>.listOfT));
			await Assert.That(subField.Type.Type).IsEqualTo(PrimitiveType.String);
			await Assert.That(subField.ArrayDepth).IsEqualTo(1);
		}
	}

	[Test]
	[Arguments("2019.4", false)]
	[Arguments("2020.1.0a3", true)]
	public async Task GenericInstanceSerializationStartedWithUnity2020(string version, bool serialize)
	{
		// https://github.com/AssetRipper/AssetRipper/issues/1792
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithGenericField>(UnityVersion.Parse(version));
		if (serialize)
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
			SerializableType.Field field = serializableType.Fields[0];
			{
				await Assert.That(field.Name).IsEqualTo(nameof(CustomMonoBehaviourWithGenericField.testGenericClass));
				await Assert.That(field.Type.Type).IsEqualTo(PrimitiveType.Complex);
				await Assert.That(field.ArrayDepth).IsEqualTo(0);
			}
		}
		else
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(0);
		}
	}
}
