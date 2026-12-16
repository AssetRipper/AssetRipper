using AssetRipper.IO.Endian;
using AssetRipper.IO.Files.ResourceFiles;
using AssetRipper.IO.Files.SerializedFiles.IO;
using AssetRipper.IO.Files.SerializedFiles.Parser;
using AssetRipper.IO.Files.SerializedFiles.Parser.TypeTrees;
using AssetRipper.IO.Files.Streams;
using AssetRipper.IO.Files.Streams.Smart;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AssetRipper.IO.Files.SerializedFiles;

/// <summary>
/// Serialized files contain binary serialized objects and optional run-time type information.
/// They have file name extensions like .asset, .assets, .sharedAssets but may also have no extension at all
/// </summary>
public sealed class SerializedFile : FileBase
{
	private FileIdentifier[]? m_dependencies;
	private ObjectInfo[]? m_objects;
	private SerializedType[]? m_types;
	private LocalSerializedObjectIdentifier[]? m_scriptTypes;
	private SerializedTypeReference[]? m_refTypes;
	private TypeTree[]? m_sharedSubtrees;
	private DataComponentOwner[]? m_dataComponentOwners;
	private DataComponentPrefabFields[]? m_dataComponentPrefabFields;

	public FormatVersion Generation { get; private set; }
	public UnityVersion Version { get; private set; }
	public BuildTarget Platform { get; private set; }
	public TransferInstructionFlags Flags
	{
		get
		{
			TransferInstructionFlags flags;
			if (SerializedFileMetadata.HasPlatform(Generation) && Platform == BuildTarget.NoTarget)
			{
				if (FilePath.EndsWith(".unity", StringComparison.Ordinal))
				{
					flags = TransferInstructionFlags.SerializeEditorMinimalScene;
				}
				else
				{
					flags = TransferInstructionFlags.NoTransferInstructionFlags;
				}
			}
			else
			{
				flags = TransferInstructionFlags.SerializeGameRelease;
			}

			if (SpecialFileNames.IsEngineResource(Name) || (Generation < FormatVersion.Unknown_10 && SpecialFileNames.IsBuiltinExtra(Name)))
			{
				flags |= TransferInstructionFlags.IsBuiltinResourcesFile;
			}
			if (EndianType is EndianType.BigEndian)
			{
				flags |= TransferInstructionFlags.SwapEndianess;
			}
			return flags;
		}
	}
	public EndianType EndianType { get; private set; }
	public ReadOnlySpan<FileIdentifier> Dependencies => m_dependencies;
	public ReadOnlySpan<ObjectInfo> Objects => m_objects;
	public ReadOnlySpan<SerializedType> Types => m_types;
	public ReadOnlySpan<LocalSerializedObjectIdentifier> ScriptTypes => m_scriptTypes;
	public IReadOnlyList<SerializedTypeReference> RefTypes => m_refTypes ?? [];
	public ReadOnlySpan<TypeTree> SharedSubtrees => m_sharedSubtrees;
	public ReadOnlySpan<DataComponentOwner> DataComponentOwners => m_dataComponentOwners;
	public ReadOnlySpan<DataComponentPrefabFields> DataComponentPrefabFields => m_dataComponentPrefabFields;
	public bool HasTypeTree { get; private set; }
	public Utf8String UserInformation { get; private set; } = Utf8String.Empty;

	/// <summary>Loads available hash-named blobs from a .typetreedata archive, without inlining them on write.</summary>
	public void ResolveExternalTypeTrees(IReadOnlyDictionary<string, ResourceFile> blobs)
	{
		if (!HasTypeTree || Generation < FormatVersion.ExtractedTypeTreeSupport)
		{
			return;
		}
		foreach (SerializedType type in Types)
		{
			Resolve(type.OldType);
		}
		foreach (SerializedTypeReference type in RefTypes)
		{
			Resolve(type.OldType);
		}
		foreach (TypeTree subtree in SharedSubtrees)
		{
			Resolve(subtree);
		}

		void Resolve(TypeTree tree)
		{
			if (tree.BlobVersion == 0 && blobs.TryGetValue(tree.ContentHash.ToString(), out ResourceFile? blob))
			{
				using SmartStream stream = blob.Stream.CreatePartial(0, blob.Stream.Length);
				using SerializedReader reader = new(stream, EndianType, Generation);
				tree.ReadExternalBlob(reader);
			}
		}
	}

	private static EndianType GetEndianType(SerializedFileHeader header, SerializedFileMetadata metadata)
	{
		bool swapEndianess = SerializedFileHeader.HasEndianess(header.Version) ? header.Endianess : metadata.SwapEndianess;
		return swapEndianess ? EndianType.BigEndian : EndianType.LittleEndian;
	}

	public static bool IsSerializedFile(Stream stream)
	{
		using EndianReader reader = new EndianReader(stream, EndianType.BigEndian);
		return SerializedFileHeader.IsSerializedFileHeader(reader, stream.Length);
	}

	public static bool IsSerializedFile(string filePath, FileSystem fileSystem)
	{
		using Stream stream = MultiFileStream.OpenRead(filePath, fileSystem);
		return IsSerializedFile(stream);
	}

	public override string ToString()
	{
		return NameFixed;
	}

