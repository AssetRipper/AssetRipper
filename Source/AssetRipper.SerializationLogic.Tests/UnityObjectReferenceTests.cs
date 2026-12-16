using AsmResolver.PE.DotNet.Metadata.Tables;
using AssetRipper.Primitives;

namespace AssetRipper.SerializationLogic.Tests;

public class UnityObjectReferenceTests
{
	internal class DerivedObject : UnityEngine.Object
	{
	}

	internal abstract class GenericAbstractMonoBehaviour<T> : UnityEngine.MonoBehaviour
	{
	}

	private interface IReferencedInterface
	{
	}

	private class CustomMonoBehaviourWithSerializeReferenceObjectFields : UnityEngine.MonoBehaviour
	{
		[UnityEngine.SerializeReference]
		public UnityEngine.Object? objectField;

		[UnityEngine.SerializeReference]
		public UnityEngine.GameObject? gameObjectField;

		[UnityEngine.SerializeReference]
		public DerivedObject? derivedObjectField;

		[UnityEngine.SerializeReference]
		public GenericAbstractMonoBehaviour<int>? genericObjectField;

		[UnityEngine.SerializeReference]
		public UnityEngine.Object[]? objectArray;

		[UnityEngine.SerializeReference]
		public UnityEngine.GameObject[]? gameObjectArray;

		[UnityEngine.SerializeReference]
		public List<UnityEngine.Object>? objectList;

		[UnityEngine.SerializeReference]
		public List<UnityEngine.GameObject>? gameObjectList;

		[UnityEngine.SerializeReference]
		public List<GenericAbstractMonoBehaviour<int>>? genericObjectList;
	}

	private class CustomMonoBehaviourWithMixedReferenceFields : UnityEngine.MonoBehaviour
	{
		[UnityEngine.SerializeReference]
		public UnityEngine.GameObject? gameObjectField;

		[UnityEngine.SerializeReference]
		public IReferencedInterface? reference;
	}

	[Test]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.objectField), 0)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.gameObjectField), 0)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.derivedObjectField), 0)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.genericObjectField), 0)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.objectArray), 1)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.gameObjectArray), 1)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.objectList), 1)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.gameObjectList), 1)]
	[Arguments("2019.4", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.genericObjectList), 1)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.objectField), 0)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.gameObjectField), 0)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.derivedObjectField), 0)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.genericObjectField), 0)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.objectArray), 1)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.gameObjectArray), 1)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.objectList), 1)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.gameObjectList), 1)]
	[Arguments("6000.0.67f1", nameof(CustomMonoBehaviourWithSerializeReferenceObjectFields.genericObjectList), 1)]
	public async Task SerializeReferenceUnityObjectsAreSerializedAsPointers(string version, string fieldName, int arrayDepth)
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithSerializeReferenceObjectFields>(UnityVersion.Parse(version));
		SerializableType.Field field = serializableType.Fields.Single(field => field.Name == fieldName);
		await Assert.That(field.ArrayDepth).IsEqualTo(arrayDepth);
		await Assert.That(field.Type).IsSameReferenceAs(SerializablePointerType.Shared);
	}

	[Test]
	public async Task SerializeReferenceUnityObjectArrayWithModifiedElementIsSerializedAsPointers()
	{
		TypeDefinition type = SerializableClassGenerator.CreateEmptySerializableClass();
		TypeDefinition gameObjectType = ReferenceAssemblies.GetType<UnityEngine.GameObject>();
		TypeSignature elementType = new CustomModifierTypeSignature(gameObjectType, false, gameObjectType.ToTypeSignature());
		FieldDefinition field = new("objects", FieldAttributes.Public, new SzArrayTypeSignature(elementType));
		MethodDefinition constructor = ReferenceAssemblies.GetType<UnityEngine.SerializeReference>().Methods.Single(method => method.IsConstructor);
		field.CustomAttributes.Add(new CustomAttribute(constructor));
		type.Fields.Add(field);

		SerializableType serializableType = SerializableTypes.Create(type);
		await Assert.That(serializableType.Fields.Count).IsEqualTo(1);
		await Assert.That(serializableType.Fields[0].ArrayDepth).IsEqualTo(1);
		await Assert.That(serializableType.Fields[0].Type).IsSameReferenceAs(SerializablePointerType.Shared);
	}

	[Test]
	[Arguments("2019.4")]
	[Arguments("6000.0.67f1")]
	public async Task SerializeReferenceUnityObjectsDoNotAddManagedReferenceRegistry(string version)
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithSerializeReferenceObjectFields>(UnityVersion.Parse(version));
		await Assert.That(serializableType.Fields.Any(field => field.Type == ManagedReferenceTypes.Registry)).IsFalse();
		await Assert.That(serializableType.Fields.Count).IsEqualTo(9);
	}

	[Test]
	[Arguments("2019.4", false)]
	[Arguments("6000.0.67f1", true)]
	public async Task SerializeReferenceUnityObjectsDoNotAffectOtherManagedReferences(string version, bool stableIds)
	{
		SerializableType serializableType = SerializableTypes.Create<CustomMonoBehaviourWithMixedReferenceFields>(UnityVersion.Parse(version));
		await Assert.That(serializableType.Fields.Count).IsEqualTo(3);
		await Assert.That(serializableType.Fields[1].Name).IsEqualTo(nameof(CustomMonoBehaviourWithMixedReferenceFields.reference));
		await Assert.That(serializableType.Fields[1].Type).IsSameReferenceAs(stableIds ? ManagedReferenceTypes.ManagedReference : ManagedReferenceTypes.IndexedManagedReference);
		await Assert.That(serializableType.Fields[2].Type).IsSameReferenceAs(ManagedReferenceTypes.Registry);
		await Assert.That(serializableType.Fields[0].Name).IsEqualTo(nameof(CustomMonoBehaviourWithMixedReferenceFields.gameObjectField));
		await Assert.That(serializableType.Fields[0].Type).IsSameReferenceAs(SerializablePointerType.Shared);
	}
}
