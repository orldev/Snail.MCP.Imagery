using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The weights on this Mac.</summary>
internal interface IModelStorage
{
    /// <summary>Free space on the disk of the weights.</summary>
    long FreeBytes { get; }

    /// <summary>Whether all the weights of <paramref name="model"/> are there to run it.</summary>
    bool IsInstalled(KnownModel model);

    /// <summary>Whether <paramref name="model"/> is being removed at this moment.</summary>
    bool IsWithdrawn(KnownModel model);

    /// <summary>Whether the cache holds anything of <paramref name="model"/>, whole or not.</summary>
    bool HasFilesOf(KnownModel model);

    /// <summary>When the weights of <paramref name="model"/> came to this Mac; null when they are not there.</summary>
    DateTimeOffset? ArrivedAt(KnownModel model);

    /// <summary>The weights in the cache that are of none of <paramref name="models"/>, the largest first.</summary>
    IReadOnlyList<UnlistedModel> Unlisted(IReadOnlyList<KnownModel> models);

    /// <summary>How much of <paramref name="model"/> is there in whole files.</summary>
    long BytesOf(KnownModel model);

    /// <summary>How much of <paramref name="model"/> is there in files whose download goes on.</summary>
    long IncompleteBytesOf(KnownModel model);

    /// <summary>The paths of <see cref="KnownModel.Files"/>, for a model that names files alone.</summary>
    IReadOnlyList<string> FilesOf(KnownModel model);

    /// <summary>Deletes what a stopped download of <paramref name="model"/> left unfinished.</summary>
    /// <remarks>The next download gives its files new names and never goes on with these.</remarks>
    void DeleteIncomplete(KnownModel model);

    /// <summary>Withdraws a model while its files are deleted: nothing begins to work with it.</summary>
    void Withdraw(KnownModel model);

    /// <summary>Puts it back, with the files it has by now.</summary>
    void Return(KnownModel model);
}
