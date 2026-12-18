using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The pictures on the disk: what came of each piece of work, and the pictures a piece of work begins with.</summary>
internal interface IPictureFolders
{
    /// <summary>Free space on the disk of the pictures.</summary>
    long FreeBytes { get; }

    /// <summary>An empty folder for a piece of work, whatever an earlier attempt left in it.</summary>
    string Fresh(Guid id);

    /// <summary>Writes what a client sends to a file of its own, whose path is the answer.</summary>
    /// <remarks>It is nobody's until <see cref="KeepSources"/>: the caller deletes it when nothing comes of it.</remarks>
    Task<string> TakeInAsync(Stream sent, CancellationToken cancellationToken);

    /// <summary>Takes arrived files in as the pictures a piece of work begins with, in their order.</summary>
    void KeepSources(Guid id, IReadOnlyList<string> arrived);

    /// <summary>The pictures a piece of work begins with, in their order; empty when the first is not there.</summary>
    IReadOnlyList<string> FindSources(Guid id);

    /// <summary>Deletes the pictures a piece of work began with, when there are any.</summary>
    void RemoveSources(Guid id);

    /// <summary>Writes the picture at <paramref name="source"/> to <paramref name="file"/> as a PNG of <paramref name="size"/>, whole, upright and on white; false when it cannot be read to its end.</summary>
    bool TryFit(string source, PictureSize size, string file);

    /// <summary>Deletes a file nobody needs any more, when it is there.</summary>
    void Discard(string file);

    /// <summary>The file of that number and kind; null when it is not there.</summary>
    string? Find(Guid id, int number, PictureKind kind);

    /// <summary>Takes a file an engine wrote in as a picture of the work, with its preview; null when it is not a picture.</summary>
    /// <param name="id">The work whose folder the picture goes into.</param>
    /// <param name="number">The picture's number in it.</param>
    /// <param name="seed">The seed it was made from.</param>
    /// <param name="drawn">The PNG file the engine wrote, which is moved, not copied.</param>
    /// <param name="mark">What the picture is to say of itself; nothing when null.</param>
    DrawnPicture? Keep(Guid id, int number, int seed, string drawn, PictureMark? mark = null);

    /// <summary>Deletes what came of a piece of work, when there is any.</summary>
    void Remove(Guid id);

    /// <summary>Deletes the files whose work <paramref name="isKnown"/> does not know, and what is left of pictures that never arrived whole.</summary>
    void RemoveStrays(Func<Guid, bool> isKnown);
}
