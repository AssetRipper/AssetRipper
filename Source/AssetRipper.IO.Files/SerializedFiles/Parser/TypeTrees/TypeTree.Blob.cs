using AssetRipper.IO.Files.SerializedFiles.IO;
using Hash128 = AssetRipper.IO.Files.SerializedFiles.Parser.SerializedTypeBase.Hash128;

namespace AssetRipper.IO.Files.SerializedFiles.Parser.TypeTrees;

public sealed partial class TypeTree
{
	private const uint Magic = 0x7474686D; // 'tthm'
	private const uint SharedSubtreeBlobVersion = 33;

	public Hash128 ContentHash { get; set; }
	/// <summary>Zero for legacy trees and for blobs extracted to an external store.</summary>
	public uint BlobVersion { get; set; }
	public Hash128[] SubtreeHashes { get; set; } = [];
	internal IReadOnlyDictionary<Hash128, TypeTree>? SharedSubtrees { get; set; }
	private TypeTree? externalTree;

	internal void ReadBlob(SerializedReader reader)
	{
		ContentHash = Hash128.Read(reader);
		uint size = reader.ReadUInt32();
		if (size == 0)
		{
			return;
		}
		ReadBlobContents(reader, size);
	}

	internal void ReadExternalBlob(SerializedReader reader)
	{
		TypeTree tree = new() { ContentHash = ContentHash, SharedSubtrees = SharedSubtrees };
		tree.ReadBlobContents(reader, checked((uint)reader.BaseStream.Length));
		externalTree = tree;
	}

	private void ReadBlobContents(SerializedReader reader, uint size)
	{
		long end = reader.BaseStream.Position + size;
		if (size < 16 || end > reader.BaseStream.Length || reader.ReadUInt32() != Magic)
		{
			throw new InvalidDataException("Invalid type tree blob header.");
		}
		BlobVersion = reader.ReadUInt32();
		CheckBlobVersion(reader.Generation);
		Read(reader, end);
		if (BlobVersion >= SharedSubtreeBlobVersion)
		{
			int count = reader.ReadInt32();
			if (count < 0 || reader.BaseStream.Position + 16L * count != end)
			{
				throw new InvalidDataException("Invalid subtree hash table size.");
			}
			SubtreeHashes = new Hash128[count];
			for (int i = 0; i < count; i++)
			{
				SubtreeHashes[i] = Hash128.Read(reader);
			}
		}
		else if (reader.BaseStream.Position != end)
		{
			throw new InvalidDataException("Type tree length does not match the declared blob size.");
		}
	}

	internal void WriteBlob(SerializedWriter writer)
	{
		ContentHash.Write(writer);
		if (BlobVersion == 0 && Nodes.Count == 0)
		{
			writer.Write(0u);
			return;
		}
		CheckBlobVersion(writer.Generation);
		uint size = checked((uint)(16 + 32L * Nodes.Count + StringBuffer.Length +
			(BlobVersion >= SharedSubtreeBlobVersion ? 4 + 16L * SubtreeHashes.Length : 0)));
		writer.Write(size);
		writer.Write(Magic);
		writer.Write(BlobVersion);
		Write(writer);
		if (BlobVersion >= SharedSubtreeBlobVersion)
		{
			writer.Write(SubtreeHashes.Length);
			foreach (Hash128 hash in SubtreeHashes)
			{
				hash.Write(writer);
			}
		}
	}

	private void CheckBlobVersion(FormatVersion generation)
	{
		bool supported = generation == FormatVersion.ExtractedTypeTreeSupport
			? BlobVersion == 23
			: BlobVersion is 32 or SharedSubtreeBlobVersion or 34 or 35;
		if (!supported)
		{
			throw new NotSupportedException($"Unsupported type tree blob version {BlobVersion} for file format {(int)generation}.");
		}
	}

	/// <summary>Traverses the logical tree, including children stored in shared subtrees.</summary>
	public List<TypeTreeNode> GetExpandedNodes()
	{
		TypeTree tree = externalTree ?? this;
		return tree.SubtreeHashes.Length == 0 ? tree.Nodes : tree.Expand(0, 0, 0, []).ToList();
	}

	private IEnumerable<TypeTreeNode> Expand(int start, int levelOffset, int indexOffset, HashSet<Hash128> parents)
	{
		for (int i = start; i < Nodes.Count; i++)
		{
			TypeTreeNode node = Nodes[i];
			yield return start == 0 ? node : node.WithOffsets(levelOffset, indexOffset);
			if ((node.TypeFlags & 0x20) != 0)
			{
				if (node.RefTypeHash >= (ulong)SubtreeHashes.Length || SharedSubtrees is null
					|| !SharedSubtrees.TryGetValue(SubtreeHashes[(int)node.RefTypeHash], out TypeTree? subtree))
				{
					throw new InvalidDataException($"Shared subtree unavailable for field '{node.Name}'.");
				}
				subtree = subtree.externalTree ?? subtree;
				if (subtree.Nodes.Count == 0)
				{
					throw new InvalidDataException($"Shared subtree for field '{node.Name}' is not loaded.");
				}
				if (!parents.Add(subtree.ContentHash))
				{
					throw new InvalidDataException($"Cyclic shared subtree at field '{node.Name}'.");
				}
				foreach (TypeTreeNode child in subtree.Expand(1, levelOffset + node.Level, indexOffset + node.Index, parents))
				{
					yield return child;
				}
				parents.Remove(subtree.ContentHash);
			}
		}
	}
}
