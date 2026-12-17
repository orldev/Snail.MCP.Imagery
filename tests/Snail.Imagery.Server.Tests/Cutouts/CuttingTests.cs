using SkiaSharp;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Tests.Cutouts;

/// <summary>The cutting itself: the program in a process of its own, ONNX Runtime and networks that find what is dark.</summary>
public sealed class CuttingTests : IDisposable
{
    private static readonly SKRectI Left = new(100, 100, 300, 300);

    private static readonly SKRectI Right = new(600, 200, 900, 400);

    private readonly ServerFolder _folder = new(hasModel: false);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task CutOut_TheSubject_LeavesItOnTransparency()
    {
        _folder.InstallNetworks(ServerFolder.BiRefNet);
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();

        CutoutReport report = await client.Cutouts.CutOutAsync(Scene(Left), new CutoutRequest { Model = ServerFolder.BiRefNet.Name });
        using SKBitmap cutout = SKBitmap.Decode(await client.Cutouts.ReadSilhouetteAsync(report.Id, 1));
        using SKBitmap mask = SKBitmap.Decode(await client.Cutouts.ReadSilhouetteAsync(report.Id, 1, SilhouetteVariant.Mask));
        using SKBitmap preview = SKBitmap.Decode(await client.Cutouts.ReadSilhouetteAsync(report.Id, 1, SilhouetteVariant.Preview));

        Assert.Null(report.Failure);
        Assert.StartsWith("ONNX Runtime 1.", report.Engine, StringComparison.Ordinal);
        Assert.Equal(0.08, Assert.Single(report.Silhouettes).Coverage, 0.01);
        Assert.Equal((1000, 500), (cutout.Width, cutout.Height));
        Assert.Equal(new SKColor(20, 10, 0), cutout.GetPixel(200, 200));
        Assert.Equal(0, cutout.GetPixel(700, 300).Alpha);
        Assert.Equal((255, 0), (mask.GetPixel(200, 200).Red, mask.GetPixel(700, 300).Red));
        Assert.Equal((512, 256), (preview.Width, preview.Height));
    }

    [Fact]
    public async Task CutOut_ByBoxes_FindsTheThingInEach()
    {
        _folder.InstallNetworks(ServerFolder.Sam);
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();
        CutoutRequest request = new() { Boxes = [new(0.58, 0.36, 0.92, 0.84), new(0.4, 0.8, 0.5, 0.95), new(0.09, 0.18, 0.31, 0.62)] };

        CutoutReport report = await client.Cutouts.CutOutAsync(Scene(Left, Right), request);
        using SKBitmap right = SKBitmap.Decode(await client.Cutouts.ReadSilhouetteAsync(report.Id, 1, SilhouetteVariant.Mask));
        using SKBitmap left = SKBitmap.Decode(await client.Cutouts.ReadSilhouetteAsync(report.Id, 3, SilhouetteVariant.Mask));

        Assert.Null(report.Failure);
        Assert.Equal([1, 3], report.Silhouettes.Select(silhouette => silhouette.Number));
        Assert.All(report.Silhouettes, silhouette => Assert.Equal(0.9, silhouette.Confidence!.Value, 0.001));
        Assert.Equal((255, 0), (right.GetPixel(750, 300).Red, right.GetPixel(200, 200).Red));
        Assert.Equal((255, 0), (left.GetPixel(200, 200).Red, left.GetPixel(750, 300).Red));
    }

    [Fact]
    public async Task CutOut_WithNothingInThePicture_FindsNothing()
    {
        _folder.InstallNetworks(ServerFolder.BiRefNet);
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        CutoutReport report = await server.Client().Cutouts.CutOutAsync(Scene(), new CutoutRequest { Model = ServerFolder.BiRefNet.Name });

        Assert.Equal((CutoutState.Cut, 0), (report.State, report.Silhouettes.Count));
    }

    /// <summary>A file cut off in the middle has a size and no end: the server takes it, and the cutting says what is wrong.</summary>
    [Fact]
    public async Task CutOut_OfADamagedPicture_Fails()
    {
        _folder.InstallNetworks(ServerFolder.BiRefNet);
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        byte[] whole = Scene(Left);

        CutoutReport report = await server.Client().Cutouts.CutOutAsync(whole.AsMemory(0, whole.Length / 2), new CutoutRequest { Model = ServerFolder.BiRefNet.Name });

        Assert.Equal(CutoutState.Failed, report.State);
        Assert.Contains("damaged", report.Failure!.Message, StringComparison.Ordinal);
    }

    private byte[] Scene(params SKRectI[] things) => File.ReadAllBytes(_folder.WriteScene("scene.png", 1000, 500, things));
}
