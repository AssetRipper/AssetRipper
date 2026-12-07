using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.IO.Files;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.SourceGenerated.Classes.ClassID_213;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Tests;

internal class SpriteExportTests
{
	private const string ProjectAssets = "/output/ExportedProject/Assets";

	[Test]
	public async Task YamlSpriteSharingItsTextureResourcesPathIsWrittenOutsideResources()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		CreateTextureWithSprite(collection, "Foo", "Foo");

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Resources/textures/Foo.asset")).IsFalse();
		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Sprite/textures/Foo.asset")).IsTrue();
		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Sprite/textures/Foo.asset.meta")).IsTrue();
	}

	[Test]
	public async Task YamlSpriteDirectlyUnderResourcesIsWrittenToSpriteFolder()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		CreateTextureWithSprite(collection, "Foo", "Foo", "Assets/Resources/Foo");

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Resources/Foo.asset")).IsFalse();
		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Sprite/Foo.asset")).IsTrue();
	}

	[Test]
	public async Task YamlSpriteWithItsOwnResourcesPathStaysInResources()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		(_, ISprite sprite) = CreateTextureWithSprite(collection, "Foo", "Icon");
		sprite.OriginalPath = "Assets/Resources/icons/Icon";

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Resources/icons/Icon.asset")).IsTrue();
	}

	[Test]
	public async Task YamlSpriteSharingItsTexturePathOutsideResourcesIsNotMoved()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		CreateTextureWithSprite(collection, "Foo", "Foo", "Assets/Textures/Foo");

		VirtualFileSystem fileSystem = Export(collection);

		await Assert.That(fileSystem.File.Exists($"{ProjectAssets}/Textures/Foo.asset")).IsTrue();
	}

	private static (ITexture2D Texture, ISprite Sprite) CreateTextureWithSprite(ProcessedAssetCollection collection, string textureName, string spriteName, string originalPath = "Assets/Resources/textures/Foo")
	{
		ITexture2D texture = collection.CreateTexture2D();
		texture.Name = textureName;
		texture.OriginalPath = originalPath;

		ISprite sprite = collection.CreateSprite();
		sprite.Name = spriteName;
		sprite.OriginalPath = originalPath;
		sprite.RD.Texture.SetAsset(collection, texture);

		return (texture, sprite);
	}

	private static VirtualFileSystem Export(ProcessedAssetCollection collection)
	{
		VirtualFileSystem fileSystem = new();
		GameData gameData = new((GameBundle)collection.Bundle, collection.Version, new BaseManager((s) => { }), null);
		new ExportHandler(new()).Export(gameData, "output", fileSystem);
		return fileSystem;
	}
}
