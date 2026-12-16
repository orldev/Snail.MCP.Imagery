using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Pictures;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>The files of one request while it is decided what becomes of them: those the queue did not take are deleted at its end.</summary>
internal sealed class UploadedFiles(IPictureFolders pictures) : IDisposable
{
    private readonly List<string> _paths = [];

    /// <summary>Where they were written to, in the order they came.</summary>
    public IReadOnlyList<string> Paths => _paths;

    /// <summary>Takes a file in; what picture it is, or null when it is none.</summary>
    public async Task<SourcePicture?> TakeInAsync(IFormFile sent, CancellationToken cancellationToken)
    {
        await using Stream arriving = sent.OpenReadStream();
        string path = await pictures.TakeInAsync(arriving, cancellationToken);
        _paths.Add(path);

        return SourceFile.Read(path);
    }

    /// <inheritdoc/>
    public void Dispose() => _paths.ForEach(pictures.Discard);
}
