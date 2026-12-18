using System.Numerics.Tensors;
using SkiaSharp;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Tests.Embeddings;

/// <summary>The embedding itself: the program in a process of its own, ONNX Runtime and networks that tell colours and words apart.</summary>
public sealed class EmbeddingTests : IDisposable
{
    private readonly ServerFolder _folder = new(hasModel: false);

    public EmbeddingTests() => _folder.InstallNetworks(ServerFolder.SigLip);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Embed_PicturesOfTwoColours_PutsTheAlikeCloseInTheirOrder()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ReadOnlyMemory<byte>[] pictures = [.. Enumerable.Range(0, 10).Select(number => Picture(number % 2 == 0 ? SKColors.Red : SKColors.Blue, 300 + number, 200))];

        EmbeddingReport report = await server.Client().Embeddings.EmbedAsync(pictures);

        Assert.Equal(("siglip2-base-224", ServerFolder.SigLip.Revision, 768), (report.Model, report.Revision, report.Dimensions));
        Assert.StartsWith("ONNX Runtime 1.", report.Engine, StringComparison.Ordinal);
        Assert.Equal(Enumerable.Range(1, 10), report.Embeddings.Select(embedding => embedding.Number));
        Assert.All(report.Embeddings, embedding => Assert.Equal((768, null), (embedding.Vector.Length, embedding.Failure)));
        Assert.All(report.Embeddings, embedding => Assert.Equal(1, TensorPrimitives.Norm(embedding.Vector.Span), 0.0001));
        Assert.Equal(1, Closeness(report, 1, 9), 0.0001);
        Assert.InRange(Closeness(report, 1, 2), -1, 0);
    }

    /// <summary>One bad picture of a batch costs its own vector and nobody else's.</summary>
    [Fact]
    public async Task Embed_WithBadPicturesAmongGood_RefusesThemAlone()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        byte[] whole = Picture(SKColors.Red, 300, 200);
        byte[] photo = File.ReadAllBytes(_folder.WriteScene("scene.png", 1000, 500, new SKRectI(100, 100, 300, 300)));

        EmbeddingReport report = await server.Client().Embeddings.EmbedAsync([whole, "<html>"u8.ToArray(), photo.AsMemory(0, photo.Length / 2), Picture(SKColors.Red, 8, 8), whole]);

        Assert.Equal([1, 2, 3, 4, 5], report.Embeddings.Select(embedding => embedding.Number));
        Assert.Equal([768, 0, 0, 0, 768], report.Embeddings.Select(embedding => embedding.Vector.Length));
        Assert.All(report.Embeddings.Skip(1).Take(3), embedding => Assert.Equal(ErrorTypes.Arguments, embedding.Failure!.Type));
        Assert.Contains("damaged", report.Embeddings[2].Failure!.Message, StringComparison.Ordinal);
    }

    /// <summary>What is transparent has a colour nobody sees, and it must not reach the vector.</summary>
    [Fact]
    public async Task Embed_ATransparentPicture_SeesItOnWhite()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        EmbeddingReport report = await server.Client().Embeddings.EmbedAsync([Picture(SKColors.Red.WithAlpha(0), 64, 64), Picture(SKColors.White, 64, 64)]);

        Assert.Equal(1, Closeness(report, 1, 2), 0.0001);
    }

    [Fact]
    public async Task Embed_WhenItEnds_LeavesNoFileOnTheServer()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        await server.Client().Embeddings.EmbedAsync([Picture(SKColors.Red, 64, 64)]);

        Assert.All(Directory.GetFiles(_folder.Data, "*", SearchOption.AllDirectories), file => Assert.StartsWith("drawings.db", Path.GetFileName(file), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Embed_WhenItEnds_CountsTheUseOfTheModel()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();

        await client.Embeddings.EmbedAsync([Picture(SKColors.Red, 64, 64)]);

        Assert.Equal(["folio"], (await client.Models.FindAsync("siglip2-base-224"))!.UsedBy);
    }

    [Fact]
    public async Task EmbedText_AlikeAndOtherWords_PutsTheAlikeClose()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        EmbeddingReport report = await server.Client().Embeddings.EmbedTextAsync(new TextEmbeddingRequest { Texts = ["a red dress", "a blue car", "A Red Dress"] });

        Assert.Equal(1, Closeness(report, 1, 3), 0.0001);
        Assert.InRange(Closeness(report, 1, 2), 0, 0.9);
    }

    [Fact]
    public async Task EmbedText_OfSeveralTexts_AnswersAUnitVectorOfTheModelForEachInTheirOrder()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        EmbeddingReport report = await server.Client().Embeddings.EmbedTextAsync(new TextEmbeddingRequest { Texts = ["a red dress", "a blue car", "красное платье"] });

        Assert.Equal(("siglip2-base-224", ServerFolder.SigLip.Revision, 768), (report.Model, report.Revision, report.Dimensions));
        Assert.Equal([1, 2, 3], report.Embeddings.Select(embedding => embedding.Number));
        Assert.All(report.Embeddings, embedding => Assert.Equal((768, null), (embedding.Vector.Length, embedding.Failure)));
        Assert.All(report.Embeddings, embedding => Assert.Equal(1, TensorPrimitives.Norm(embedding.Vector.Span), 0.0001));
    }

    [Fact]
    public async Task EmbedText_WhenItEnds_CountsTheUseOfTheModel()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();

        await client.Embeddings.EmbedTextAsync(new TextEmbeddingRequest { Texts = ["a red dress"] });

        Assert.Equal(["folio"], (await client.Models.FindAsync("siglip2-base-224"))!.UsedBy);
    }

    private static float Closeness(EmbeddingReport report, int first, int second) =>
        TensorPrimitives.Dot(report.Embeddings[first - 1].Vector.Span, report.Embeddings[second - 1].Vector.Span);

    private static byte[] Picture(SKColor colour, int width, int height)
    {
        using SKBitmap bitmap = new(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        bitmap.Erase(colour);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);

        return data.ToArray();
    }
}
