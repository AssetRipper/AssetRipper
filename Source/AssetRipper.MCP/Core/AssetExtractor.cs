using AssetRipper.Assets;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.Modules.Audio;
using AssetRipper.Export.Modules.Models;
using AssetRipper.Export.Modules.Textures;
using AssetRipper.Export.PrimaryContent;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Export.UnityProjects.Scripts;
using AssetRipper.Export.UnityProjects.Shaders;
using AssetRipper.Import.AssetCreation;
using AssetRipper.Import.Structure.Assembly;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.Processing.Textures;
using AssetRipper.SourceGenerated.Classes.ClassID_115;
using AssetRipper.SourceGenerated.Classes.ClassID_128;
using AssetRipper.SourceGenerated.Classes.ClassID_156;
using AssetRipper.SourceGenerated.Classes.ClassID_189;
using AssetRipper.SourceGenerated.Classes.ClassID_213;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Classes.ClassID_329;
using AssetRipper.SourceGenerated.Classes.ClassID_43;
using AssetRipper.SourceGenerated.Classes.ClassID_48;
using AssetRipper.SourceGenerated.Classes.ClassID_49;
using AssetRipper.SourceGenerated.Classes.ClassID_83;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.Yaml;
using SharpGLTF.Scenes;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace AssetRipper.MCP.Core;

public sealed record DecodedImageResult(
	byte[] Bytes,
	string Extension,
	string MimeType,
	int Width,
	int Height);

public sealed record ExtractedPayload(
	byte[] Bytes,
	string Kind,
	string Extension,
	string MimeType,
	string SuggestedFileName,
	int? Width = null,
	int? Height = null);

public static class AssetExtractor
{
	public static IReadOnlyList<string> GetCapabilities(IUnityObjectBase asset)
	{
		List<string> caps = ["yaml", "json"];
		if (HasText(asset))
		{
			caps.Add("text");
		}
		if (HasImage(asset))
		{
			caps.Add("image");
		}
		if (asset is IAudioClip)
		{
			caps.Add("audio");
		}
		if (asset is IMesh)
		{
			caps.Add("model");
		}
		if (HasFont(asset))
		{
			caps.Add("font");
		}
		if (HasVideo(asset))
		{
			caps.Add("video");
		}
		if (asset is RawDataObject { RawData.Length: > 0 })
		{
			caps.Add("binary");
		}
		return caps;
	}

	public static bool HasImage(IUnityObjectBase asset) => asset switch
	{
		IImageTexture texture => texture.CheckAssetIntegrity(),
		SpriteInformationObject spriteInfo => spriteInfo.Texture.CheckAssetIntegrity(),
		ISprite sprite => SpriteConverter.Supported(sprite),
		ITerrainData terrainData => terrainData.Heightmap.Heights.Count > 0,
		_ => false,
	};

	public static bool HasText(IUnityObjectBase asset) =>
		asset is IShader or IMonoScript or ITextAsset { Script_C49.IsEmpty: false };

	public static bool HasFont(IUnityObjectBase asset) =>
		asset is IFont font && TryGetFontData(font, out _, out _, out _);

	public static bool HasVideo(IUnityObjectBase asset) =>
		asset is IVideoClip clip && clip.CheckIntegrity();

	public static string SerializeToJson(IUnityObjectBase asset)
	{
		StringWriter stringWriter = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		asset.WalkStandard(new DefaultJsonWalker(stringWriter));
		return stringWriter.ToString();
	}

	public static string SerializeToYaml(IUnityObjectBase asset)
	{
		using StringWriter stringWriter = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		YamlWriter writer = new();
		writer.WriteHead(stringWriter);
		YamlDocument document = new YamlWalker().ExportYamlDocument(asset, ExportIdHandler.GetMainExportID(asset));
		writer.WriteDocument(document);
		writer.WriteTail(stringWriter);
		return stringWriter.ToString();
	}

	public static string GetTextContent(IUnityObjectBase asset, IAssemblyManager assemblyManager)
	{
		return asset switch
		{
			IShader shader => shader.Has_Script() && !shader.Script.IsEmpty ? shader.Script : DumpShaderDataAsText(shader),
			IMonoScript monoScript => GetMonoScriptText(monoScript, assemblyManager),
			ITextAsset textAsset => textAsset.Script_C49,
			_ => throw new InvalidOperationException($"Asset '{asset.GetBestName()}' ({asset.ClassName}) does not expose text content."),
		};
	}

	public static string GetTextFileName(IUnityObjectBase asset)
	{
		string baseName = SanitizeFileName(asset.GetBestName());
		return asset switch
		{
			IShader => $"{baseName}.shader",
			IMonoScript monoScript => $"{SanitizeFileName(monoScript.ClassName_R)}.cs",
			ITextAsset textAsset => $"{baseName}.{textAsset.GetBestExtension() ?? "txt"}",
			_ => $"{baseName}.txt",
		};
	}

