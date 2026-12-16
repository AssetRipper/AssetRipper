namespace AssetRipper.SerializationLogic.Tests;

public class PPtrTests
{
	internal class DerivedObject : UnityEngine.Object
	{
	}

	internal class CustomMonoBehaviourWithObjectField : UnityEngine.MonoBehaviour
	{
		public UnityEngine.Object? pptr;
	}

	internal class CustomMonoBehaviourWithDerivedObjectField : UnityEngine.MonoBehaviour
	{
		public DerivedObject? pptr;
	}

	internal class CustomMonoBehaviourWithMonoBehaviourField : UnityEngine.MonoBehaviour
	{
		public UnityEngine.Object? pptr;
	}

	internal abstract class GenericAbstractMonoBehaviour<T> : UnityEngine.MonoBehaviour
	{
	}

	internal class NonGenericDerivedMonoBehaviour : GenericAbstractMonoBehaviour<int>
	{
	}

	internal class CustomMonoBehaviourWithNonGenericDerivedMonoBehaviourField : UnityEngine.MonoBehaviour
	{
		public NonGenericDerivedMonoBehaviour? pptr;
	}

	internal class CustomMonoBehaviourWithGenericAbstractMonoBehaviourField : UnityEngine.MonoBehaviour
	{
		public GenericAbstractMonoBehaviour<int>? pptr;
	}

	[Test]
	[Arguments(typeof(CustomMonoBehaviourWithObjectField))]
	[Arguments(typeof(CustomMonoBehaviourWithDerivedObjectField))]
	[Arguments(typeof(CustomMonoBehaviourWithMonoBehaviourField))]
	[Arguments(typeof(CustomMonoBehaviourWithNonGenericDerivedMonoBehaviourField))]
	[Arguments(typeof(CustomMonoBehaviourWithGenericAbstractMonoBehaviourField))]
	public async Task DeserializationSupportsPPtrFields(Type type)
	{
		SerializableType serializableType = SerializableTypes.Create(type);
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		SerializableType.Field field = serializableType.Fields[0];
		{
			await Assert.That(field.Type).IsEqualTo(SerializablePointerType.Shared);
			await Assert.That(field.ArrayDepth).IsEqualTo(0);
		}
	}
}