	public override void Read(SmartStream stream)
	{
		SerializedFileHeader header = new();
		header.Read(stream);
		if (SerializedFileMetadata.IsMetadataAtTheEnd(header.Version))
		{
			stream.Position = header.FileSize - header.MetadataSize;
		}
		SerializedFileMetadata metadata = new();
		metadata.Read(stream, header);

		SetProperties(header, metadata);
	}

	private void SetProperties(SerializedFileHeader header, SerializedFileMetadata metadata)
	{
		Generation = header.Version;
		Version = metadata.UnityVersion;
		Platform = metadata.TargetPlatform;
		EndianType = GetEndianType(header, metadata);
		m_dependencies = metadata.Externals;
		m_objects = metadata.Object;
		m_types = metadata.Types;
		m_scriptTypes = metadata.ScriptTypes;
		m_refTypes = metadata.RefTypes;
		m_sharedSubtrees = metadata.SharedSubtrees;
		m_dataComponentOwners = metadata.DataComponentOwners;
		m_dataComponentPrefabFields = metadata.DataComponentPrefabFields;
		HasTypeTree = metadata.EnableTypeTree;
		UserInformation = metadata.UserInformation;
	}

	public override void Write(Stream stream)
	{
		long initialPosition = stream.Position;
		SerializedFileHeader header = new()
		{
			Version = Generation,
			Endianess = EndianType == EndianType.BigEndian,
		};
		header.Write(stream);

		using SerializedWriter writer = new(stream, EndianType, Generation, Version);
		SerializedFileMetadata metadata = new()
		{
			UnityVersion = Version,
			TargetPlatform = Platform,
			Externals = m_dependencies ?? [],
			Object = m_objects ?? [],
			Types = m_types ?? [],
			ScriptTypes = m_scriptTypes ?? [],
			RefTypes = m_refTypes ?? [],
			SharedSubtrees = m_sharedSubtrees ?? [],
			DataComponentOwners = m_dataComponentOwners ?? [],
			DataComponentPrefabFields = m_dataComponentPrefabFields ?? [],
			EnableTypeTree = HasTypeTree,
			UserInformation = UserInformation,
		};
		long metadataPosition;
		long metadataSize;
		long objectDataPosition;
		if (SerializedFileMetadata.IsMetadataAtTheEnd(Generation))
		{
			AlignStream(writer, 16); // objectDataPosition must be aligned to 16 bytes
			objectDataPosition = stream.Position;
			WriteObjectData(writer, metadata.Object);
			metadataPosition = stream.Position;
			metadata.Write(writer);
			metadataSize = stream.Position - metadataPosition;
		}
		else
		{
			metadataPosition = stream.Position;
			metadata.Write(writer);
			metadataSize = stream.Position - metadataPosition;
			AlignStream(writer, 16); // objectDataPosition must be aligned to 16 bytes
			objectDataPosition = stream.Position;
			WriteObjectData(writer, metadata.Object);
		}

		long finalPosition = stream.Position;

		stream.Position = initialPosition;
		header.FileSize = finalPosition - initialPosition;
		header.MetadataSize = metadataSize;
		header.DataOffset = objectDataPosition - initialPosition;
		header.Write(new EndianWriter(stream, EndianType.BigEndian));

		stream.Position = finalPosition;

		static void WriteObjectData(SerializedWriter writer, ObjectInfo[] objects)
		{
			foreach (ObjectInfo objectInfo in objects)
			{
				if (objectInfo.ObjectData is not null)
				{
					writer.Write(objectInfo.ObjectData);
				}
				AlignStream(writer, 8); // each object data must be aligned to 8 bytes
			}
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		static void AlignStream(SerializedWriter writer, [ConstantExpected] int alignment)
		{
			Debug.Assert(alignment > 0);
			Debug.Assert(BitOperations.IsPow2(alignment));
			long bytesSinceLastAlignment = writer.BaseStream.Position & (alignment - 1);
			if (bytesSinceLastAlignment != 0)
			{
				int padding = alignment - (int)bytesSinceLastAlignment;
				Span<byte> buffer = stackalloc byte[padding];
				buffer.Clear();
				writer.Write(buffer);
			}
		}
	}

	public static SerializedFile FromFile(string filePath, FileSystem fileSystem)
	{
		string fileName = fileSystem.Path.GetFileName(filePath);
		SmartStream stream = SmartStream.OpenRead(filePath, fileSystem);
		return SerializedFileScheme.Default.Read(stream, filePath, fileName);
	}

	public static SerializedFile FromBuilder(SerializedFileBuilder builder)
	{
		SerializedFile file = new()
		{
			Generation = builder.Generation,
			Version = builder.Version,
			Platform = builder.Platform,
			EndianType = builder.EndianType,
			m_dependencies = builder.Dependencies.ToArray(),
			m_objects = builder.Objects.ToArray(),
			m_types = builder.Types.ToArray(),
			m_scriptTypes = builder.ScriptTypes.ToArray(),
			m_refTypes = builder.RefTypes.ToArray(),
			m_sharedSubtrees = builder.SharedSubtrees.ToArray(),
			m_dataComponentOwners = builder.DataComponentOwners.ToArray(),
			m_dataComponentPrefabFields = builder.DataComponentPrefabFields.ToArray(),
			HasTypeTree = builder.HasTypeTree,
			UserInformation = builder.UserInformation,
		};
		SerializedFileMetadata.LinkSharedSubtrees(file.m_types, file.m_refTypes, file.m_sharedSubtrees);
		return file;
	}
}
