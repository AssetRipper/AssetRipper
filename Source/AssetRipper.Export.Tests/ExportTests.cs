using AsmResolver.DotNet;
using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Assets.Generics;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.PrimaryContent;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Import.AssetCreation;
using AssetRipper.Import.Platforms;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.IO.Files;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.Processing.Configuration;
using AssetRipper.Processing.Scenes;
using AssetRipper.Processing.ScriptableObject;
using AssetRipper.SourceGenerated;
using AssetRipper.SourceGenerated.Classes.ClassID_114;
using AssetRipper.SourceGenerated.Classes.ClassID_115;
using AssetRipper.SourceGenerated.Classes.ClassID_147;
using AssetRipper.SourceGenerated.Classes.ClassID_49;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.SourceGenerated.Subclasses.PPtr_Object;

namespace AssetRipper.Export.Tests;

internal class ExportTests
{
	[Test]
	public async Task NamedScriptableObjectIsExported()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		IMonoBehaviour monoBehaviour = collection.CreateMonoBehaviour();
		monoBehaviour.Name = "Name";

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/MonoBehaviour/Name.asset")).IsTrue();
	}

	[Test]
	public async Task NamelessScriptableObjectIsExported()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		collection.CreateMonoBehaviour();

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/MonoBehaviour/MonoBehaviour.asset")).IsTrue();
	}

	[Test]
	public async Task WindowsReservedAssetNamesAreRenamedDuringExport()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		IMonoBehaviour monoBehaviour = collection.CreateMonoBehaviour();
		monoBehaviour.Name = "Aux";
		monoBehaviour.OriginalDirectory = "Assets/Aux";

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/Aux_/Aux_.asset")).IsTrue();
		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/Aux_/Aux_.asset.meta")).IsTrue();
	}

	[Test]
	public async Task ScriptableObjectGroupIsExported_1()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		IMonoBehaviour behaviour1 = collection.CreateMonoBehaviour();
		IMonoBehaviour behaviour2 = collection.CreateMonoBehaviour();
		ScriptableObjectGroup group = collection.CreateAsset(default, (assetInfo) => new ScriptableObjectGroup(assetInfo, behaviour1));
		group.Children.Add(behaviour2);
		group.SetMainAsset();

		await Assert.That(() => Export(collection)).ThrowsNothing();
	}

	[Test]
	public async Task ScriptableObjectGroupIsExported_2()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		IMonoBehaviour behaviour1 = collection.CreateMonoBehaviour();
		IMonoBehaviour behaviour2 = collection.CreateMonoBehaviour();
		ScriptableObjectGroup group = collection.CreateAsset(default, (assetInfo) => new ScriptableObjectGroup(assetInfo, behaviour2));
		group.Children.Add(behaviour1);
		group.SetMainAsset();

		await Assert.That(() => Export(collection)).ThrowsNothing();
	}

	[Test]
	public async Task ScriptableObjectGroupIsExported_3()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		IMonoBehaviour behaviour1 = collection.CreateMonoBehaviour();
		ScriptableObjectGroup group = collection.CreateAsset(default, (assetInfo) => new ScriptableObjectGroup(assetInfo, behaviour1));
		IMonoBehaviour behaviour2 = collection.CreateMonoBehaviour();
		group.Children.Add(behaviour2);
		group.SetMainAsset();

		await Assert.That(() => Export(collection)).ThrowsNothing();
	}

	[Test]
	public async Task EmptyMeshIsExported()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		collection.CreateMesh();

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/Mesh/Mesh.asset")).IsTrue();
	}

	public static IEnumerable<(string AssemblyName, string AssemblyGuid)> AssemblyGuidTestCases() =>
	[
		("UnityEngine.UI", "f5f67c52d1564df4a8936ccd202a3bd8"),
	];
	public static IEnumerable<UnityVersion> AssemblyGuidTestVersions() =>
	[
		UnityVersion.V_5_3,
		UnityVersion.V_5_4,
		UnityVersion.V_5_5,
		UnityVersion.V_5_6,
		UnityVersion.V_2017,
		UnityVersion.V_2018,
	];
	[Test]
	[CombinedDataSources]
	public async Task AssembliesHaveCorrectGuid([MethodDataSource(nameof(AssemblyGuidTestCases))] (string, string) pair, [MethodDataSource(nameof(AssemblyGuidTestVersions))] UnityVersion version)
	{
		(string assemblyName, string assemblyGuid) = pair;
		MonoManager assemblyManager = CreateAssemblyManager();
		assemblyManager.Initialize(new MixedGameStructure([], LocalFileSystem.Instance));
		const string TypeName = "ExampleBehaviour";
		{
			ModuleDefinition unityEngineModule = assemblyManager.Load(typeof(UnityEngine.Object).Assembly.Location, LocalFileSystem.Instance).ManifestModule!;
			TypeDefinition monoBehaviourType = unityEngineModule.TopLevelTypes.Single(t => t.Name == "MonoBehaviour");
			AssemblyDefinition newAssembly = new(assemblyName, new());
			ModuleDefinition newModule = new(assemblyName, unityEngineModule.AssemblyReferences.First(a => a.Name == "System.Runtime"));
			newAssembly.Modules.Add(newModule);
			TypeDefinition newType = new(null, TypeName, monoBehaviourType.Attributes, newModule.DefaultImporter.ImportType(monoBehaviourType));
			newModule.TopLevelTypes.Add(newType);
			MemoryStream stream = new();
			newModule.Write(stream);
			stream.Position = 0;
			assemblyManager.Read(stream, $"{assemblyName}.dll");
		}

		ProcessedAssetCollection collection = AssetCreator.CreateCollection(version);

		IMonoScript monoScript = collection.CreateMonoScript();
		monoScript.ClassName_R = TypeName;
		monoScript.AssemblyName = assemblyName;

		IMonoBehaviour monoBehaviour = collection.CreateMonoBehaviour();
		monoBehaviour.ScriptP = monoScript;
		monoBehaviour.Name = "TestBehaviour";

		VirtualFileSystem fileSystem = Export(collection, assemblyManager: assemblyManager);


		{
			await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/MonoBehaviour/TestBehaviour.asset")).IsTrue();
			await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/MonoBehaviour/TestBehaviour.asset.meta")).IsTrue();
		}
		await Assert.That(fileSystem.File.ReadAllText("/output/ExportedProject/Assets/MonoBehaviour/TestBehaviour.asset")).Contains(assemblyGuid);
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task PrimaryContentUnreadableAssetsRespectSetting(bool exportUnreadableAssets)
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		UnreadableObject unreadable = collection.CreateAsset((int)ClassIDType.Texture2D, (assetInfo) => new UnreadableObject(assetInfo, [1, 2, 3, 4]));
		UnknownObject unknown = collection.CreateAsset(-1, (assetInfo) => new UnknownObject(assetInfo, [5, 6, 7, 8]));

		FullConfiguration settings = new();
		settings.ExportRootPath = "/output";
		settings.ExportSettings.ExportUnreadableAssets = exportUnreadableAssets;

		VirtualFileSystem fileSystem = new();
		GameData gameData = CreateGameData(collection);
		PrimaryContentExporter.CreateDefault(gameData, settings).Export(gameData.GameBundle, settings, fileSystem);

		await Assert.That(fileSystem.File.Exists($"/output/Assets/{unreadable.ClassName}/{unreadable.Name}.unreadable")).IsEqualTo(exportUnreadableAssets);
		await Assert.That(fileSystem.File.Exists($"/output/Assets/{unknown.ClassName}/{unknown.Name}.unknown")).IsEqualTo(exportUnreadableAssets);
		await Assert.That(fileSystem.File.Exists($"/output/Assets/{unreadable.ClassName}/{unreadable.Name}.json")).IsFalse();
		await Assert.That(fileSystem.File.Exists($"/output/Assets/{unknown.ClassName}/{unknown.Name}.json")).IsFalse();
	}

	[Test]
	public async Task ResourcesTextAssetWithPeriodInNameKeepsTextAssetExtension()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);

		ITextAsset textAsset = collection.CreateTextAsset();
		textAsset.Name = "Sample.creature";
		textAsset.Script_C49 = "Text content";

		IResourceManager resourceManager = collection.CreateResourceManager();
		AccessPairBase<Utf8String, IPPtr_Object> pair = resourceManager.Container.AddNew();
		pair.Key = "usctext/sample.creature";
		pair.Value.SetAsset(collection, textAsset);

		GameData gameData = CreateGameData(collection);
		new OriginalPathProcessor(BundledAssetsExportMode.GroupByBundleName).Process(gameData);
		VirtualFileSystem fileSystem = new();
		new ExportHandler(new()).Export(gameData, "output", fileSystem);

		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/Resources/usctext/Sample.creature.txt")).IsTrue();
		await Assert.That(fileSystem.File.Exists("/output/ExportedProject/Assets/Resources/usctext/Sample.creature.creature")).IsFalse();
	}

	private static VirtualFileSystem Export(ProcessedAssetCollection collection, string outputPath = "output", IAssemblyManager? assemblyManager = null, VirtualFileSystem? fileSystem = null)
	{
		fileSystem ??= new();
		new ExportHandler(new()).Export(CreateGameData(collection, assemblyManager), outputPath, fileSystem);
		return fileSystem;
	}

	private static GameData CreateGameData(ProcessedAssetCollection collection, IAssemblyManager? assemblyManager = null)
	{
		return new((GameBundle)collection.Bundle, collection.Version, assemblyManager ?? new BaseManager((s) => { }), null);
	}

	private static MonoManager CreateAssemblyManager()
	{
		return new MonoManager((str) => { });
	}
}