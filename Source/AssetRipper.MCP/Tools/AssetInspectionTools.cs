using AssetRipper.Assets;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.Processing;
using AssetRipper.Processing.Prefabs;
using AssetRipper.Processing.Textures;
using AssetRipper.SourceGenerated.Classes.ClassID_1;
using AssetRipper.SourceGenerated.Classes.ClassID_114;
using AssetRipper.SourceGenerated.Classes.ClassID_115;
using AssetRipper.SourceGenerated.Classes.ClassID_156;
using UnityComponent = AssetRipper.SourceGenerated.Classes.ClassID_2.IComponent;
using AssetRipper.SourceGenerated.Classes.ClassID_21;
using AssetRipper.SourceGenerated.Classes.ClassID_25;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Classes.ClassID_33;
using AssetRipper.SourceGenerated.Classes.ClassID_4;
using AssetRipper.SourceGenerated.Classes.ClassID_43;
using AssetRipper.SourceGenerated.Classes.ClassID_82;
using AssetRipper.SourceGenerated.Classes.ClassID_83;
using AssetRipper.SourceGenerated.Extensions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AssetRipper.MCP.Tools;

[McpServerToolType]
public sealed class AssetInspectionTools(RipperSession session)
{
	private const int DefaultMaxChars = 32_000;
	private const int MaxAllowedChars = 200_000;

