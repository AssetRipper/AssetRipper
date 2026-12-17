using AssetRipper.Processing.Spine;

namespace AssetRipper.Export.Tests;

internal class SpineAssetGroupingProcessorTests
{
	[Test]
	public async Task ParsesSingleAtlasPage()
	{
		const string atlas = "hero.png\nsize: 512,512\nformat: RGBA8888\nfilter: Linear,Linear\nrepeat: none\nhead\n  rotate: false\n  xy: 2, 2\n  size: 100, 100\n  orig: 100, 100\n  offset: 0, 0\n  index: -1\n";

		await Assert.That(SpineAssetGroupingProcessor.ParseAtlasPageNames(atlas)).IsEquivalentTo(["hero.png"]);
	}

	[Test]
	public async Task ParsesMultipleAtlasPages()
	{
		const string atlas = "\nhero.png\nsize: 512,512\nformat: RGBA8888\nhead\n  rotate: false\n  xy: 2, 2\n  size: 100, 100\n\nhero_2.png\nsize: 256,256\nformat: RGBA8888\nhead\n  rotate: false\n  xy: 2, 2\n  size: 64, 64\n";

		await Assert.That(SpineAssetGroupingProcessor.ParseAtlasPageNames(atlas)).IsEquivalentTo(["hero.png", "hero_2.png"]);
	}

	[Test]
	public async Task HandlesCrlfAndIgnoresRegions()
	{
		const string atlas = "\r\nhero.png\r\nsize: 512,512\r\nformat: RGBA8888\r\nhead\r\n  rotate: false\r\n  xy: 2, 2\r\n  size: 100, 100\r\n";

		await Assert.That(SpineAssetGroupingProcessor.ParseAtlasPageNames(atlas)).IsEquivalentTo(["hero.png"]);
	}

	[Test]
	public async Task ReturnsEmptyWhenNoSizeLine()
	{
		const string atlas = "not an atlas\nsome text\n";

		await Assert.That(SpineAssetGroupingProcessor.ParseAtlasPageNames(atlas)).IsEmpty();
	}
}
