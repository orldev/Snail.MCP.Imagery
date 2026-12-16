using Microsoft.ML.Tokenizers;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>Words as SigLIP 2 reads them: the numbers of the pieces they are made of.</summary>
internal static class TextPieces
{
    /// <summary>How many it reads of every text, the one that ends it and the empty ones after it included.</summary>
    public const int Count = 64;

    /// <summary>The one that fills a short text up.</summary>
    private const long Empty = 0;

    /// <summary>The pieces of each of <paramref name="texts"/>, cut or filled up to <see cref="Count"/>.</summary>
    /// <remarks>
    /// In small letters, for so it was taught: the vocabulary has others for capitals, and with those a text lies elsewhere. The marks of
    /// the vocabulary, such as &lt;eos&gt;, are words like any other when they stand in a text.
    /// </remarks>
    public static IReadOnlyList<long[]> Of(string vocabulary, IReadOnlyList<string> texts)
    {
        using FileStream file = File.OpenRead(vocabulary);
        SentencePieceTokenizer tokenizer = SentencePieceTokenizer.Create(file, addBeginningOfSentence: false, addEndOfSentence: false);

        return [.. texts.Select(text => Of(tokenizer, text))];
    }

    private static long[] Of(SentencePieceTokenizer tokenizer, string text)
    {
        int[] read = [.. tokenizer.EncodeToIds(text.ToLowerInvariant()).Take(Count - 1), tokenizer.EndOfSentenceId];

        return [.. read, .. Enumerable.Repeat(Empty, Count - read.Length)];
    }
}
