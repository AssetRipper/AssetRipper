using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.IO.Files;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.SourceGenerated.Classes.ClassID_21;
using AssetRipper.SourceGenerated.Extensions;
using System.Reflection;
using System.Text.Json;

namespace AssetRipper.Export.Tests;

internal class MissingReferencesReportTests
{
	private const string MaterialPath = "/output/ExportedProject/Assets/Material/Material.mat";
	private const string ReportPath = "/output/AuxiliaryFiles/missing-references.json";

	[Test]
	public async Task MissingShaderReferenceIsReported()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		IMaterial material = collection.CreateMaterial();
		await SetPathID(material.Shader_C21, 123456789L);

		Export(fileSystem, collection);

		string json = fileSystem.File.ReadAllText(ReportPath);
		await Assert.That(fileSystem.File.ReadAllText(MaterialPath)).Contains("0000000deadbeef15deadf00d0000000");
		await Assert.That(json).Contains("Assets/Material/Material.mat");
		await Assert.That(json).Contains("\"FieldPath\": \"m_Shader\"");
		await Assert.That(json).Contains("\"TargetClassID\": 48");
		await Assert.That(json).Contains("\"TargetPathID\": 123456789");
		await Assert.That(json).Contains("\"Reason\": \"AssetNotFound\"");
		await Assert.That(json).Contains("\"TotalCount\": 1");
	}

	[Test]
	public async Task NullSourcePointerIsReportedSeparately()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateMaterial();

		Export(fileSystem, collection);

		string json = fileSystem.File.ReadAllText(ReportPath);
		using JsonDocument document = JsonDocument.Parse(json);
		JsonElement root = document.RootElement;
		await Assert.That(root.GetProperty("TotalCount").GetInt32()).IsZero();
		await Assert.That(root.GetProperty("References").GetArrayLength()).IsZero();
		await Assert.That(root.GetProperty("NullInSourceCount").GetInt32()).IsGreaterThan(0);
		await Assert.That(root.GetProperty("NullInSourceReferences").GetArrayLength()).IsGreaterThan(0);
		await Assert.That(json).Contains("\"Reason\": \"NullInSource\"");
		await Assert.That(json).Contains("\"FieldPath\": \"m_Shader\"");
	}

	[Test]
	public async Task CleanExportWritesEmptyReport()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateMesh();

		Export(fileSystem, collection);

		await Assert.That(fileSystem.File.Exists(ReportPath)).IsTrue();
		await Assert.That(fileSystem.File.ReadAllText(ReportPath)).Contains("\"TotalCount\": 0");
	}

	[Test]
	public async Task StrictModeThrowsAfterWritingReport()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		IMaterial material = collection.CreateMaterial();
		await SetPathID(material.Shader_C21, 123456789L);

		Assert.Throws<InvalidOperationException>(() => Export(fileSystem, collection, settings => settings.ExportSettings.FailOnMissingReferences = true));
		await Assert.That(fileSystem.File.Exists(ReportPath)).IsTrue();
	}

	private static void Export(VirtualFileSystem fileSystem, ProcessedAssetCollection collection, Action<FullConfiguration>? configure = null)
	{
		FullConfiguration settings = new();
		configure?.Invoke(settings);
		new ExportHandler(settings).Export(CreateGameData(collection), "/output", fileSystem);
	}

	private static async Task SetPathID(object pptr, long pathID)
	{
		FieldInfo? field = pptr.GetType().GetField("m_PathID_", BindingFlags.Instance | BindingFlags.NonPublic);
		await Assert.That(field).IsNotNull().Because($"Could not find m_PathID_ on {pptr.GetType()}");
		field.SetValue(pptr, pathID);
	}

	private static GameData CreateGameData(ProcessedAssetCollection collection)
	{
		return new((GameBundle)collection.Bundle, collection.Version, new BaseManager(_ => { }), null);
	}
}