	public static DecodedImageResult DecodeImage(IUnityObjectBase asset, string? formatExtension = "png")
	{
		string ext = string.IsNullOrWhiteSpace(formatExtension) ? "png" : formatExtension.Trim().TrimStart('.').ToLowerInvariant();
		if (ext == "raw")
		{
			byte[] raw = GetRawImageData(asset);
			if (raw.Length == 0)
			{
				throw new InvalidOperationException($"Asset '{asset.GetBestName()}' ({asset.ClassName}) has no raw image data.");
			}
			return new DecodedImageResult(raw, "raw", "application/octet-stream", 0, 0);
		}

		if (!ImageExportFormat.TryGetFromExtension(ext, out ImageExportFormat format))
		{
			throw new ArgumentException($"Unsupported image format '{ext}'. Supported examples: png, jpeg, jpg, bmp, tga, exr, hdr, raw.", nameof(formatExtension));
		}

		DirectBitmap bitmap = GetImageBitmap(asset);
		if (bitmap.IsEmpty)
		{
			throw new InvalidOperationException($"Image data could not be decoded for asset '{asset.GetBestName()}' ({asset.ClassName}).");
		}

		using MemoryStream ms = new();
		bitmap.Save(ms, format);
		string mime = ext switch
		{
			"jpg" or "jpeg" => "image/jpeg",
			"png" => "image/png",
			"webp" => "image/webp",
			"bmp" => "image/bmp",
			"gif" => "image/gif",
			_ => $"image/{ext}",
		};
		return new DecodedImageResult(ms.ToArray(), ext, mime, bitmap.Width, bitmap.Height);
	}

	public static ExtractedPayload Extract(IUnityObjectBase asset, IAssemblyManager assemblyManager, string? format = null)
	{
		string baseName = SanitizeFileName(asset.GetBestName());
		string? normalizedFormat = string.IsNullOrWhiteSpace(format) ? null : format.Trim().TrimStart('.').ToLowerInvariant();

		if (normalizedFormat is "yaml" or "yml")
		{
			byte[] bytes = Encoding.UTF8.GetBytes(SerializeToYaml(asset));
			return new ExtractedPayload(bytes, "yaml", "yaml", "text/yaml", $"{baseName}.yaml");
		}

		if (normalizedFormat is "json")
		{
			byte[] bytes = Encoding.UTF8.GetBytes(SerializeToJson(asset));
			return new ExtractedPayload(bytes, "json", "json", "application/json", $"{baseName}.json");
		}

		if (HasImage(asset) && normalizedFormat is not ("text" or "binary" or "raw"))
		{
			DecodedImageResult img = DecodeImage(asset, normalizedFormat ?? "png");
			return new ExtractedPayload(img.Bytes, "image", img.Extension, img.MimeType, $"{baseName}.{img.Extension}", img.Width, img.Height);
		}

		if (asset is IAudioClip clip)
		{
			if (!AudioClipDecoder.TryDecode(clip, out byte[]? data, out string? ext, out string? error))
			{
				throw new InvalidOperationException($"Audio clip '{asset.GetBestName()}' could not be decoded: {error ?? "unknown error"}");
			}

			if (ext is "ogg" && normalizedFormat is "wav")
			{
				byte[] wav = AudioConverter.OggToWav(data);
				if (wav.Length > 0)
				{
					data = wav;
					ext = "wav";
				}
			}

			return new ExtractedPayload(data, "audio", ext, $"audio/{ext}", $"{baseName}.{ext}");
		}

		if (asset is IMesh mesh)
		{
			SceneBuilder sceneBuilder = GlbMeshBuilder.Build(mesh);
			using MemoryStream ms = new();
			if (!GlbWriter.TryWrite(sceneBuilder, ms, out string? errorMessage))
			{
				throw new InvalidOperationException($"Mesh '{asset.GetBestName()}' could not be written as GLB: {errorMessage}");
			}
			return new ExtractedPayload(ms.ToArray(), "model", "glb", "model/gltf-binary", $"{baseName}.glb");
		}

		if (asset is IFont font && TryGetFontData(font, out byte[] fontData, out string? fontExt, out string? fontMime))
		{
			return new ExtractedPayload(fontData, "font", fontExt, fontMime, $"{baseName}.{fontExt}");
		}

		if (asset is IVideoClip videoClip && videoClip.TryGetExtensionFromPath(out string? videoExt) && videoClip.TryGetContent(out byte[]? videoBytes))
		{
			return new ExtractedPayload(videoBytes, "video", videoExt, $"video/{videoExt}", $"{baseName}.{videoExt}");
		}

		if (HasText(asset))
		{
			string text = GetTextContent(asset, assemblyManager);
			string fileName = GetTextFileName(asset);
			string ext = Path.GetExtension(fileName).TrimStart('.');
			return new ExtractedPayload(Encoding.UTF8.GetBytes(text), "text", string.IsNullOrEmpty(ext) ? "txt" : ext, "text/plain", fileName);
		}

		if (asset is RawDataObject { RawData.Length: > 0 } rawObj)
		{
			return new ExtractedPayload(rawObj.RawData, "binary", "bin", "application/octet-stream", $"{baseName}.bin");
		}

		// Fallback to YAML if no specialized media/text extractor applies.
		byte[] fallbackBytes = Encoding.UTF8.GetBytes(SerializeToYaml(asset));
		return new ExtractedPayload(fallbackBytes, "yaml", "yaml", "text/yaml", $"{baseName}.yaml");
	}

