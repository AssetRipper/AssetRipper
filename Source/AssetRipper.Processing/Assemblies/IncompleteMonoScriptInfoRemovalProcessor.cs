using AsmResolver.DotNet;
using AssetRipper.Import.Logging;
using AssetRipper.Import.Structure.Assembly.Managers;

namespace AssetRipper.Processing.Assemblies;

/// <summary>
/// Removes incomplete <c>UnitySourceGeneratedAssemblyMonoScriptTypes_v1</c> types.
/// </summary>
/// <remarks>
/// Unity invokes <c>MonoScriptData Get()</c> on this generated type while scanning assemblies
/// during project import. The method is editor-only, so IL2CPP strips it from player builds.
/// Assemblies reconstructed from IL2CPP metadata can therefore contain the type without the
/// method; Unity then invokes a null method pointer and crashes the editor.
/// </remarks>
public sealed class IncompleteMonoScriptInfoRemovalProcessor : IAssetProcessor
{
	private const string GeneratedTypeName = "UnitySourceGeneratedAssemblyMonoScriptTypes_v1";
	private const string GeneratedDataName = "MonoScriptData";

	public void Process(GameData gameData) => Process(gameData.AssemblyManager);

	internal static void Process(IAssemblyManager manager)
	{
		bool streamCacheCleared = false;
		foreach (AssemblyDefinition assembly in manager.GetAssemblies())
		{
			if (TryRemoveIncompleteGeneratedTypes(assembly))
			{
				if (!streamCacheCleared)
				{
					// Saved bytes come from the original stream until it is rebuilt from the module.
					manager.ClearStreamCache();
					streamCacheCleared = true;
				}
				Logger.Info(LogCategory.Processing, $"Removed incomplete {GeneratedTypeName} from {assembly.Name}");
			}
		}
	}

	internal static bool TryRemoveIncompleteGeneratedTypes(AssemblyDefinition assembly)
	{
		ModuleDefinition? module = assembly.ManifestModule;
		if (module is null)
		{
			return false;
		}

		bool removed = false;
		for (int i = module.TopLevelTypes.Count - 1; i >= 0; i--)
		{
			TypeDefinition type = module.TopLevelTypes[i];
			if (type.Name == GeneratedTypeName && !HasScriptDataMethod(type))
			{
				module.TopLevelTypes.RemoveAt(i);
				removed = true;
			}
		}
		return removed;
	}

	private static bool HasScriptDataMethod(TypeDefinition type)
	{
		foreach (MethodDefinition method in type.Methods)
		{
			if (method.IsStatic
				&& method.Parameters.Count == 0
				&& method.Name == "Get"
				&& method.Signature?.ReturnType is { } returnType
				&& returnType.Name == GeneratedDataName)
			{
				return true;
			}
		}
		return false;
	}
}
