using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Models;

/// <summary>A model somebody asked for.</summary>
/// <param name="Model">The model.</param>
/// <param name="Client">Who asked.</param>
/// <param name="AskedAt">When.</param>
/// <param name="Failure">Why it ended without the weights; null while it waits or goes on.</param>
internal sealed record Installation(string Model, string Client, DateTimeOffset AskedAt, ImageryRefusal? Failure = null);

/// <summary>The download that goes on now.</summary>
internal sealed class RunningInstallation(KnownModel model, string client) : IDisposable
{
    private readonly CancellationTokenSource _removal = new();

    private readonly TaskCompletionSource _end = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The model.</summary>
    public KnownModel Model { get; } = model;

    /// <summary>Who asked for it.</summary>
    public string Client { get; } = client;

    /// <summary>Cancelled when the model is removed meanwhile.</summary>
    public CancellationToken Removed => _removal.Token;

    /// <summary>Whether the model was removed meanwhile.</summary>
    public bool IsRemoved => _removal.IsCancellationRequested;

    /// <summary>Ends once the download lets go of the files.</summary>
    public Task Ended => _end.Task;

    /// <summary>Tells the download nobody wants it any more.</summary>
    public void Remove() => _removal.Cancel();

    /// <inheritdoc/>
    public void Dispose()
    {
        _end.TrySetResult();
        _removal.Dispose();
    }
}
