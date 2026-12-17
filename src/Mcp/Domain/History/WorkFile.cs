using System.Security.Cryptography;

namespace Snail.MCP.Imagery.Domain.History;

/// <summary>A picture of this machine that work began with or ended with.</summary>
/// <param name="Number">Which of the pictures of the work it is, from 1; a mask has the number of the thing it is of.</param>
/// <param name="Path">Where it lay when the work was done.</param>
/// <param name="Hash">The SHA-256 of its bytes, by which it is known again after it was moved or renamed.</param>
public sealed record WorkFile(int Number, string Path, string Hash)
{
    /// <summary>The file at <paramref name="path"/> with these bytes.</summary>
    public static WorkFile Of(int number, string path, ReadOnlySpan<byte> bytes) => new(number, path, HashOf(bytes));

    /// <summary>The hash of a file with these bytes.</summary>
    public static string HashOf(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
