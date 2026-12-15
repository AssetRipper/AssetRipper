using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Metadata.Tables;
using AssetRipper.Assets.Bundles;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.Processing.Assemblies;

namespace AssetRipper.Processing.Tests;

internal class IncompleteMonoScriptInfoRemovalProcessorTests
{
	private const string GeneratedTypeName = "UnitySourceGeneratedAssemblyMonoScriptTypes_v1";
	private const string GeneratedDataName = "MonoScriptData";

	[Test]
	public async Task IncompleteGeneratedTypeIsRemoved()
	{
		using MonoManager manager = new(_ => { });
		AssemblyDefinition assembly = LoadIntoManager(manager, module =>
			module.TopLevelTypes.Add(new TypeDefinition(null, GeneratedTypeName, TypeAttributes.NotPublic)));

		RunProcessor(manager);

		await Assert.That(assembly.ManifestModule!.TopLevelTypes.Any(type => type.Name == GeneratedTypeName)).IsFalse();
		AssemblyDefinition saved = ReadSavedAssembly(manager, assembly);
		await Assert.That(saved.ManifestModule!.TopLevelTypes.Any(type => type.Name == GeneratedTypeName)).IsFalse();
	}

	[Test]
	public async Task GeneratedTypeWithGetMethodIsKept()
	{
		using MonoManager manager = new(_ => { });
		AssemblyDefinition assembly = LoadIntoManager(manager, AddCompleteGeneratedType);

		RunProcessor(manager);

		await Assert.That(assembly.ManifestModule!.TopLevelTypes.Any(type => type.Name == GeneratedTypeName)).IsTrue();
		AssemblyDefinition saved = ReadSavedAssembly(manager, assembly);
		await Assert.That(saved.ManifestModule!.TopLevelTypes.Any(type => type.Name == GeneratedTypeName)).IsTrue();
	}

	private static void RunProcessor(MonoManager manager)
	{
		GameData gameData = new(
			new GameBundle(),
			new UnityVersion(2022, 3, 62, UnityVersionType.Final),
			manager,
			null);
		new IncompleteMonoScriptInfoRemovalProcessor().Process(gameData);
	}

	/// <summary>
	/// Mimics the import path: the manager caches the original assembly bytes,
	/// so the processor must invalidate that cache for changes to be saved.
	/// </summary>
	private static AssemblyDefinition LoadIntoManager(MonoManager manager, Action<ModuleDefinition> configure)
	{
		AssemblyDefinition assembly = new("TestAssembly", new Version(1, 0, 0, 0));
		ModuleDefinition module = new("TestAssembly.dll");
		assembly.Modules.Add(module);
		configure(module);

		MemoryStream stream = new();
		module.Write(stream);
		stream.Position = 0;
		return manager.Read(stream, "TestAssembly.dll");
	}

	private static AssemblyDefinition ReadSavedAssembly(MonoManager manager, AssemblyDefinition assembly)
	{
		using Stream stream = manager.GetStreamForAssembly(assembly);
		stream.Position = 0;
		// AsmResolver reads lazily, so keep a copy alive after the cached stream goes out of scope.
		MemoryStream copy = new();
		stream.CopyTo(copy);
		copy.Position = 0;
		return AssemblyDefinition.FromStream(copy);
	}

	private static void AddCompleteGeneratedType(ModuleDefinition module)
	{
		TypeDefinition type = new(null, GeneratedTypeName, TypeAttributes.NotPublic);
		module.TopLevelTypes.Add(type);
		TypeDefinition data = new(null, GeneratedDataName, TypeAttributes.NestedPrivate | TypeAttributes.Sealed);
		type.NestedTypes.Add(data);
		type.Methods.Add(new MethodDefinition("Get", MethodAttributes.Public | MethodAttributes.Static, MethodSignature.CreateStatic(data.ToTypeSignature())));
	}
}
