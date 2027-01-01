using AssetRipper.Assets;
using AssetRipper.Assets.Collections;
using AssetRipper.Assets.Generics;
using AssetRipper.Checksum;
using AssetRipper.Import.Logging;
using AssetRipper.SourceGenerated.Classes.ClassID_240;
using AssetRipper.SourceGenerated.Classes.ClassID_241;
using AssetRipper.SourceGenerated.Classes.ClassID_243;
using AssetRipper.SourceGenerated.Classes.ClassID_244;
using AssetRipper.SourceGenerated.Classes.ClassID_245;
using AssetRipper.SourceGenerated.Classes.ClassID_272;
using AssetRipper.SourceGenerated.Classes.ClassID_273;
using AssetRipper.SourceGenerated.Enums;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.SourceGenerated.Subclasses.AudioMixerConstant;
using AssetRipper.SourceGenerated.Subclasses.AudioMixerGroupView;
using AssetRipper.SourceGenerated.Subclasses.EffectConstant;
using AssetRipper.SourceGenerated.Subclasses.ExposedAudioParameter;
using AssetRipper.SourceGenerated.Subclasses.GroupConstant;
using AssetRipper.SourceGenerated.Subclasses.GUID;
using AssetRipper.SourceGenerated.Subclasses.Parameter;
using AssetRipper.SourceGenerated.Subclasses.PPtr_AudioMixerSnapshot;
using AssetRipper.SourceGenerated.Subclasses.SnapshotConstant;

namespace AssetRipper.Processing.AudioMixers;

public sealed class AudioMixerProcessor : IAssetProcessor
{
	private static Utf8String ViewName { get; } = new("View");

	//Many uses of IAudioMixerGroupController should be IAudioMixerGroup.

	public void Process(GameData gameData)
	{
		Logger.Info(LogCategory.Processing, "Reconstruct AudioMixer Assets");

		ProcessedAssetCollection processedCollection = gameData.AddNewProcessedCollection("Generated Audio Mixer Effects");

		Dictionary<IAudioMixer, Dictionary<UnityGuid, IAudioMixerGroup>> groupGuidMixerMap = new();
		foreach (IAudioMixerGroup group in gameData.GameBundle.FetchAssets().OfType<IAudioMixerGroup>())
		{
			IAudioMixer? mixer = group.AudioMixer_C273P;
			if (mixer is not null)
			{
				group.MainAsset = mixer;
				groupGuidMixerMap.GetOrAdd(mixer).Add(group.GroupID_C273, group);
			}
		}

		foreach (IAudioMixer mixer in gameData.GameBundle.FetchAssets().OfType<IAudioMixer>())
		{
			mixer.MainAsset = mixer;
			ProcessAssets(mixer, processedCollection, groupGuidMixerMap.GetOrAdd(mixer));
		}
	}

	private static void ProcessAssets(
		IAudioMixer mixer,
		ProcessedAssetCollection virtualFile,
		IReadOnlyDictionary<UnityGuid, IAudioMixerGroup> groupGuidMap)
	{
		GuidIndexTable indexToGuid = new();
		List<IAudioMixerGroupController> groups = new();

		ProcessAudioMixerGroups(mixer, indexToGuid, groups, groupGuidMap);
		ProcessAudioMixerEffects(mixer, indexToGuid, groups, virtualFile);
		ProcessAudioMixerSnapshots(mixer, indexToGuid);
		if (mixer is IAudioMixerController mixerController)
		{
			ProcessAudioMixer(mixerController, indexToGuid, groups);
		}
	}

	private static void ProcessAudioMixerGroups(
		IAudioMixer mixer,
		GuidIndexTable indexToGuid,
		List<IAudioMixerGroupController> groups,
		IReadOnlyDictionary<UnityGuid, IAudioMixerGroup> groupGuidMap)
	{
		IAudioMixerConstant constants = mixer.MixerConstant_C240;

		groups.AddRange(mixer.MixerConstant_C240.GroupGUIDs.Select(guid => (IAudioMixerGroupController)groupGuidMap[guid]));
		for (int i = 0; i < groups.Count; i++)
		{
			IAudioMixerGroupController group = groups[i];
			IGroupConstant groupConstant = constants.Groups[i];

			group.Volume.CopyValues(indexToGuid.IndexNewGuid(groupConstant.VolumeIndex));
			group.Pitch.CopyValues(indexToGuid.IndexNewGuid(groupConstant.PitchIndex));

			// Different Unity versions vary in whether a "send" field is used in groups as well as in snapshots.
			// GroupConstant.Has_SendIndex() can be used to determine its existence.
			// If "send" does not exist in GroupConstant, it may still exist in AudioMixerGroupController, but is just ignored.
			if (groupConstant.Has_SendIndex() && group.Has_Send())
			{
				group.Send.CopyValues(indexToGuid.IndexNewGuid(groupConstant.SendIndex));
			}
			group.Mute = groupConstant.Mute;
			group.Solo = groupConstant.Solo;
			group.BypassEffects = groupConstant.BypassEffects;
		}
	}

