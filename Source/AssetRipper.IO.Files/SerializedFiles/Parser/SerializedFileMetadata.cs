using AssetRipper.IO.Endian;
using AssetRipper.IO.Files.SerializedFiles.IO;
using AssetRipper.IO.Files.SerializedFiles.Parser.TypeTrees;
using AssetRipper.IO.Files.Streams.Smart;

namespace AssetRipper.IO.Files.SerializedFiles.Parser;

public sealed class SerializedFileMetadata
{
	/// <summary>
	/// Less than 3.5.0
	/// </summary>
	public static bool HasEndian(FormatVersion generation) => generation < FormatVersion.Unknown_9;
	/// <summary>
	/// Less than 3.5.0
	/// </summary>
	public static bool IsMetadataAtTheEnd(FormatVersion generation) => generation < FormatVersion.Unknown_9;

	/// <summary>
	/// 3.0.0b and greater
	/// </summary>
	public static bool HasSignature(FormatVersion generation) => generation >= FormatVersion.Unknown_7;
	/// <summary>
	/// 3.0.0 and greater
	/// </summary>
	public static bool HasPlatform(FormatVersion generation) => generation >= FormatVersion.Unknown_8;
	/// <summary>
	/// 5.0.0Unk2 and greater
	/// </summary>
	public static bool HasEnableTypeTree(FormatVersion generation) => generation >= FormatVersion.HasTypeTreeHashes;
	/// <summary>
	/// 3.0.0b to 4.x.x
	/// </summary>
	public static bool HasLongFileID(FormatVersion generation) => generation >= FormatVersion.Unknown_7 && generation < FormatVersion.Unknown_14;
	/// <summary>
	/// 5.0.0Unk0 and greater
	/// </summary>
	public static bool HasScriptTypes(FormatVersion generation) => generation >= FormatVersion.HasScriptTypeIndex;
	/// <summary>
	/// 1.2.0 and greater
	/// </summary>
	public static bool HasUserInformation(FormatVersion generation) => generation >= FormatVersion.Unknown_5;
	/// <summary>
	/// 2019.2 and greater
	/// </summary>
	public static bool HasRefTypes(FormatVersion generation) => generation >= FormatVersion.SupportsRefObject;

	public void Read(SmartStream stream, SerializedFileHeader header)
	{
		bool swapEndianess = ReadSwapEndianess(stream, header);
		EndianType endianess = swapEndianess ? EndianType.BigEndian : EndianType.LittleEndian;
		using SerializedReader reader = new SerializedReader(stream, endianess, header.Version);
		Read(reader, header);
	}

	private bool ReadSwapEndianess(SmartStream stream, SerializedFileHeader header)
	{
		if (HasEndian(header.Version))
		{
			int num = stream.ReadByte();
			//This is not and should not be aligned.
			//Aligment only happens for the endian boolean on version 9 and greater.
			//This coincides with endianess being stored in the header on version 9 and greater.
			return num switch
			{
				< 0 => throw new EndOfStreamException(),
				_ => SwapEndianess = num != 0,
			};
		}
		else
		{
			return header.Endianess;
		}
	}

