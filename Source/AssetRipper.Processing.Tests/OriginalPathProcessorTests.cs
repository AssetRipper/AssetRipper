using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Assets.Generics;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.Primitives;
using AssetRipper.Processing.Configuration;
using AssetRipper.Processing.Scenes;
using AssetRipper.SourceGenerated.Classes.ClassID_147;
using AssetRipper.SourceGenerated.Classes.ClassID_49;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.SourceGenerated.Subclasses.PPtr_Object;

namespace AssetRipper.Processing.Tests;

public class OriginalPathProcessorTests
{
	[Test]
	public async Task ResourcePathsKeepPeriodsInAssetNames()
	{
		GameBundle bundle = new();
		ProcessedAssetCollection collection = bundle.AddNewProcessedCollection("test", UnityVersion.V_2022);
		IResourceManager manager = collection.CreateResourceManager();
		ITextAsset asset = collection.CreateTextAsset();
		asset.Name = "Sample.creature";
		AccessPairBase<Utf8String, IPPtr_Object> entry = manager.Container.AddNew();
		entry.Key = "nested/sample.creature";
		entry.Value.SetAsset(collection, asset);

		GameData gameData = new(bundle, collection.Version, new BaseManager(_ => { }), null);
		new OriginalPathProcessor(BundledAssetsExportMode.DirectExport).Process(gameData);

		await Assert.That(asset.OriginalDirectory!.Replace('\\', '/')).IsEqualTo("Assets/Resources/nested");
		await Assert.That(asset.OriginalName).IsEqualTo("Sample.creature");
		await Assert.That(asset.OriginalExtension).IsNull();
		await Assert.That(asset.GetBestExtension()).IsNull();
	}
}