	private static void ProcessAudioMixerEffects(
		IAudioMixer mixer,
		GuidIndexTable indexToGuid,
		IReadOnlyList<IAudioMixerGroupController> groups,
		ProcessedAssetCollection virtualFile)
	{
		IAudioMixerConstant constants = mixer.MixerConstant_C240;

		IAudioMixerEffectController[] effects = new IAudioMixerEffectController[constants.Effects.Count];

		HashSet<IAudioMixerGroupController> groupsWithAttenuation = new();

		for (int i = 0; i < effects.Length; i++)
		{
			IAudioMixerEffectController effect = virtualFile.CreateAudioMixerEffectController();
			effect.HideFlagsE = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
			effects[i] = effect;
			effect.MainAsset = mixer;
		}

		IReadOnlyList<Utf8String> pluginEffectNames = ParseNameBuffer(constants.PluginEffectNameBuffer);
		int pluginEffectIndex = 0;
		for (int i = 0; i < constants.Effects.Count; i++)
		{
			EffectConstant effectConstant = constants.Effects[i];
			IAudioMixerEffectController effect = effects[i];

			IAudioMixerGroupController group = groups[(int)effectConstant.GroupConstantIndex];
			group.EffectsP.Add(effect);

			effect.EffectID.CopyValues(constants.EffectGUIDs[i]);

			if (effectConstant.Type is 1000)
			{
				if (pluginEffectIndex >= pluginEffectNames.Count)
				{
					int pluginEffectCount = constants.Effects.Select(e => e.Type).Count(AudioEffectDefinitions.IsPluginEffect);
					effect.EffectName = "Unknown";
					Logger.Warning(LogCategory.Processing, $"Effect #{i} is a plugin effect, but the plugin effect name buffer does not contain enough names. Expected at least {pluginEffectCount} names, but only found {pluginEffectNames.Count}. The effect name will be set to \"Unknown\".");
				}
				else
				{
					effect.EffectName = pluginEffectNames[pluginEffectIndex];
				}
				pluginEffectIndex++;
			}
			else if (AudioEffectDefinitions.IsPluginEffect(effectConstant.Type))
			{
				// The only one I've seen (other than 1000) is 1002.
				// This type might be represented by AssetRipper.SourceGenerated.NativeEnums.Fmod.FmodPlugintype
				// Output = 1000
				// Codec = 1001
				// DSP = 1002
				// But that's just a guess. FmodPlugintype starts at 0 and I added 1000.
				effect.EffectName = "Unknown";
				Logger.Warning(LogCategory.Processing, $"Effect #{i} has an unknown plugin effect type {effectConstant.Type}. The effect name will be set to \"Unknown\".");
			}
			else
			{
				string? name = AudioEffectDefinitions.EffectTypeToName(effectConstant.Type);
				if (name is null)
				{
					effect.EffectName = "Unknown";
					Logger.Warning(LogCategory.Processing, $"Effect #{i} has an unknown effect type {effectConstant.Type}. The effect name will be set to \"Unknown\".");
				}
				else
				{
					effect.EffectName = name;
				}
				if (name == "Attenuation")
				{
					groupsWithAttenuation.Add(group);
				}
			}

			bool enableWetMix = effectConstant.WetMixLevelIndex != uint.MaxValue;
			if (enableWetMix || effect.EffectName == "Send")
			{
				effect.MixLevel.CopyValues(indexToGuid.IndexNewGuid(effectConstant.WetMixLevelIndex));
			}

			for (int j = 0; j < effectConstant.ParameterIndices.Count; j++)
			{
				Parameter param = effect.Parameters.AddNew();
				// Use a dummy name here. The actual name will be recovered by AssetRipperAudioMixerPostprocessor.
				param.ParameterName = $"Param_{j}";
				param.GUID.CopyValues(indexToGuid.IndexNewGuid(effectConstant.ParameterIndices[j]));
			}

			if (effectConstant.SendTargetEffectIndex != uint.MaxValue)
			{
				effect.SendTargetP = effects[effectConstant.SendTargetEffectIndex];
			}
			effect.EnableWetMix = enableWetMix;
			effect.Bypass = effectConstant.Bypass;
		}

		if (pluginEffectIndex < pluginEffectNames.Count)
		{
			Logger.Warning(LogCategory.Processing, $"The plugin effect name buffer contains {pluginEffectNames.Count} names, but only {pluginEffectIndex} were used. The remaining names will be ignored.");
		}

		// Append an Attenuation effect to a group if it has not yet got one,
		// as Unity doesn't store Attenuation effect if it is the last.
		foreach (IAudioMixerGroupController group in groups)
		{
			if (!groupsWithAttenuation.Contains(group))
			{
				IAudioMixerEffectController effect = virtualFile.CreateAudioMixerEffectController();
				effect.HideFlagsE = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
				effect.EffectID.CopyValues(new UnityGuid(RandomGuid.Next()));
				effect.EffectName = "Attenuation";
				effect.MainAsset = mixer;

				group.EffectsP.Add(effect);
			}
		}
	}