	private void Read(SerializedReader reader, SerializedFileHeader header)
	{
		long metadataStart = reader.BaseStream.Position;
		if (HasSignature(reader.Generation))
		{
			string signature = reader.ReadStringZeroTerm();
			if (!UnityVersion.TryParse(signature, out UnityVersion version, out _))
			{
				// Assume version is stripped if it can't be parsed.
				version = default;
			}
			UnityVersion = version;
			reader.Version = version;
		}
		if (HasPlatform(reader.Generation))
		{
			TargetPlatform = (BuildTarget)reader.ReadUInt32();
		}

		EnableTypeTree = ReadEnableTypeTree(reader);

		Types = reader.ReadSerializedTypeArray<SerializedType>(EnableTypeTree);

		if (HasLongFileID(reader.Generation))
		{
			LongFileID = reader.ReadUInt32();
		}

		Object = reader.ReadObjectInfoArray(LongFileID != 0, Types, header.DataOffset);

		if (HasScriptTypes(reader.Generation))
		{
			ScriptTypes = reader.ReadLocalSerializedObjectIdentifierArray();
		}

		Externals = reader.ReadFileIdentifierArray();

		if (HasRefTypes(reader.Generation))
		{
			RefTypes = reader.ReadSerializedTypeArray<SerializedTypeReference>(EnableTypeTree);
		}
		if (reader.Generation >= FormatVersion.SharedSubtreeSupport)
		{
			int count = reader.ReadInt32();
			if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 20)
			{
				throw new InvalidDataException($"Invalid shared subtree count: {count}.");
			}
			SharedSubtrees = new TypeTree[count];
			for (int i = 0; i < count; i++)
			{
				TypeTree subtree = new();
				subtree.ReadBlob(reader);
				SharedSubtrees[i] = subtree;
			}
			LinkSharedSubtrees(Types, RefTypes, SharedSubtrees);
		}
		if (HasUserInformation(reader.Generation))
		{
			UserInformation = reader.ReadStringZeroTerm();
		}
		if (reader.Generation >= FormatVersion.DataComponentOwners)
		{
			ReadDataComponentTables(reader, checked(metadataStart + header.MetadataSize));
		}
	}

	private void ReadDataComponentTables(SerializedReader reader, long metadataEnd)
	{
		DataComponentOwners = new DataComponentOwner[ReadCount(16, "owner")];
		for (int i = 0; i < DataComponentOwners.Length; i++)
		{
			reader.AlignStream();
			DataComponentOwners[i] = new(reader.ReadInt64(), reader.ReadInt64());
		}
		if (reader.Generation >= FormatVersion.DataComponentPrefabFields)
		{
			bool hasHideFlags = reader.Generation < FormatVersion.DataComponentHideFlagsInPayload;
			DataComponentPrefabFields = new DataComponentPrefabFields[ReadCount(hasHideFlags ? 40 : 36, "prefab fields")];
			for (int i = 0; i < DataComponentPrefabFields.Length; i++)
			{
				reader.AlignStream();
				long fileID = reader.ReadInt64();
				uint hideFlags = hasHideFlags ? reader.ReadUInt32() : 0;
				DataComponentPrefabFields[i] = new(fileID, reader.ReadInt32(), reader.ReadInt64(),
					reader.ReadInt64(), reader.ReadInt64(), hideFlags);
			}
		}

		int ReadCount(int rowSize, string table)
		{
			Stream stream = reader.BaseStream;
			long limit = Math.Min(metadataEnd, stream.Length);
			if (limit - stream.Position < sizeof(int))
			{
				throw new InvalidDataException($"Missing data component {table} count.");
			}
			int count = reader.ReadInt32();
			long padding = count > 0 ? (-stream.Position & 3) : 0;
			if (count < 0 || padding + (long)rowSize * count > limit - stream.Position)
			{
				throw new InvalidDataException($"Invalid data component {table} count: {count}.");
			}
			return count;
		}
	}

	private static bool ReadEnableTypeTree(SerializedReader reader)
	{
		if (HasEnableTypeTree(reader.Generation))
		{
			return reader.ReadBoolean();
		}
		else
		{
			return true;
		}
	}

	internal void Write(SerializedWriter writer)
	{
		if (HasEndian(writer.Generation))
		{
			writer.Write(writer.EndianType == EndianType.BigEndian ? (byte)1 : (byte)0);
		}
		if (HasSignature(writer.Generation))
		{
			writer.WriteStringZeroTerm(UnityVersion.ToString());
		}
		if (HasPlatform(writer.Generation))
		{
			writer.Write((uint)TargetPlatform);
		}
		if (HasEnableTypeTree(writer.Generation))
		{
			writer.Write(EnableTypeTree);
		}

		bool enableTypeTree = !HasEnableTypeTree(writer.Generation) || EnableTypeTree;
		writer.WriteSerializedTypeArray(Types, enableTypeTree);
		if (HasLongFileID(writer.Generation))
		{
			writer.Write(LongFileID);
		}

		writer.WriteObjectInfoArray(Object);

		if (HasScriptTypes(writer.Generation))
		{
			writer.WriteLocalSerializedObjectIdentifierArray(ScriptTypes);
		}
		writer.WriteFileIdentifierArray(Externals);
		if (HasRefTypes(writer.Generation))
		{
			writer.WriteSerializedTypeArray(RefTypes, EnableTypeTree);
		}
		if (writer.Generation >= FormatVersion.SharedSubtreeSupport)
		{
			writer.Write(SharedSubtrees.Length);
			foreach (TypeTree subtree in SharedSubtrees)
			{
				subtree.WriteBlob(writer);
			}
		}
		if (HasUserInformation(writer.Generation))
		{
			writer.WriteStringZeroTerm(UserInformation);
		}
		if (writer.Generation >= FormatVersion.DataComponentOwners)
		{
			writer.Write(DataComponentOwners.Length);
			foreach (DataComponentOwner owner in DataComponentOwners)
			{
				writer.AlignStream();
				writer.Write(owner.FileID);
				writer.Write(owner.OwnerFileID);
			}
		}
		if (writer.Generation >= FormatVersion.DataComponentPrefabFields)
		{
			writer.Write(DataComponentPrefabFields.Length);
			foreach (DataComponentPrefabFields fields in DataComponentPrefabFields)
			{
				writer.AlignStream();
				writer.Write(fields.FileID);
				if (writer.Generation < FormatVersion.DataComponentHideFlagsInPayload)
				{
					writer.Write(fields.HideFlags);
				}
				writer.Write(fields.CorrespondingSourceOwnerFileIndex);
				writer.Write(fields.CorrespondingSourceOwnerPathID);
				writer.Write(fields.PrefabInstanceFileID);
				writer.Write(fields.PrefabAssetFileID);
			}
		}
	}

	public UnityVersion UnityVersion { get; set; }
	public BuildTarget TargetPlatform { get; set; }
	public bool EnableTypeTree { get; set; }
	public SerializedType[] Types { get; set; } = [];
	/// <summary>
	/// Indicate that <see cref="ObjectInfo.FileID"/> is 8 bytes size<br/>
	/// Serialized files with this field enabled supposedly don't exist
	/// </summary>
	public uint LongFileID { get; set; }
	public bool SwapEndianess { get; set; }
	public ObjectInfo[] Object { get; set; } = [];
	public LocalSerializedObjectIdentifier[] ScriptTypes { get; set; } = [];
	public FileIdentifier[] Externals { get; set; } = [];
	public Utf8String UserInformation { get; set; } = Utf8String.Empty;
	public SerializedTypeReference[] RefTypes { get; set; } = [];
	public TypeTree[] SharedSubtrees { get; set; } = [];
	public DataComponentOwner[] DataComponentOwners { get; set; } = [];
	public DataComponentPrefabFields[] DataComponentPrefabFields { get; set; } = [];

	internal static void LinkSharedSubtrees(SerializedType[] types, SerializedTypeReference[] refTypes, TypeTree[] subtrees)
	{
		if (subtrees.Length == 0)
		{
			return;
		}
		Dictionary<SerializedTypeBase.Hash128, TypeTree> lookup = subtrees.ToDictionary(tree => tree.ContentHash);
		foreach (TypeTree tree in types.Select(type => type.OldType).Concat(refTypes.Select(type => type.OldType)).Concat(subtrees))
		{
			tree.SharedSubtrees = lookup;
		}
	}
}
