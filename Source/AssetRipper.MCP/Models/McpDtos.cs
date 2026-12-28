using AssetRipper.MCP.Core;
using System.Text.Json.Serialization;

namespace AssetRipper.MCP.Models;

public sealed record ServerInfoDto(
	string ServerName,
	string McpServerVersion,
	string AssetRipperVersion,
	bool IsLoaded,
	IReadOnlyList<string> LoadedPaths,
	JobSummaryDto? ActiveJob,
	string AddressingFormatHint);

public sealed record SimpleMessageDto(
	bool Success,
	string Message);

public sealed record CancelJobResultDto(
	bool Found,
	bool CancelRequested,
	string Message);

public sealed record ClassCountDto(
	string ClassName,
	int Count);

public sealed record GameSummaryDto(
	IReadOnlyList<string> LoadedPaths,
	string ScriptingBackend,
	bool AssembliesLoaded,
	int AssemblyCount,
	int BundleCount,
	int CollectionCount,
	int SceneCount,
	int TotalAssetCount,
	int ResourceFileCount,
	int FailedFileCount,
	IReadOnlyList<string> UnityVersions,
	IReadOnlyList<ClassCountDto> TopAssetClasses);

public sealed record BundleChildDto(
	string BundlePath,
	string Name,
	int ChildBundleCount,
	int CollectionCount,
	int ResourceCount,
	int FailedFileCount);

public sealed record CollectionSummaryDto(
	string CollectionId,
	string Name,
	string BundlePath,
	string BundleName,
	string Version,
	int AssetCount,
	bool IsScene,
	string? SceneName);

public sealed record ResourceSummaryDto(
	string ResourceId,
	string Name,
	string BundlePath,
	string FilePath);

public sealed record FailedFileSummaryDto(
	string FailedFileId,
	string Name,
	string BundlePath,
	string FilePath,
	string ErrorSummary);

public sealed record FailedFileDetailDto(
	string FailedFileId,
	string Name,
	string BundlePath,
	string FilePath,
	string StackTrace);

public sealed record BundleDetailDto(
	string BundlePath,
	string? ParentBundlePath,
	string Name,
	int TotalChildBundles,
	int TotalCollections,
	int TotalResources,
	int TotalFailedFiles,
	int Offset,
	int Limit,
	IReadOnlyList<BundleChildDto> ChildBundles,
	IReadOnlyList<CollectionSummaryDto> Collections,
	IReadOnlyList<ResourceSummaryDto> Resources,
	IReadOnlyList<FailedFileSummaryDto> FailedFiles);

public sealed record PagedResultDto<T>(
	int TotalCount,
	int Offset,
	int Limit,
	bool HasMore,
	IReadOnlyList<T> Items);

public sealed record SceneSummaryDto(
	string Name,
	string Path,
	string Guid,
	IReadOnlyList<string> CollectionIds);

public sealed record AssetSummaryDto(
	string AssetId,
	string CollectionId,
	string CollectionName,
	long PathId,
	int ClassId,
	string ClassName,
	string Name,
	string? OriginalPath,
	string? AssetBundleName);

public sealed record AssetReferencePropertyDto(
	string Label,
	string TargetAssetId,
	string TargetClassName,
	string TargetName);

public sealed record KeyValuePropertyDto(
	string Key,
	string Value);

public sealed record AssetInfoDto(
	string AssetId,
	string CollectionId,
	string CollectionName,
	long PathId,
	int ClassId,
	string ClassName,
	string Name,
	string? OriginalPath,
	string? OverridePath,
	string? AssetBundleName,
	string? SceneName,
	IReadOnlyList<string> Capabilities,
	IReadOnlyList<AssetReferencePropertyDto> References,
	IReadOnlyList<KeyValuePropertyDto> Properties);

public sealed record TextContentSliceDto(
	string AssetId,
	string Format,
	int TotalLength,
	int Offset,
	int ReturnedLength,
	bool Truncated,
	string? OutputFilePath,
	string Content);

public sealed record ExtractedFileResultDto(
	string AssetId,
	string Kind,
	string Format,
	string MimeType,
	long ByteLength,
	string OutputFilePath,
	int? Width,
	int? Height);

public sealed record DependencyEntryDto(
	string FieldPath,
	bool IsMissing,
	string? TargetAssetId,
	string? TargetClassName,
	string? TargetName,
	string? TargetCollectionId);

public sealed record ReferencerEntryDto(
	string FieldPath,
	string SourceAssetId,
	string SourceClassName,
	string SourceName,
	string SourceCollectionId);

public sealed record AssemblySummaryItemDto(
	string Name,
	string Version,
	int TypeCount,
	int ModuleCount);

