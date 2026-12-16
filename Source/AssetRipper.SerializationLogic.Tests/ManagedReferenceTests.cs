using AssetRipper.Primitives;

namespace AssetRipper.SerializationLogic.Tests;

public class ManagedReferenceTests
{
	private class CustomMonoBehaviourWithPublicFields : UnityEngine.MonoBehaviour
	{
		[NonSerialized]
		public int field1;

		public int field2;
	}

	private interface IReferencedInterface
	{
	}

	private class CustomMonoBehaviourWithNestedReferenceArrays : UnityEngine.MonoBehaviour
	{
		[UnityEngine.SerializeReference]
		public IReferencedInterface[]? singleDimensional;

		[UnityEngine.SerializeReference]
		public IReferencedInterface[][]? jagged;

		[UnityEngine.SerializeReference]
		public IReferencedInterface[,]? multidimensional;
	}

	[Test]
	public async Task NestedReferenceArraysAreNotSerialized()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithNestedReferenceArrays>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(2);
		await Assert.That(serializableType.Fields[0].Name).IsEqualTo(nameof(CustomMonoBehaviourWithNestedReferenceArrays.singleDimensional));
		await Assert.That(serializableType.Fields[0].Type).IsSameReferenceAs(ManagedReferenceTypes.ManagedReference);
		await Assert.That(serializableType.Fields[0].ArrayDepth).IsEqualTo(1);
		await Assert.That(serializableType.Fields[1].Type).IsSameReferenceAs(ManagedReferenceTypes.Registry);
	}

	[Serializable]
	private class ClassWithReferenceField
	{
		[UnityEngine.SerializeReference]
		public IReferencedInterface? reference;
	}

	private class CustomMonoBehaviourWithReferenceFields : UnityEngine.MonoBehaviour
	{
		[UnityEngine.SerializeReference]
		public IReferencedInterface? single;

		[UnityEngine.SerializeReference]
		public List<IReferencedInterface>? list;

		[UnityEngine.SerializeReference]
		public IReferencedInterface[]? array;
	}

	private class DerivedMonoBehaviourWithReferenceFields : CustomMonoBehaviourWithReferenceFields
	{
		public int derivedField;
	}

	private class CustomMonoBehaviourWithNestedReferenceField : UnityEngine.MonoBehaviour
	{
		public ClassWithReferenceField? nested;
	}

	[Test]
	public async Task ReferenceFieldsHoldAnIdentifierInsteadOfTheObject()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithReferenceFields>();
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(4);
			await Assert.That(serializableType.Fields[0].Type).IsSameReferenceAs(ManagedReferenceTypes.ManagedReference);
			await Assert.That(serializableType.Fields[0].ArrayDepth).IsEqualTo(0);
			await Assert.That(serializableType.Fields[1].Type).IsSameReferenceAs(ManagedReferenceTypes.ManagedReference);
			await Assert.That(serializableType.Fields[1].ArrayDepth).IsEqualTo(1);
			await Assert.That(serializableType.Fields[2].Type).IsSameReferenceAs(ManagedReferenceTypes.ManagedReference);
			await Assert.That(serializableType.Fields[2].ArrayDepth).IsEqualTo(1);
			await Assert.That(serializableType.Fields[3].Type).IsSameReferenceAs(ManagedReferenceTypes.Registry);
		}
	}

	[Test]
	public async Task ReferenceFieldsHoldAnIndexBeforeStableIdentifiersWereIntroduced()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithReferenceFields>(new UnityVersion(2019, 4));
		{
			await Assert.That(serializableType.Fields.Count).IsEqualTo(4);
			await Assert.That(serializableType.Fields[0].Type).IsSameReferenceAs(ManagedReferenceTypes.IndexedManagedReference);
			await Assert.That(serializableType.Fields[1].Type).IsSameReferenceAs(ManagedReferenceTypes.IndexedManagedReference);
			await Assert.That(serializableType.Fields[2].Type).IsSameReferenceAs(ManagedReferenceTypes.IndexedManagedReference);
			await Assert.That(serializableType.Fields[3].Type).IsSameReferenceAs(ManagedReferenceTypes.Registry);
		}
	}

	[Test]
	public async Task OnlyTheMostDerivedTypeHasAManagedReferenceRegistry()
	{
		SerializableType serializableType = SerializableTypes.Create<DerivedMonoBehaviourWithReferenceFields>();
		{
			await Assert.That(serializableType.Fields.Count(field => field.Type == ManagedReferenceTypes.Registry)).IsEqualTo(1);
			await Assert.That(serializableType.Fields[^1].Type).IsSameReferenceAs(ManagedReferenceTypes.Registry);
			await Assert.That(serializableType.Fields[^2].Name).IsEqualTo(nameof(DerivedMonoBehaviourWithReferenceFields.derivedField));
		}
	}

	[Test]
	public async Task TypesWithoutReferenceFieldsHaveNoManagedReferenceRegistry()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithPublicFields>();
		await Assert.That(serializableType.Fields.Any(field => field.Type == ManagedReferenceTypes.Registry)).IsFalse();
	}

	[Test]
	public async Task NestedTypesWithReferenceFieldsAreNotRootTypes()
	{
		SerializableType serializableType = SerializableTypes.Create<ClassWithReferenceField>();
		await Assert.That(serializableType.Fields.Any(field => field.Type == ManagedReferenceTypes.Registry)).IsFalse();
	}

	[Test]
	public async Task ManagedReferenceRegistryIsAddedWhenTheNestedTypeWasAlreadyCached()
	{
		TypeDefinition nestedType = ReferenceAssemblies.GetType<ClassWithReferenceField>();
		TypeDefinition behaviourType = ReferenceAssemblies.GetType<CustomMonoBehaviourWithNestedReferenceField>();
		RuntimeContext? runtimeContext = nestedType.DeclaringModule?.RuntimeContext;
		FieldSerializer serializer = new(new UnityVersion(6000), runtimeContext);
		Dictionary<ITypeDefOrRef, SerializableType> typeCache = new(runtimeContext?.SignatureComparer);

		if (!serializer.TryCreateSerializableType(nestedType, typeCache, out _, out string? nestedFailure))
			throw new InvalidOperationException(nestedFailure);
		if (!serializer.TryCreateSerializableType(behaviourType, typeCache, out SerializableType? serializableType, out string? failure))
			throw new InvalidOperationException(failure);
		await Assert.That(serializableType!.Fields[^1].Type).IsSameReferenceAs(ManagedReferenceTypes.Registry);
	}

	private class CustomMonoBehaviourWithSerializeReferenceDictionary : UnityEngine.MonoBehaviour
	{
		[UnityEngine.SerializeReference]
		public Dictionary<string, IReferencedInterface>? dictionary;

		[UnityEngine.SerializeReference]
		public List<Dictionary<string, IReferencedInterface>>? dictionaryList;

		public int serializedField;
	}

	[Test]
	public async Task SerializeReferenceDictionariesAreNotSerialized()
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithSerializeReferenceDictionary>();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		await Assert.That(serializableType.Fields[0].Name).IsEqualTo(nameof(CustomMonoBehaviourWithSerializeReferenceDictionary.serializedField));
	}
}
