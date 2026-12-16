using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Embeddings;
using Snail.MCP.Imagery.Pictures;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Comparing pictures of this machine with each other and with words, by the vectors the Imagery server makes of them.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
/// <param name="vectors">The vectors of pictures; null when there is no server to make them.</param>
[McpServerToolType]
public sealed class EmbeddingTools(Jobs jobs, IImageryClient? imagery = null, PictureVectors? vectors = null)
{
    /// <summary>The kind of job a search is, in its resource job://imagery/search/&lt;id&gt;.</summary>
    public const string SearchKind = "search";

    /// <summary>The kind of job making vectors is, in its resource job://imagery/embed/&lt;id&gt;.</summary>
    public const string EmbedKind = "embed";

    /// <summary>The most pictures a search answers with.</summary>
    internal const int MostFound = 100;

    /// <summary>The most unread pictures an answer names: a folder of broken files must not fill it.</summary>
    internal const int MostUnread = 20;

    /// <summary>Finds the pictures words describe, or those like another picture, as a job.</summary>
    [McpServerTool(Name = "imagery_search", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Search)]
    public async Task<CallToolResult> SearchAsync(
        [Description(ToolDescriptions.SearchedPictures)] IReadOnlyList<string> pictures,
        [Description(ToolDescriptions.Words)] string? words = null,
        [Description(ToolDescriptions.Like)] string? like = null,
        [Description(ToolDescriptions.MostFound)] int most = 10,
        [Description(ToolDescriptions.EmbeddingModel)] string? model = null,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null || vectors is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<FoundPictures>());

        if ((ProblemOf(words, like, most) ?? ToolArguments.ProblemOfWait(wait)) is { } problem)
            return ToolAnswer.Failed(problem.As<FoundPictures>());

        string? pattern = string.IsNullOrWhiteSpace(like) ? null : Path.GetFullPath(like);
        Search search = new(pictures, words, pattern, most, string.IsNullOrWhiteSpace(model) ? null : model);
        Job job = jobs.Start(SearchKind, (progress, token) => FindAsync(imagery, vectors, search, progress, token), ImageryToolJson.Default.FoundPictures);