	[McpServerTool(Name = "get_asset_info", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Asset Info")]
	[Description("Returns detailed metadata, key references, type-specific properties (texture size/format, mesh vertex/submesh count, audio info, script info), and available extraction capabilities for a single asset.")]
	public AssetInfoDto GetAssetInfo(
		[Description("Asset ID in '<collectionId>#<pathId>' format (e.g. '/:0#12345').")]
		string assetId)
	{
		IUnityObjectBase asset = ResolveAssetOrThrow(assetId);
		string collectionId = AssetAddressing.GetCollectionId(asset.Collection);
		string? sceneName = asset.MainAsset is SceneHierarchyObject sho ? sho.Scene.Name : null;

		List<AssetReferencePropertyDto> refs = BuildReferenceProperties(asset);
		List<KeyValuePropertyDto> props = BuildCustomProperties(asset);

		return new AssetInfoDto(
			AssetAddressing.GetAssetId(asset),
			collectionId,
			asset.Collection.Name,
			asset.PathID,
			asset.ClassID,
			asset.ClassName,
			asset.GetBestName(),
			asset.OriginalPath,
			asset.OverridePath,
			string.IsNullOrEmpty(asset.AssetBundleName) ? null : asset.AssetBundleName,
			sceneName,
			AssetExtractor.GetCapabilities(asset),
			refs,
			props);
	}

	[McpServerTool(Name = "get_asset_yaml", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Asset YAML")]
	[Description("Serializes a single asset to Unity YAML. Supports offset/maxChars slicing to prevent context overflow, and optional outputPath to write the full YAML directly to disk.")]
	public TextContentSliceDto GetAssetYaml(
		[Description("Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("Character offset for paginated reading (default 0).")]
		int offset = 0,
		[Description("Maximum characters to return inline (1-200000, default 32000).")]
		int maxChars = DefaultMaxChars,
		[Description("Optional file or directory path to save the full YAML content to disk.")]
		string? outputPath = null)
	{
		IUnityObjectBase asset = ResolveAssetOrThrow(assetId);
		string fullText = AssetExtractor.SerializeToYaml(asset);
		return SliceAndMaybeSave(AssetAddressing.GetAssetId(asset), "yaml", fullText, $"{AssetExtractor.SanitizeFileName(asset.GetBestName())}.yaml", offset, maxChars, outputPath);
	}

	[McpServerTool(Name = "get_asset_json", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Asset JSON")]
	[Description("Serializes a single asset to AssetRipper JSON. Supports offset/maxChars slicing and optional outputPath to save full JSON to disk.")]
	public TextContentSliceDto GetAssetJson(
		[Description("Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("Character offset for paginated reading (default 0).")]
		int offset = 0,
		[Description("Maximum characters to return inline (1-200000, default 32000).")]
		int maxChars = DefaultMaxChars,
		[Description("Optional file or directory path to save the full JSON content to disk.")]
		string? outputPath = null)
	{
		IUnityObjectBase asset = ResolveAssetOrThrow(assetId);
		string fullText = AssetExtractor.SerializeToJson(asset);
		return SliceAndMaybeSave(AssetAddressing.GetAssetId(asset), "json", fullText, $"{AssetExtractor.SanitizeFileName(asset.GetBestName())}.json", offset, maxChars, outputPath);
	}

	[McpServerTool(Name = "get_asset_text", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Asset Text")]
	[Description("Reads text content from a TextAsset, Shader, or MonoScript. Supports offset/maxChars slicing and optional outputPath to save full text to disk.")]
	public TextContentSliceDto GetAssetText(
		[Description("Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("Character offset for paginated reading (default 0).")]
		int offset = 0,
		[Description("Maximum characters to return inline (1-200000, default 32000).")]
		int maxChars = DefaultMaxChars,
		[Description("Optional file or directory path to save the full text content to disk.")]
		string? outputPath = null)
	{
		GameData gameData = session.RequireLoaded();
		IUnityObjectBase asset = ResolveAssetOrThrow(gameData, assetId);
		string fullText = AssetExtractor.GetTextContent(asset, gameData.AssemblyManager);
		string fileName = AssetExtractor.GetTextFileName(asset);
		return SliceAndMaybeSave(AssetAddressing.GetAssetId(asset), "text", fullText, fileName, offset, maxChars, outputPath);
	}

	[McpServerTool(Name = "extract_asset", ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, Title = "Extract Single Asset")]
	[Description("Extracts a single asset to disk (Texture2D/Sprite/TerrainData as image, AudioClip as audio/wav, Mesh as .glb, Font as ttf/otf, VideoClip, TextAsset/Shader/MonoScript, RawDataObject, or YAML/JSON). Returns the written file path and metadata.")]
	public ExtractedFileResultDto ExtractAsset(
		[Description("Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("Optional destination file or directory path. If omitted, writes to a temporary AssetRipper.MCP folder.")]
		string? outputPath = null,
		[Description("Optional target format override (e.g. 'png', 'jpg', 'wav', 'yaml', 'json', 'raw').")]
		string? format = null)
	{
		GameData gameData = session.RequireLoaded();
		IUnityObjectBase asset = ResolveAssetOrThrow(gameData, assetId);
		ExtractedPayload payload = AssetExtractor.Extract(asset, gameData.AssemblyManager, format);
		string filePath = AssetExtractor.ResolveOutputFilePath(outputPath, payload.SuggestedFileName);
		File.WriteAllBytes(filePath, payload.Bytes);

		return new ExtractedFileResultDto(
			AssetAddressing.GetAssetId(asset),
			payload.Kind,
			payload.Extension,
			payload.MimeType,
			payload.Bytes.LongLength,
			filePath,
			payload.Width,
			payload.Height);
	}

	[McpServerTool(Name = "get_texture_image", ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, Title = "Get Texture Image")]
	[Description("Decodes a Texture2D, Sprite, SpriteInformationObject, or TerrainData heightmap into an image file (default PNG). Set inlineImage=true to also return the image inline as an MCP ImageContentBlock for multimodal inspection.")]
	public CallToolResult GetTextureImage(
		[Description("Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("Image format extension: png (default), jpeg/jpg, bmp, tga, exr, hdr.")]
		string format = "png",
		[Description("Optional destination file or directory path. If omitted, writes to a temporary folder unless saveToDisk is false.")]
		string? outputPath = null,
		[Description("If true, returns an MCP ImageContentBlock inline in addition to metadata JSON (default false).")]
		bool inlineImage = false,
		[Description("Whether to write the decoded image file to disk (default true).")]
		bool saveToDisk = true)
	{
		IUnityObjectBase asset = ResolveAssetOrThrow(assetId);
		DecodedImageResult decoded = AssetExtractor.DecodeImage(asset, format);

		string savedPath = string.Empty;
		if (saveToDisk || !string.IsNullOrWhiteSpace(outputPath))
		{
			string fileName = $"{AssetExtractor.SanitizeFileName(asset.GetBestName())}.{decoded.Extension}";
			savedPath = AssetExtractor.ResolveOutputFilePath(outputPath, fileName);
			File.WriteAllBytes(savedPath, decoded.Bytes);
		}

		ExtractedFileResultDto meta = new(
			AssetAddressing.GetAssetId(asset),
			"image",
			decoded.Extension,
			decoded.MimeType,
			decoded.Bytes.LongLength,
			savedPath,
			decoded.Width,
			decoded.Height);

		string metaJson = JsonSerializer.Serialize(meta, McpJsonContext.Default.ExtractedFileResultDto);
		List<ContentBlock> blocks = [new TextContentBlock { Text = metaJson }];

		if (inlineImage)
		{
			blocks.Add(ImageContentBlock.FromBytes(decoded.Bytes, decoded.MimeType));
		}

		return new CallToolResult
		{
			Content = blocks,
			IsError = false,
		};
	}

	private IUnityObjectBase ResolveAssetOrThrow(string assetId)
	{
		return ResolveAssetOrThrow(session.RequireLoaded(), assetId);
	}

	private static IUnityObjectBase ResolveAssetOrThrow(GameData gameData, string assetId)
	{
		if (!AssetAddressing.TryResolveAsset(gameData.GameBundle, assetId, out IUnityObjectBase? asset))
		{
			throw new ArgumentException($"Asset '{assetId}' could not be resolved. Ensure format is '<collectionId>#<pathId>' and exists in the loaded game.", nameof(assetId));
		}
		return asset;
	}

	private static TextContentSliceDto SliceAndMaybeSave(
		string assetId,
		string format,
		string fullText,
		string suggestedFileName,
		int offset,
		int maxChars,
		string? outputPath)
	{
		string? writtenPath = null;
		if (!string.IsNullOrWhiteSpace(outputPath))
		{
			writtenPath = AssetExtractor.ResolveOutputFilePath(outputPath, suggestedFileName);
			File.WriteAllText(writtenPath, fullText, Encoding.UTF8);
		}

		int safeOffset = Math.Clamp(offset, 0, fullText.Length);
		int safeMax = Math.Clamp(maxChars, 1, MaxAllowedChars);
		int take = Math.Min(safeMax, fullText.Length - safeOffset);
		string slice = take > 0 ? fullText.Substring(safeOffset, take) : string.Empty;
		bool truncated = (safeOffset + take) < fullText.Length;

		return new TextContentSliceDto(
			assetId,
			format,
			fullText.Length,
			safeOffset,
			slice.Length,
			truncated,
			writtenPath,
			slice);
	}

	private static List<AssetReferencePropertyDto> BuildReferenceProperties(IUnityObjectBase asset)
	{
		List<AssetReferencePropertyDto> list = [];

		void Add(string label, IUnityObjectBase target)
		{
			list.Add(new AssetReferencePropertyDto(label, AssetAddressing.GetAssetId(target), target.ClassName, target.GetBestName()));
		}

		if (asset.MainAsset is not null && !ReferenceEquals(asset.MainAsset, asset))
		{
			Add("MainAsset", asset.MainAsset);
		}

		switch (asset)
		{
			case UnityComponent component:
				if (component.GameObject_C2P is { } go)
				{
					Add("GameObject", go);
					if (component is IRenderer && go.TryGetComponent<IMeshFilter>()?.MeshP is { } rendererMesh)
					{
						Add("RendererMesh", rendererMesh);
					}
				}
				if (component is IMonoBehaviour mb && mb.ScriptP is { } monoScript)
				{
					Add("Script", monoScript);
				}
				else if (component is IMeshFilter mf && mf.MeshP is { } mesh)
				{
					Add("Mesh", mesh);
				}
				else if (component is IAudioSource audioSource && audioSource.AudioClipP is { } clip)
				{
					Add("AudioClip", clip);
				}
				break;
			case IGameObject gameObject:
				if (gameObject.TryGetComponent(out ITransform? transform))
				{
					Add("Transform", transform);
				}
				break;
			case IMaterial material:
				if (material.Shader_C21P is { } shader)
				{
					Add("Shader", shader);
				}
				break;
			case SpriteInformationObject spriteInfo:
				Add("Texture", spriteInfo.Texture);
				break;
		}

		return list;
	}

	private static List<KeyValuePropertyDto> BuildCustomProperties(IUnityObjectBase asset)
	{
		List<KeyValuePropertyDto> list = [];
		switch (asset)
		{
			case IMonoScript ms:
				AddScriptProps(list, ms);
				break;
			case IMonoBehaviour mb when mb.ScriptP is { } ms:
				AddScriptProps(list, ms);
				break;
			case ITexture2D tex:
				list.Add(new("Width", tex.Width_C28.ToString(CultureInfo.InvariantCulture)));
				list.Add(new("Height", tex.Height_C28.ToString(CultureInfo.InvariantCulture)));
				list.Add(new("Format", tex.Format_C28E.ToString()));
				break;
			case IMesh mesh:
				list.Add(new("VertexCount", mesh.VertexData.VertexCount.ToString(CultureInfo.InvariantCulture)));
				list.Add(new("SubmeshCount", mesh.SubMeshes.Count.ToString(CultureInfo.InvariantCulture)));
				break;
			case IAudioClip audio:
				list.Add(new("Channels", audio.Channels.ToString(CultureInfo.InvariantCulture)));
				list.Add(new("Frequency", audio.Frequency.ToString(CultureInfo.InvariantCulture)));
				list.Add(new("Length", audio.Length.ToString(CultureInfo.InvariantCulture)));
				break;
			case ITerrainData terrain:
				list.Add(new("Width", terrain.Heightmap.GetWidth().ToString(CultureInfo.InvariantCulture)));
				list.Add(new("Height", terrain.Heightmap.GetHeight().ToString(CultureInfo.InvariantCulture)));
				break;
		}
		return list;

		static void AddScriptProps(List<KeyValuePropertyDto> target, IMonoScript monoScript)
		{
			target.Add(new("AssemblyName", monoScript.AssemblyName));
			target.Add(new("Namespace", monoScript.Namespace));
			target.Add(new("ClassName", monoScript.ClassName_R));
		}
	}
}
