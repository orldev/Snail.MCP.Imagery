using BenchmarkDotNet.Attributes;
using Snail.Imagery.Server.Adapters.Onnx;
using SkiaSharp;

namespace Snail.MCP.Imagery.Benchmarks;

/// <summary>What the server does to a picture's pixels by itself, before and after a network looks at it.</summary>
[MemoryDiagnoser]
public class PictureBenchmarks
{
    private const int Width = 1536;

    private const int Height = 1024;

    private const int NetworkSide = 224;

    private SKBitmap _picture = null!;

    private SKBitmap _mask = null!;

    /// <summary>A photo-sized picture of soft colours, and a mask of a round thing in the middle of it with a soft edge.</summary>
    [GlobalSetup]
    public void Paint()
    {
        _picture = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        _mask = new SKBitmap(Width, Height, SKColorType.Gray8, SKAlphaType.Opaque);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                double fromMiddle = Math.Sqrt(Math.Pow(x - (Width / 2), 2) + Math.Pow(y - (Height / 2), 2));
                byte inside = (byte)Math.Clamp((400 - fromMiddle) * 8, 0, 255);
                _picture.SetPixel(x, y, new SKColor((byte)(x % 256), (byte)(y % 256), (byte)((x + y) % 256)));
                _mask.SetPixel(x, y, new SKColor(inside, inside, inside));
            }
        }
    }

    [GlobalCleanup]
    public void Forget()
    {
        _picture.Dispose();
        _mask.Dispose();
    }

    /// <summary>The picture squeezed to the side a network that looks at pictures takes.</summary>
    [Benchmark]
    public float[] Squeeze() => TriangleFilter.Resized(_picture, NetworkSide, NetworkSide);

    /// <summary>The round thing cut out on transparency, its edge cleaned of the background's colour.</summary>
    [Benchmark]
    public void CutOut()
    {
        using SKBitmap cutout = CleanCutout.Of(_picture, _mask);
    }
}
