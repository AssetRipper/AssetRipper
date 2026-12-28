using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects.Textures;
using AssetRipper.IO.Files;

namespace AssetRipper.Export.Tests;

internal class DynamicFontAtlasPostProcessorTests
{
	private const string AssetsPath = "/output/ExportedProject/Assets";
	private const string FontDirectory = AssetsPath + "/Font";
	private const string FontAssetPath = FontDirectory + "/MyFont.asset";
	private const string AtlasMetaPath = FontDirectory + "/Atlas.png.meta";
	private const string ReportPath = "/output/AuxiliaryFiles/font-atlas-report.json";
	private const string AtlasGuid = "0123456789abcdef0123456789abcdef";

	[Test]
	public async Task DynamicFontAtlasMetaIsAdjusted()
	{
		VirtualFileSystem fileSystem = new();
		CreateFontAsset(fileSystem);
		fileSystem.File.WriteAllText(AtlasMetaPath, CreateTextureMeta(isReadable: 0, textureType: 8, compression: 1, srgb: 1, alphaIsTransparency: 0));

		DynamicFontAtlasPostProcessor.Process(CreateSettings(), fileSystem);

		string meta = fileSystem.File.ReadAllText(AtlasMetaPath);
		string json = fileSystem.File.ReadAllText(ReportPath);
		await Assert.That(meta).Contains("textureType: 10");
		await Assert.That(meta).Contains("textureCompression: 0");
		await Assert.That(meta).Contains("isReadable: 1");
		await Assert.That(meta).Contains("sRGBTexture: 0");
		await Assert.That(meta).Contains("alphaIsTransparency: 1");
		await Assert.That(json).Contains("\"ModifiedMetaCount\": 1");
		await Assert.That(json).Contains("\"MissingAtlasCount\": 0");
		await Assert.That(json).Contains("Assets/Font/MyFont.asset");
	}

	[Test]
	public async Task MissingAtlasIsReported()
	{
		VirtualFileSystem fileSystem = new();
		CreateFontAsset(fileSystem);

		DynamicFontAtlasPostProcessor.Process(CreateSettings(), fileSystem);

		string json = fileSystem.File.ReadAllText(ReportPath);
		await Assert.That(json).Contains("\"MissingAtlasCount\": 1");
		await Assert.That(json).Contains(AtlasGuid);
	}

	[Test]
	public async Task StaticFontAssetIsIgnored()
	{
		VirtualFileSystem fileSystem = new();
		fileSystem.Directory.Create(FontDirectory);
		fileSystem.File.WriteAllText(FontAssetPath, "MonoBehaviour:\n  m_AtlasPopulationMode: 0\n");
		fileSystem.File.WriteAllText(AtlasMetaPath, CreateTextureMeta(isReadable: 0, textureType: 8, compression: 1, srgb: 1, alphaIsTransparency: 0));

		DynamicFontAtlasPostProcessor.Process(CreateSettings(), fileSystem);

		await Assert.That(fileSystem.File.ReadAllText(AtlasMetaPath)).Contains("textureCompression: 1");
		await Assert.That(fileSystem.File.ReadAllText(ReportPath)).Contains("\"FontAssetCount\": 0");
	}

	private static void CreateFontAsset(VirtualFileSystem fileSystem)
	{
		fileSystem.Directory.Create(FontDirectory);
		string text = string.Concat(
			"MonoBehaviour:\n",
			"  m_AtlasPopulationMode: 1\n",
			"  m_AtlasTextures:\n",
			"  - {fileID: 2800000, guid: ", AtlasGuid, ", type: 3}\n",
			"  m_AtlasTextureIndex: 0\n");
		fileSystem.File.WriteAllText(FontAssetPath, text);
	}

	private static string CreateTextureMeta(int isReadable, int textureType, int compression, int srgb, int alphaIsTransparency)
	{
		return $"""
			fileFormatVersion: 2
			guid: {AtlasGuid}
			TextureImporter:
			  internalIDToNameTable: []
			  isReadable: {isReadable}
			  textureType: {textureType}
			  textureCompression: {compression}
			  sRGBTexture: {srgb}
			  alphaIsTransparency: {alphaIsTransparency}
			""";
	}

	private static FullConfiguration CreateSettings()
	{
		FullConfiguration settings = new();
		settings.ExportRootPath = "/output";
		return settings;
	}
}
