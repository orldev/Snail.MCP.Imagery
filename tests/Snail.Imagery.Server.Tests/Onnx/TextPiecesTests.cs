using Snail.Imagery.Server.Adapters.Onnx;

namespace Snail.Imagery.Server.Tests.Onnx;

/// <summary>Words reach the network as the pieces it was taught on; the numbers expected here are SentencePiece's own, printed by make.py.</summary>
public sealed class TextPiecesTests
{
    private static readonly string Vocabulary = Path.Combine(AppContext.BaseDirectory, "Networks", "pieces.model");

    [Theory]
    [InlineData("a red dress", new long[] { 330, 304, 309, 1 })]
    [InlineData("красное  платье", new long[] { 313, 329, 314, 1 })]
    [InlineData("a lemon 🍋", new long[] { 330, 329, 335, 331, 113, 260, 329, 244, 163, 145, 143, 1 })]
    public void Of_AText_AreThoseOfSentencePieceAndEmptyOnes(string text, long[] expected)
    {
        long[] pieces = TextPieces.Of(Vocabulary, [text])[0];

        Assert.Equal(TextPieces.Count, pieces.Length);
        Assert.Equal(expected, pieces[..expected.Length]);
        Assert.All(pieces[expected.Length..], piece => Assert.Equal(0, piece));
    }

    [Fact]
    public void Of_CapitalLetters_AreThoseOfSmallOnes() =>
        Assert.Equal(TextPieces.Of(Vocabulary, ["a red dress", "красное платье"]), TextPieces.Of(Vocabulary, ["A Red DRESS", "Красное Платье"]));

    [Fact]
    public void Of_ALongText_EndsAsAShortOneDoes()
    {
        long[] pieces = TextPieces.Of(Vocabulary, [string.Concat(Enumerable.Repeat("a red dress ", 80))])[0];

        Assert.Equal(TextPieces.Count, pieces.Length);
        Assert.Equal(1, pieces[^1]);
        Assert.DoesNotContain(0, pieces);
    }

    /// <summary>Whoever searches types what they like, and no mark of theirs may end the text early.</summary>
    [Fact]
    public void Of_AMarkOfTheVocabulary_ReadsItAsWords()
    {
        long[] pieces = TextPieces.Of(Vocabulary, ["<eos> a red dress"])[0];

        Assert.Equal(1, pieces.Count(piece => piece == 1));
        Assert.Equal([304, 309, 1], pieces.Where(piece => piece != 0).TakeLast(3));
    }
}
