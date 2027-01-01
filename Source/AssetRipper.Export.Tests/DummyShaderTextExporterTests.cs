using AssetRipper.Assets.Collections;
using AssetRipper.Export.UnityProjects.Shaders;
using AssetRipper.Primitives;
using AssetRipper.SourceGenerated.Classes.ClassID_48;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.SourceGenerated.Extensions.Enums.Shader.SerializedShader;
using AssetRipper.SourceGenerated.Subclasses.SerializedPass;
using AssetRipper.SourceGenerated.Subclasses.SerializedProperty;
using AssetRipper.SourceGenerated.Subclasses.SerializedShader;
using AssetRipper.SourceGenerated.Subclasses.SerializedShaderState;
using AssetRipper.SourceGenerated.Subclasses.SerializedSubShader;
using System.Text.RegularExpressions;

namespace AssetRipper.Export.Tests;

internal class DummyShaderTextExporterTests
{
	[Test]
	public async Task DummyShaderKeepsRenderQueue()
	{
		string text = await Export(CreateShader());

		await Assert.That(text).Contains("\"Queue\"=\"3100\"");
	}

	[Test]
	public async Task DummyShaderKeepsBlendState()
	{
		string text = await Export(CreateShader());

		await Assert.That(text).Contains("Blend SrcAlpha OneMinusSrcAlpha");
	}

	[Test]
	public async Task DummyShaderKeepsZWriteZTestCull()
	{
		string text = await Export(CreateShader());

		await Assert.That(text).Contains("ZWrite On");
		await Assert.That(text).Contains("ZTest LEqual");
		await Assert.That(text).Contains("Cull Back");
	}

	[Test]
	public async Task DummyShaderUsesNamedStateProperties()
	{
		IShader shader = CreateShader();
		ISerializedShaderState state = shader.ParsedForm!.SubShaders[0].Passes[0].State;
		state.RtBlend0.SourceBlend.Name = "_SrcBlend";
		state.RtBlend0.DestinationBlend.Name = "_DstBlend";
		state.ZWrite.Name = "_ZWrite";
		state.Culling.Name = "_Cull";

		string text = await Export(shader);

		await Assert.That(text).Contains("Blend [_SrcBlend] [_DstBlend]");
		await Assert.That(text).Contains("ZWrite [_ZWrite]");
		await Assert.That(text).Contains("Cull [_Cull]");
		await Assert.That(text).Contains("_SrcBlend (\"\", Float)");
		await Assert.That(text).Contains("_ZWrite (\"\", Float)");
		await Assert.That(text).Contains("_Cull (\"\", Float)");
	}

	[Test]
	public async Task DummyShaderOmitsDefaultStencilState()
	{
		string text = await Export(CreateShader());

		await Assert.That(text).DoesNotContain("Stencil");
	}

	[Test]
	public async Task DummyShaderKeepsStencilState()
	{
		IShader shader = CreateShader();
		ISerializedShaderState state = shader.ParsedForm!.SubShaders[0].Passes[0].State;
		state.StencilRef.Value = 3;
		state.StencilOp.Comp.Value = 3;

		string text = await Export(shader);

		await Assert.That(text).Contains("Stencil {");
		await Assert.That(text).Contains("Ref 3");
		await Assert.That(text).Contains("Comp Equal");
	}

	[Test]
	public async Task DummyShaderKeepsPassCountAndPassNames()
	{
		IShader shader = CreateShader();
		ISerializedPass secondPass = shader.ParsedForm!.SubShaders[0].Passes.AddNew();
		secondPass.Name_R = "SECOND";

		string text = await Export(shader);

		await Assert.That(Regex.Matches(text, @"Pass\s*\{").Count).IsEqualTo(2);
		await Assert.That(text).Contains("Name \"SECOND\"");
	}

	[Test]
	public async Task UiShaderUsesUiTemplate()
	{
		IShader shader = CreateShader();
		AddProperty(shader, "_MainTex", SerializedPropertyType.Texture);
		AddProperty(shader, "_Color", SerializedPropertyType.Color);
		AddProperty(shader, "_Stencil", SerializedPropertyType.Float);
		AddProperty(shader, "_StencilComp", SerializedPropertyType.Float);
		AddProperty(shader, "_StencilOp", SerializedPropertyType.Float);
		AddProperty(shader, "_StencilReadMask", SerializedPropertyType.Float);
		AddProperty(shader, "_StencilWriteMask", SerializedPropertyType.Float);
		AddProperty(shader, "_ColorMask", SerializedPropertyType.Float);
		AddProperty(shader, "_ClipRect", SerializedPropertyType.Vector);
		AddProperty(shader, "_TextureSampleAdd", SerializedPropertyType.Vector);
		shader.ParsedForm!.SubShaders[0].Passes[0].State.StencilRef.Value = 3;

		string text = await Export(shader);

		await Assert.That(text).Contains("UNITY_UI_CLIP_RECT");
		await Assert.That(text).Contains("v.color * _Color");
		await Assert.That(text).Contains("ColorMask [_ColorMask]");
		await Assert.That(text).Contains("Ref [_Stencil]");
		await Assert.That(text).DoesNotContain("Ref 3");
	}

	private static void AddProperty(IShader shader, string name, SerializedPropertyType type)
	{
		ISerializedProperty property = shader.ParsedForm!.PropInfo.Props.AddNew();
		property.Name = name;
		property.Type = (int)type;
		if (type == SerializedPropertyType.Texture)
		{
			property.DefTexture.TexDim = 2;
		}
	}

	private static IShader CreateShader()
	{
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		IShader shader = collection.CreateShader();
		ISerializedShader parsedForm = shader.ParsedForm!;
		parsedForm.Name = "Test/Dummy";

		ISerializedSubShader subShader = parsedForm.SubShaders.AddNew();
		subShader.LOD = 200;
		subShader.Tags.Tags.Add("Queue", "3100");
		subShader.Tags.Tags.Add("RenderType", "Transparent");

		ISerializedPass pass = subShader.Passes.AddNew();
		pass.State.ZWrite.Value = 1;
		pass.State.ZTest.Value = 4;
		pass.State.Culling.Value = 2;
		pass.State.RtBlend0.SourceBlend.Value = 5;
		pass.State.RtBlend0.DestinationBlend.Value = 10;
		pass.State.RtBlend0.SourceBlendAlpha.Value = 5;
		pass.State.RtBlend0.DestinationBlendAlpha.Value = 10;
		return shader;
	}

	private static async Task<string> Export(IShader shader)
	{
		using StringWriter writer = new();
		await Assert.That(DummyShaderTextExporter.ExportShader(shader, writer)).IsTrue();
		return writer.ToString();
	}
}