	private static void ProcessAudioMixerSnapshots(
		IAudioMixer mixer,
		GuidIndexTable indexToGuid)
	{
		IAudioMixerConstant constants = mixer.MixerConstant_C240;
		PPtrAccessList<PPtr_AudioMixerSnapshot, IAudioMixerSnapshot> snapshots = mixer.Snapshots_C240P;
		for (int i = 0; i < snapshots.Count; i++)
		{
			IAudioMixerSnapshot? snapshot = snapshots[i];
			if (snapshot is null)
			{
				continue;
			}

			snapshot.MainAsset = mixer;

			if (snapshot is IAudioMixerSnapshotController snapshotController)
			{
				SnapshotConstant snapshotConstant = constants.Snapshots[i];
				for (int j = 0; j < snapshotConstant.Values.Count; j++)
				{
					if (indexToGuid.TryGetValue((uint)j, out UnityGuid valueGuid))
					{
						SetValue(snapshotController.FloatValues, (GUID)valueGuid, snapshotConstant.Values[j]);
					}
					else
					{
						Logger.Warning(LogCategory.Processing, $"Snapshot({snapshotController.Name_C130}) value #{j} has no binding parameter");
					}
				}

				for (int j = 0; j < snapshotConstant.TransitionIndices.Count; j++)
				{
					uint paramIndex = snapshotConstant.TransitionIndices[j];
					int transitionType = (int)snapshotConstant.TransitionTypes[j];
					if (indexToGuid.TryGetValue(paramIndex, out UnityGuid paramGuid))
					{
						SetValue(snapshotController.TransitionOverrides, (GUID)paramGuid, transitionType);
					}
					else
					{
						Logger.Warning(LogCategory.Processing, $"Snapshot({snapshotController.Name_C130}) transition #{paramIndex} has no binding parameter");
					}
				}
			}
		}
	}

	private static void ProcessAudioMixer(
		IAudioMixerController mixer,
		GuidIndexTable indexToGuid,
		IReadOnlyList<IAudioMixerGroupController> groups)
	{
		IAudioMixerConstant constants = mixer.MixerConstant_C240;
		// generate exposed parameters
		mixer.ExposedParameters.Clear();
		for (int i = 0; i < constants.ExposedParameterIndices.Count; i++)
		{
			uint paramIndex = constants.ExposedParameterIndices[i];
			uint paramNameCrc = constants.ExposedParameterNames[i];
			if (indexToGuid.TryGetValue(paramIndex, out UnityGuid paramGuid))
			{
				ExposedAudioParameter exposedParam = mixer.ExposedParameters.AddNew();
				exposedParam.Guid.CopyValues(paramGuid);
				exposedParam.Name = Crc32Algorithm.Reverse(paramNameCrc);
			}
			else
			{
				Logger.Warning(LogCategory.Processing, $"Exposed parameter #{paramIndex} has no binding parameter");
			}
		}

		// complete mixer controller
		mixer.AudioMixerGroupViews.Clear();
		IAudioMixerGroupView groupView = mixer.AudioMixerGroupViews.AddNew();
		groupView.Name = ViewName;
		foreach (IAudioMixerGroupController group in groups)
		{
			groupView.Guids.AddNew().CopyValues(group.GroupID);
		}
		mixer.CurrentViewIndex = 0;
		mixer.TargetSnapshotP = mixer.StartSnapshotP;
	}

	private static IReadOnlyList<Utf8String> ParseNameBuffer(ReadOnlySpan<byte> buffer)
	{
		// Format:
		// 1. Null-terminated UTF-8 strings, concatenated together.
		// 2. There is an additional null terminator at the end of the buffer.
		if (buffer.IsEmpty)
		{
			return [];
		}
		if (buffer[^1] != 0)
		{
			throw new InvalidOperationException("Name buffer is not null-terminated.");
		}
		buffer = buffer[..^1]; // Remove the buffer null terminator
		if (buffer.IsEmpty)
		{
			return [];
		}
		if (buffer[^1] != 0)
		{
			throw new InvalidOperationException("Final string is not null-terminated.");
		}
		buffer = buffer[..^1]; // Remove the final string null terminator
		List<Utf8String> names = [];
		foreach (Range split in buffer.Split((byte)0))
		{
			names.Add(new Utf8String(buffer[split]));
		}
		return names.AsReadOnly();
	}

	private static void SetValue<T>(AssetDictionary<GUID, T> dictionary, GUID key, T value) where T : struct
	{
		if (!dictionary.TryGetSinglePairForKey(key, out AccessPairBase<GUID, T>? pair))
		{
			pair = dictionary.AddNew();
			pair.Key.CopyValues(key);
		}
		pair.Value = value;
	}
}
