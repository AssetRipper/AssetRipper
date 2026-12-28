using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects.Diagnostics;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.IO.Files;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Export.Tests;

internal class MissingTypeTreeReportTests
{
	private const string ReportPath = "/output/AuxiliaryFiles/missing-typetree.json";

	[Test]
	public async Task ProcessedCollectionsAreIgnored()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateMesh();

		WriteReport(fileSystem, collection);

		string json = fileSystem.File.ReadAllText(ReportPath);
		await Assert.That(json).Contains("\"TypelessCollectionCount\": 0");
		await Assert.That(json).Contains("\"TypelessMonoBehaviourCount\": 0");
		await Assert.That(json).Contains("\"Collections\": []");
	}

	private static void WriteReport(VirtualFileSystem fileSystem, ProcessedAssetCollection collection)
	{
		FullConfiguration settings = new();
		settings.ExportRootPath = "/output";
		new MissingTypeTreeReportPostExporter().DoPostExport(CreateGameData(collection), settings, fileSystem);
	}

	private static GameData CreateGameData(ProcessedAssetCollection collection)
	{
		return new((GameBundle)collection.Bundle, collection.Version, new BaseManager(_ => { }), null);
	}
}