public sealed record AssemblyOverviewDto(
	string ScriptingBackend,
	bool IsSet,
	int TotalAssemblies,
	int Offset,
	int Limit,
	bool HasMore,
	IReadOnlyList<AssemblySummaryItemDto> Assemblies);

public sealed record AssemblyTypeItemDto(
	string AssemblyName,
	string Namespace,
	string Name,
	string FullName,
	string? BaseType,
	bool IsPublic,
	bool IsValueType,
	bool IsEnum,
	bool IsInterface,
	int FieldCount,
	int MethodCount);

public sealed record MonoScriptItemDto(
	string AssetId,
	string Name,
	string AssemblyName,
	string Namespace,
	string ClassName,
	bool IsPresentInAssemblies,
	bool IsValid,
	string CollectionId);

public sealed record MonoBehaviourInstanceDto(
	string AssetId,
	string Name,
	string CollectionId,
	string? GameObjectAssetId,
	string? GameObjectName,
	string? SceneName,
	string? ScriptAssetId,
	string? ScriptAssemblyName,
	string? ScriptNamespace,
	string? ScriptClassName);

public sealed record SettingsSnapshotDto(
	ImportSettingsDto Import,
	ProcessingSettingsDto Processing,
	ExportSettingsDto Export,
	IReadOnlyDictionary<string, IReadOnlyList<string>> EnumOptions,
	string Note);

public sealed record ImportSettingsDto(
	string ScriptContentLevel,
	string StreamingAssetsMode,
	string DefaultVersion,
	string TargetVersion);

public sealed record ProcessingSettingsDto(
	bool EnablePrefabOutlining,
	bool EnableStaticMeshSeparation,
	bool EnableAssetDeduplication,
	bool RemoveNullableAttributes,
	bool PublicizeAssemblies,
	string BundledAssetsExportMode);

public sealed record ExportSettingsDto(
	string AudioExportFormat,
	string ImageExportFormat,
	string LightmapTextureExportFormat,
	string ScriptExportMode,
	string ScriptLanguageVersion,
	bool ScriptTypesFullyQualified,
	string ShaderExportMode,
	string SpriteExportMode,
	string TextExportMode,
	bool ExportUnreadableAssets,
	bool PreferOriginalTextureExtension,
	bool SaveSettingsToDisk,
	string? LanguageCode);

public sealed record SettingsUpdateResultDto(
	bool Success,
	IReadOnlyList<string> UpdatedFields,
	bool SavedToDisk,
	bool ReloadRecommended,
	SettingsSnapshotDto CurrentSettings);

[JsonSourceGenerationOptions(
	PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
	DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	WriteIndented = false)]
[JsonSerializable(typeof(ServerInfoDto))]
[JsonSerializable(typeof(SimpleMessageDto))]
[JsonSerializable(typeof(CancelJobResultDto))]
[JsonSerializable(typeof(LogEntryDto))]
[JsonSerializable(typeof(IReadOnlyList<LogEntryDto>))]
[JsonSerializable(typeof(JobSummaryDto))]
[JsonSerializable(typeof(IReadOnlyList<JobSummaryDto>))]
[JsonSerializable(typeof(JobDetailDto))]
[JsonSerializable(typeof(GameSummaryDto))]
[JsonSerializable(typeof(BundleDetailDto))]
[JsonSerializable(typeof(PagedResultDto<CollectionSummaryDto>))]
[JsonSerializable(typeof(PagedResultDto<SceneSummaryDto>))]
[JsonSerializable(typeof(PagedResultDto<FailedFileSummaryDto>))]
[JsonSerializable(typeof(FailedFileDetailDto))]
[JsonSerializable(typeof(PagedResultDto<ResourceSummaryDto>))]
[JsonSerializable(typeof(PagedResultDto<AssetSummaryDto>))]
[JsonSerializable(typeof(AssetInfoDto))]
[JsonSerializable(typeof(TextContentSliceDto))]
[JsonSerializable(typeof(ExtractedFileResultDto))]
[JsonSerializable(typeof(PagedResultDto<DependencyEntryDto>))]
[JsonSerializable(typeof(PagedResultDto<ReferencerEntryDto>))]
[JsonSerializable(typeof(AssemblyOverviewDto))]
[JsonSerializable(typeof(PagedResultDto<AssemblyTypeItemDto>))]
[JsonSerializable(typeof(PagedResultDto<MonoScriptItemDto>))]
[JsonSerializable(typeof(PagedResultDto<MonoBehaviourInstanceDto>))]
[JsonSerializable(typeof(SettingsSnapshotDto))]
[JsonSerializable(typeof(SettingsUpdateResultDto))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(bool?))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(int?))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(long?))]
public sealed partial class McpJsonContext : JsonSerializerContext
{
}
