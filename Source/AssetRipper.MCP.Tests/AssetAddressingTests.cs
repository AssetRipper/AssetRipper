using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.MCP.Core;
using AssetRipper.Primitives;

namespace AssetRipper.MCP.Tests;

public class AssetAddressingTests
{
	[Test]
	public async Task ParseAndFormat_BundlePath_WorksForRootAndNested()
	{
		await Assert.That(AssetAddressing.TryParseBundlePath("/", out int[] rootIndices)).IsTrue();
		await Assert.That(rootIndices.Length).IsEqualTo(0);

		await Assert.That(AssetAddressing.TryParseBundlePath("", out int[] emptyIndices)).IsTrue();
		await Assert.That(emptyIndices.Length).IsEqualTo(0);

		await Assert.That(AssetAddressing.TryParseBundlePath("0/2/15", out int[] nested)).IsTrue();
		await Assert.That(nested.SequenceEqual([0, 2, 15])).IsTrue();

		await Assert.That(AssetAddressing.TryParseBundlePath("0/-1", out _)).IsFalse();
		await Assert.That(AssetAddressing.TryParseBundlePath("0/abc", out _)).IsFalse();
	}

	[Test]
	public async Task Parse_AssetId_HandlesPositiveAndNegativePathIds()
	{
		await Assert.That(AssetAddressing.TryParseAssetId("/:0#123456789", out int[] b1, out int c1, out long p1)).IsTrue();
		await Assert.That(b1.Length).IsEqualTo(0);
		await Assert.That(c1).IsEqualTo(0);
		await Assert.That(p1).IsEqualTo(123456789L);

		await Assert.That(AssetAddressing.TryParseAssetId("1/3:2#-9876543210", out int[] b2, out int c2, out long p2)).IsTrue();
		await Assert.That(b2.SequenceEqual([1, 3])).IsTrue();
		await Assert.That(c2).IsEqualTo(2);
		await Assert.That(p2).IsEqualTo(-9876543210L);

		await Assert.That(AssetAddressing.TryParseAssetId("invalid", out _, out _, out _)).IsFalse();
		await Assert.That(AssetAddressing.TryParseAssetId("/:0#notanumber", out _, out _, out _)).IsFalse();
	}

	[Test]
	public async Task Parse_ResourceAndFailedFileIds_Works()
	{
		await Assert.That(AssetAddressing.TryParseResourceId("/@0", out int[] rb1, out int ri1)).IsTrue();
		await Assert.That(rb1.Length).IsEqualTo(0);
		await Assert.That(ri1).IsEqualTo(0);

		await Assert.That(AssetAddressing.TryParseResourceId("2/1@4", out int[] rb2, out int ri2)).IsTrue();
		await Assert.That(rb2.SequenceEqual([2, 1])).IsTrue();
		await Assert.That(ri2).IsEqualTo(4);

		await Assert.That(AssetAddressing.TryParseFailedFileId("0/3!7", out int[] fb, out int fi)).IsTrue();
		await Assert.That(fb.SequenceEqual([0, 3])).IsTrue();
		await Assert.That(fi).IsEqualTo(7);
	}

	[Test]
	public async Task ResolveBundleAndCollection_AgainstRealGameBundleTree()
	{
		GameBundle root = new();
		ProcessedBundle child = new();
		root.AddBundle(child);
		ProcessedAssetCollection col = child.AddNewProcessedCollection("TestCollection", new UnityVersion(2022, 3, 10));

		string bundlePath = AssetAddressing.GetBundlePath(child);
		string collectionId = AssetAddressing.GetCollectionId(col);

		await Assert.That(bundlePath).IsEqualTo("0");
		await Assert.That(collectionId).IsEqualTo("0:0");

		await Assert.That(AssetAddressing.TryResolveBundle(root, bundlePath, out Bundle? resolvedBundle)).IsTrue();
		await Assert.That(ReferenceEquals(resolvedBundle, child)).IsTrue();

		await Assert.That(AssetAddressing.TryResolveCollection(root, collectionId, out AssetCollection? resolvedCol)).IsTrue();
		await Assert.That(ReferenceEquals(resolvedCol, col)).IsTrue();
	}
}
