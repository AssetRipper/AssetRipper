using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Export.UnityProjects.Addressables;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.Import.Structure.Platforms;
using AssetRipper.IO.Files;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Export.Tests;

internal class AddressablesPostExporterTests
{
	private const string CatalogPath = "/output/ExportedProject/Assets/StreamingAssets/aa/catalog.json";
	private const string SettingsPath = "/output/ExportedProject/Assets/StreamingAssets/aa/settings.json";
	private const string ReportPath = "/output/AuxiliaryFiles/addressables-report.json";

	[Test]
	public async Task AndroidAddressablesFilesAreCopied()
	{
		VirtualFileSystem inputFileSystem = new();
		inputFileSystem.Directory.Create("/game/assets/aa/Android");
		inputFileSystem.File.WriteAllText("/game/assets/aa/catalog.json", "{}");
		inputFileSystem.File.WriteAllText("/game/assets/aa/settings.json", "{}");
		inputFileSystem.File.WriteAllText("/game/assets/aa/Android/catalog.bundle", "not copied");

		VirtualFileSystem outputFileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateMesh();
		TestPlatformGameStructure platform = new("/game", inputFileSystem);
		GameData gameData = new((GameBundle)collection.Bundle, collection.Version, new BaseManager(_ => { }), platform);

		new ExportHandler(new FullConfiguration()).Export(gameData, "/output", outputFileSystem);

		await Assert.That(outputFileSystem.File.Exists(CatalogPath)).IsTrue();
		await Assert.That(outputFileSystem.File.Exists(SettingsPath)).IsTrue();
		await Assert.That(outputFileSystem.File.Exists("/output/ExportedProject/Assets/StreamingAssets/aa/Android/catalog.bundle")).IsFalse();
		await Assert.That(outputFileSystem.File.ReadAllText(ReportPath)).Contains("\"HasCatalog\": true");
		await Assert.That(outputFileSystem.File.ReadAllText(ReportPath)).Contains("\"HasSettings\": true");
	}

	[Test]
	public async Task InputDirectoryIsScannedWithoutPlatformStructure()
	{
		VirtualFileSystem inputFileSystem = new();
		inputFileSystem.Directory.Create("/game/assets/aa");
		inputFileSystem.File.WriteAllText("/game/assets/aa/catalog.json", "{}");
		inputFileSystem.File.WriteAllText("/game/assets/aa/settings.json", "{}");

		VirtualFileSystem outputFileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateMesh();
		GameData gameData = new((GameBundle)collection.Bundle, collection.Version, new BaseManager(_ => { }), null);
		FullConfiguration settings = new();
		settings.ExportRootPath = "/output";

		new AddressablesPostExporter(["/game"], inputFileSystem).DoPostExport(gameData, settings, outputFileSystem);

		await Assert.That(outputFileSystem.File.Exists(CatalogPath)).IsTrue();
		await Assert.That(outputFileSystem.File.Exists(SettingsPath)).IsTrue();
		await Assert.That(outputFileSystem.File.ReadAllText(ReportPath)).Contains("\"HasCatalog\": true");
	}

	[Test]
	public async Task MissingAddressablesDirectoryIsReported()
	{
		VirtualFileSystem inputFileSystem = new();
		inputFileSystem.Directory.Create("/game/assets");
		VirtualFileSystem outputFileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateMesh();
		TestPlatformGameStructure platform = new("/game", inputFileSystem);
		GameData gameData = new((GameBundle)collection.Bundle, collection.Version, new BaseManager(_ => { }), platform);

		new ExportHandler(new FullConfiguration()).Export(gameData, "/output", outputFileSystem);

		await Assert.That(outputFileSystem.File.Exists(ReportPath)).IsTrue();
		await Assert.That(outputFileSystem.File.ReadAllText(ReportPath)).Contains("No Addressables");
		await Assert.That(outputFileSystem.File.Exists(CatalogPath)).IsFalse();
	}

	private sealed class TestPlatformGameStructure : PlatformGameStructure
	{
		public TestPlatformGameStructure(string rootPath, FileSystem fileSystem) : base(rootPath, fileSystem)
		{
		}
	}
}