        return JobAnswer.Envelope(await job.ForAsync(TimeSpan.FromSeconds(wait), cancellationToken));
    }

    /// <summary>Turns pictures and texts into vectors and saves them in one file, as a job.</summary>
    [McpServerTool(Name = "imagery_embed", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Embed)]
    public async Task<CallToolResult> EmbedAsync(
        [Description(ToolDescriptions.VectorFile)] string file,
        [Description(ToolDescriptions.EmbeddedPictures)] IReadOnlyList<string>? pictures = null,
        [Description(ToolDescriptions.Texts)] IReadOnlyList<string>? texts = null,
        [Description(ToolDescriptions.EmbeddingModel)] string? model = null,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null || vectors is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<SavedVectors>());

        if ((ProblemOf(file, pictures, texts) ?? ToolArguments.ProblemOfWait(wait) ?? ToolArguments.ProblemOfFolder(file)) is { } problem)
            return ToolAnswer.Failed(problem.As<SavedVectors>());

        Batch batch = new(pictures ?? [], texts ?? [], file, string.IsNullOrWhiteSpace(model) ? null : model);
        Job job = jobs.Start(EmbedKind, (progress, token) => SaveAsync(imagery, vectors, batch, progress, token), ImageryToolJson.Default.SavedVectors);

        return JobAnswer.Envelope(await job.ForAsync(TimeSpan.FromSeconds(wait), cancellationToken));
    }

    private static async Task<Answer<FoundPictures>> FindAsync(IImageryClient imagery, PictureVectors vectors, Search search, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        try
        {
            Answer<IReadOnlyList<string>> named = PictureSet.Of(search.Pictures, search.Like, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<string>? files))
                return named.As<FoundPictures>();

            Answer<VectorMaker> known = await MakerAsync(imagery, search.Model, cancellationToken);

            if (!known.TryGet(out VectorMaker? maker))
                return known.As<FoundPictures>();

            Answer<ReadOnlyMemory<float>> looked = await LookedForAsync(imagery.Embeddings, vectors, search, maker, progress, cancellationToken);

            if (!looked.TryGet(out ReadOnlyMemory<float> wanted))
                return looked.As<FoundPictures>();

            EmbeddedPictures embedded = await vectors.OfAsync(imagery.Embeddings, files, maker, progress, cancellationToken);

            if (embedded.Vectors.Count == 0)
                return NothingRead(embedded.Unread);

            IReadOnlyList<FoundPicture> found =
            [
                .. embedded.Vectors
                    .Select(picture => new FoundPicture(picture.File, LikenessOf(picture.Vector.Span, wanted.Span)))
                    .OrderByDescending(picture => picture.Likeness)
                    .Take(search.Most)
            ];

            return Answer.Ok(new FoundPictures(found, embedded.Vectors.Count, embedded.Sent, embedded.Unread.Count, FirstOf(embedded.Unread), maker.Model));
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ImageryFailures.Of(failure);
        }
    }

    /// <summary>What makes the vectors of this call: the model it names, or the server's usual one.</summary>
    /// <remarks>Asked before anything is sent: the revision says which remembered vectors still hold.</remarks>
    private static async Task<Answer<VectorMaker>> MakerAsync(IImageryClient imagery, string? name, CancellationToken cancellationToken)
    {
        IReadOnlyList<ImageryModel> models = await imagery.Models.GetAllAsync(cancellationToken);
        ImageryModel? model = models
            .Where(known => known.Purpose == ModelPurpose.Embedding)
            .FirstOrDefault(known => name is null ? known.IsDefault : known.Name == name);

        return model is null
            ? ToolArguments.Failed($"The server has no model '{name}' that makes vectors.", "Leave model out, or name one imagery_models lists with the purpose embedding.")
            : Answer.Ok(new VectorMaker(model.Name, model.Revision));
    }

    /// <summary>The vector of the words or of the picture a search goes by.</summary>
    private static async Task<Answer<ReadOnlyMemory<float>>> LookedForAsync(
        IEmbeddings embeddings,
        PictureVectors vectors,
        Search search,
        VectorMaker maker,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        if (search.Like is { } like)
        {
            EmbeddedPictures pattern = await vectors.OfAsync(embeddings, [like], maker, progress, cancellationToken);

            return pattern.Vectors is [var picture]
                ? Answer.Ok(picture.Vector)
                : ToolArguments.Failed($"The picture of like cannot be read: {pattern.Unread[0].Reason}", "Name another picture in like.");
        }

        IReadOnlyList<KeptText> words = await TextsAsync(embeddings, [search.Words!], maker, cancellationToken);

        return Answer.Ok(words[0].Vector);
    }

    private static async Task<IReadOnlyList<KeptText>> TextsAsync(IEmbeddings embeddings, IReadOnlyList<string> texts, VectorMaker maker, CancellationToken cancellationToken)
    {
        if (texts.Count == 0)
            return [];

        TextEmbeddingRequest request = new() { Texts = texts, Model = maker.Model };
        EmbeddingReport report = await embeddings.EmbedTextAsync(request, cancellationToken);

        return [.. report.Embeddings.Select(embedding => new KeptText(texts[embedding.Number - 1], embedding.Vector))];
    }

    private static async Task<Answer<SavedVectors>> SaveAsync(IImageryClient imagery, PictureVectors vectors, Batch batch, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        try
        {
            Answer<IReadOnlyList<string>> named = batch.Pictures.Count == 0
                ? Answer.Ok<IReadOnlyList<string>>([])
                : PictureSet.Of(batch.Pictures, excluded: null, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<string>? files))
                return named.As<SavedVectors>();

            Answer<VectorMaker> known = await MakerAsync(imagery, batch.Model, cancellationToken);

            if (!known.TryGet(out VectorMaker? maker))
                return known.As<SavedVectors>();

            IReadOnlyList<KeptText> texts = await TextsAsync(imagery.Embeddings, batch.Texts, maker, cancellationToken);
            EmbeddedPictures embedded = await vectors.OfAsync(imagery.Embeddings, files, maker, progress, cancellationToken);

            if (texts.Count == 0 && embedded.Vectors.Count == 0)
                return NothingRead(embedded.Unread);

            int dimensions = texts.Count > 0 ? texts[0].Vector.Length : embedded.Vectors[0].Vector.Length;
            VectorFile kept = new(maker.Model, maker.Revision, dimensions, embedded.Vectors, texts);
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(kept, ImageryToolJson.Default.VectorFile);
            string written = await NewFile.WriteAsync(batch.File, bytes, cancellationToken);

            SavedVectors saved = new(
                written,
                embedded.Vectors.Count,
                texts.Count,
                dimensions,
                maker.Model,
                maker.Revision,
                embedded.Sent,
                embedded.Unread.Count,
                FirstOf(embedded.Unread));

            return Answer.Ok(saved);
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ImageryFailures.Of(failure);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Answer.Failed($"The vectors are made and cannot be saved: {failure.Message}", "Name a file in a folder this machine can write to.", "notSaved");
        }
    }

    private static IReadOnlyList<UnreadPicture> FirstOf(IReadOnlyList<UnreadPicture> unread) => [.. unread.Take(MostUnread)];

    private static AnswerFailure NothingRead(IReadOnlyList<UnreadPicture> unread) =>
        ToolArguments.Failed($"None of the {unread.Count} pictures can be read; {unread[0].File}: {unread[0].Reason}", "Name PNG, JPEG or WebP pictures that open.");

    /// <remarks>Both are of length 1, so the product is the cosine.</remarks>
    private static double LikenessOf(ReadOnlySpan<float> one, ReadOnlySpan<float> other)
    {
        double sum = 0;

        for (int at = 0; at < one.Length; at++)
            sum += one[at] * other[at];

        return Math.Round(sum, 4);
    }

    private static AnswerFailure? ProblemOf(string? words, string? like, int most)
    {
        if (string.IsNullOrWhiteSpace(words) == string.IsNullOrWhiteSpace(like))
            return ToolArguments.Failed("A search goes by words or by like, one of the two.", "Say in words what the pictures show, or name in like a picture they are alike to.");

        if (most is < 1 or > MostFound)
            return ToolArguments.Failed($"most is {most}; it is from 1 to {MostFound}.", "Send how many of the nearest pictures to answer with.");

        return string.IsNullOrWhiteSpace(like) ? null : ToolArguments.ProblemOfPicture("like", like);
    }

    private static AnswerFailure? ProblemOf(string file, IReadOnlyList<string>? pictures, IReadOnlyList<string>? texts) =>
        pictures is { Count: > 0 } || texts is { Count: > 0 }
            ? ToolArguments.ProblemOfFile(file, VectorFile.Extension)
            : ToolArguments.Failed("There is nothing to turn into vectors.", "Name pictures, texts or both.");

    /// <summary>What one search is asked for.</summary>
    /// <param name="Pictures">The files and folders it goes through.</param>
    /// <param name="Words">What they show; null when it goes by a picture.</param>
    /// <param name="Like">The picture they are alike to; null when it goes by words.</param>
    /// <param name="Most">How many to answer with.</param>
    /// <param name="Model">The model; the server's usual one when null.</param>
    private sealed record Search(IReadOnlyList<string> Pictures, string? Words, string? Like, int Most, string? Model);

    /// <summary>What one file of vectors is made of.</summary>
    /// <param name="Pictures">The files and folders of the pictures.</param>
    /// <param name="Texts">The texts.</param>
    /// <param name="File">Where the vectors go.</param>
    /// <param name="Model">The model; the server's usual one when null.</param>
    private sealed record Batch(IReadOnlyList<string> Pictures, IReadOnlyList<string> Texts, string File, string? Model);
}