	public static string ResolveOutputFilePath(string? requestedOutputPath, string suggestedFileName)
	{
		if (string.IsNullOrWhiteSpace(requestedOutputPath))
		{
			string tempDir = Path.Join(Path.GetTempPath(), "AssetRipper.MCP", "extracted");
			Directory.CreateDirectory(tempDir);
			string uniquePrefix = Guid.NewGuid().ToString("N")[..8];
			return Path.Join(tempDir, $"{uniquePrefix}_{SanitizeFileName(suggestedFileName)}");
		}

		string fullPath = Path.GetFullPath(requestedOutputPath.Trim());
		if (Directory.Exists(fullPath) || requestedOutputPath.EndsWith(Path.DirectorySeparatorChar) || requestedOutputPath.EndsWith(Path.AltDirectorySeparatorChar))
		{
			Directory.CreateDirectory(fullPath);
			return Path.Join(fullPath, SanitizeFileName(suggestedFileName));
		}

		string? parent = Path.GetDirectoryName(fullPath);
		if (!string.IsNullOrEmpty(parent))
		{
			Directory.CreateDirectory(parent);
		}
		return fullPath;
	}

	public static string SanitizeFileName(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return "unnamed";
		}

		char[] invalid = Path.GetInvalidFileNameChars();
		StringBuilder sb = new(name.Length);
		foreach (char c in name)
		{
			sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
		}
		string sanitized = sb.ToString().Trim();
		return string.IsNullOrEmpty(sanitized) ? "unnamed" : sanitized;
	}

	private static DirectBitmap GetImageBitmap(IUnityObjectBase asset) => asset switch
	{
		IImageTexture texture => TextureConverter.TryConvertToBitmap(texture, out DirectBitmap bmp) ? bmp : DirectBitmap.Empty,
		SpriteInformationObject spriteInfo => TextureConverter.TryConvertToBitmap(spriteInfo.Texture, out DirectBitmap bmp) ? bmp : DirectBitmap.Empty,
		ISprite sprite => SpriteConverter.TryConvertToBitmap(sprite, out DirectBitmap bmp) ? bmp : DirectBitmap.Empty,
		ITerrainData terrainData => TerrainHeatmap.GetBitmap(terrainData),
		_ => DirectBitmap.Empty,
	};

	private static byte[] GetRawImageData(IUnityObjectBase asset) => asset switch
	{
		ITexture2D texture => texture.GetImageData(),
		SpriteInformationObject spriteInfo => spriteInfo.Texture.GetImageData(),
		ISprite sprite => sprite.TryGetTexture()?.GetImageData() ?? [],
		ITerrainData terrainData => MemoryMarshal.AsBytes(terrainData.Heightmap.Heights.GetSpan()).ToArray(),
		_ => [],
	};

	private static bool TryGetFontData(IFont font, out byte[] data, [NotNullWhen(true)] out string? extension, [NotNullWhen(true)] out string? mimeType)
	{
		data = font.FontData;
		if (data is { Length: >= 4 })
		{
			(extension, mimeType) = (data[0], data[1], data[2], data[3]) switch
			{
				(0x4F, 0x54, 0x54, 0x4F) => ("otf", "font/otf"),
				(0x00, 0x01, 0x00, 0x00) => ("ttf", "font/ttf"),
				(0x74, 0x74, 0x63, 0x66) => ("ttc", "font/collection"),
				_ => ("dat", "application/octet-stream"),
			};
			return true;
		}

		extension = null;
		mimeType = null;
		return false;
	}

	private static string DumpShaderDataAsText(IShader shader)
	{
		InvariantStringWriter writer = new();
		DummyShaderTextExporter.ExportShader(shader, writer);
		return writer.ToString();
	}

	private static string GetMonoScriptText(IMonoScript monoScript, IAssemblyManager assemblyManager)
	{
		if (!monoScript.IsScriptPresents(assemblyManager))
		{
			return $"// Script not present in loaded assemblies.\n{EmptyScript.GetContent(monoScript)}";
		}

		return EmptyScript.GetContent(monoScript);
	}

	private sealed class InvariantStringWriter : StringWriter
	{
		public override IFormatProvider FormatProvider => CultureInfo.InvariantCulture;
	}
}
