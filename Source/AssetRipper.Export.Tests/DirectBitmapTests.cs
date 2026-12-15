using AssetRipper.Export.Modules.Textures;
using AssetRipper.TextureDecoder.Rgb.Formats;
using StbImageNext;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AssetRipper.Export.Tests;

public class DirectBitmapTests
{
	[Test]
	public async Task FlipXReversesEveryRowInEveryLayer()
	{
		DirectBitmap<ColorRGBA<byte>, byte> bitmap = new(2, 2, 2, CreatePixelData(0, 1, 2, 3, 4, 5, 6, 7));

		bitmap.FlipX();

		await Assert.That(bitmap.Bits.ToArray().SequenceEqual(CreatePixelData(1, 0, 3, 2, 5, 4, 7, 6))).IsTrue();
	}

	[Test]
	public async Task TransposeSwapsEachOffDiagonalPairOnce()
	{
		DirectBitmap<ColorRGBA<byte>, byte> bitmap = new(2, 2, 1, CreatePixelData(0, 1, 2, 3));

		bitmap.Transpose();

		await Assert.That(bitmap.Bits.ToArray().SequenceEqual(CreatePixelData(0, 2, 1, 3))).IsTrue();
	}

	[Test]
	public async Task TgaPreservesPixelsAndLayers()
	{
		byte[] pixels = [255, 0, 0, 128, 0, 255, 0, 255];
		DirectBitmap<ColorRGBA<byte>, byte> bitmap = new(1, 1, 2, pixels);
		using MemoryStream stream = new();

		bitmap.SaveAsTga(stream);
		stream.Position = 0;
		ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);

		await Assert.That(image.Width).IsEqualTo(1);
		await Assert.That(image.Height).IsEqualTo(2);
		await Assert.That(image.Data.SequenceEqual(pixels)).IsTrue();
		await Assert.That(stream.CanWrite).IsTrue();
	}

	[Test]
	public async Task HdrPreservesNormalizedRgbValues()
	{
		DirectBitmap<ColorRGB<byte>, byte> bitmap = new(1, 1, 1, [255, 128, 64]);
		using MemoryStream stream = new();

		bitmap.SaveAsHdr(stream);
		stream.Position = 0;
		ImageResultFloat image = ImageResultFloat.FromStream(stream, ColorComponents.RedGreenBlue);

		await Assert.That(Math.Abs(image.Data[0] - 1.0f) < 0.01f).IsTrue();
		await Assert.That(Math.Abs(image.Data[1] - 128.0f / 255.0f) < 0.01f).IsTrue();
		await Assert.That(Math.Abs(image.Data[2] - 64.0f / 255.0f) < 0.01f).IsTrue();
		await Assert.That(stream.CanWrite).IsTrue();
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task HdrPreservesFloatingPointValuesAcrossLayers(bool hasAlpha)
	{
		DirectBitmap bitmap = hasAlpha
			? new DirectBitmap<ColorBGRA<float>, float>(8, 1, 2)
			: new DirectBitmap<ColorRGB<float>, float>(8, 1, 2);
		float[] first = hasAlpha ? [1.0f, 2.0f, 4.0f, 0.5f] : [4.0f, 2.0f, 1.0f];
		float[] second = hasAlpha ? [2.5f, 1.5f, 0.5f, 1.0f] : [0.5f, 1.5f, 2.5f];
		Span<float> pixels = MemoryMarshal.Cast<byte, float>(bitmap.Bits);
		for (int i = 0; i < 16; i++)
		{
			(i < 8 ? first : second).AsSpan().CopyTo(pixels[(i * first.Length)..]);
		}
		using MemoryStream stream = new();

		bitmap.SaveAsHdr(stream);
		stream.Position = 0;
		ImageResultFloat image = ImageResultFloat.FromStream(stream, ColorComponents.RedGreenBlue);

		float[] expected = [4.0f, 2.0f, 1.0f, 0.5f, 1.5f, 2.5f];
		await Assert.That(image.Width).IsEqualTo(8);
		await Assert.That(image.Height).IsEqualTo(2);
		await Assert.That(image.Data.Length).IsEqualTo(48);
		await Assert.That(image.Data.Select((value, i) => Math.Abs(value - expected[(i / 24) * 3 + i % 3]) < 0.025f).All(value => value)).IsTrue();
	}

	[Test]
	public async Task JpegPreservesApproximateRgbValues()
	{
		DirectBitmap<ColorRGB<byte>, byte> bitmap = new(1, 1, 1, [200, 100, 50]);
		using MemoryStream stream = new();

		bitmap.SaveAsJpeg(stream);
		stream.Position = 0;
		ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlue);

		await Assert.That(Math.Abs(image.Data[0] - 200) < 10).IsTrue();
		await Assert.That(Math.Abs(image.Data[1] - 100) < 10).IsTrue();
		await Assert.That(Math.Abs(image.Data[2] - 50) < 10).IsTrue();
		await Assert.That(stream.CanWrite).IsTrue();
	}

	[Test]
	[Arguments(65536, 1)]
	[Arguments(1, 65536)]
	public async Task LargePngPreservesDimensionsAndPixels(int width, int height)
	{
		byte[] pixels = new byte[width * height * 3];
		pixels[0] = 123;
		pixels[^1] = 231;
		DirectBitmap<ColorRGB<byte>, byte> bitmap = new(width, height, 1, pixels);
		using MemoryStream stream = new();

		bitmap.SaveAsPng(stream);
		stream.Position = 0;
		ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlue);

		await Assert.That(image.Width).IsEqualTo(width);
		await Assert.That(image.Height).IsEqualTo(height);
		await Assert.That(image.Data.SequenceEqual(pixels)).IsTrue();
		await Assert.That(stream.CanWrite).IsTrue();
	}

	private static byte[] CreatePixelData(params byte[] pixelValues)
	{
		byte[] data = new byte[pixelValues.Length * Unsafe.SizeOf<ColorRGBA<byte>>()];
		for (int i = 0; i < pixelValues.Length; i++)
		{
			data.AsSpan(i * Unsafe.SizeOf<ColorRGBA<byte>>(), Unsafe.SizeOf<ColorRGBA<byte>>()).Fill(pixelValues[i]);
		}
		return data;
	}
}