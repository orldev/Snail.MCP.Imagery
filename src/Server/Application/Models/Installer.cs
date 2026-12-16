using System.Diagnostics;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>Downloads the models somebody asked for, one at a time.</summary>
/// <remarks>A server stopped in the middle leaves the model asked for, and the next start goes on with the files it lacks.</remarks>
internal sealed partial class Installer(
    ModelRegistry registry,
    IModelStorage storage,
    IModelSource weights,
    ChangeSignal changes,
    TimeProvider time,
    IOptions<ServerSettings> settings,
    ILogger<Installer> logger) : BackgroundService
{
    /// <summary>How long the installer stands back after a failure of the list of models itself.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    /// <summary>How often a download is looked at for new bytes.</summary>
    private static readonly TimeSpan Look = TimeSpan.FromSeconds(10);

    /// <inheritdoc/>
    /// <remarks>An exception that leaves this method stops the whole server, the queue of drawings with it.</remarks>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await InstallAllAsync(stoppingToken);
            }
            catch (Exception failure) when (!stoppingToken.IsCancellationRequested)
            {
                Stumbled(logger, failure);
                await Task.Delay(Pause, time, stoppingToken);
            }
        }
    }

    private async Task InstallAllAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            Task changed = changes.Next;
            using RunningInstallation? running = registry.TakeNext();

            if (running is null)
            {
                await changed.WaitAsync(stoppingToken);

                continue;
            }

            try
            {
                await InstallAsync(running, stoppingToken);
            }
            finally
            {
                registry.Release(running);
            }
        }
    }

    private async Task InstallAsync(RunningInstallation running, CancellationToken stoppingToken)
    {
        long since = Stopwatch.GetTimestamp();
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, running.Removed);
        ImageryRefusal? failure = await FailureAsync(running.Model, limit.Token);

        if (stoppingToken.IsCancellationRequested)
            return;

        registry.Finish(running, failure);
        string end = running.IsRemoved ? "removed" : failure?.Type ?? "installed";
        Ended(logger, running.Model.Name, running.Client, end, Stopwatch.GetElapsedTime(since).TotalSeconds);
    }

    /// <remarks>A failure nobody foresaw ends this installation and not the installer. A cancelled one has no reason to tell: its model is removed, or the server stops.</remarks>
    private async Task<ImageryRefusal?> FailureAsync(KnownModel model, CancellationToken cancellationToken)
    {
        try
        {
            storage.DeleteIncomplete(model);
            ImageryRefusal? failure = await DownloadAsync(model, cancellationToken);

            return failure is null && !storage.IsInstalled(model)
                ? new ImageryRefusal($"The download of '{model.Name}' ended, and {model.Bytes - storage.BytesOf(model)} bytes are missing.", "Ask for it again: what is there already is not downloaded twice.", RefusalTypes.Engine)
                : failure;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception failure)
        {
            Broke(logger, failure, model.Name);

            return Refusals.Unforeseen;
        }
    }

    /// <summary>Downloads a model, and stops when no new byte came for as long as the settings allow.</summary>
    /// <remarks>The whole download has no limit: 59 GB over a slow line take a day. A silent one would hold back every model after it.</remarks>
    private async Task<ImageryRefusal?> DownloadAsync(KnownModel model, CancellationToken cancellationToken)
    {
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<ImageryRefusal?> download = weights.DownloadAsync(model, stop.Token);
        Task stall = StallAsync(model, stop.Token);
        bool isStalled = await Task.WhenAny(download, stall) == stall && !cancellationToken.IsCancellationRequested;

        await stop.CancelAsync();

        try
        {
            return await download;
        }
        catch (OperationCanceledException) when (isStalled)
        {
            return new ImageryRefusal($"The download of '{model.Name}' stood still for {settings.Value.StallTimeout}.", "Check that the server reaches huggingface.co, then ask for it again: what is there already is not downloaded twice.", RefusalTypes.Timeout);
        }
    }

    /// <summary>Ends once nothing of <paramref name="model"/> has arrived for as long as the settings allow.</summary>
    private async Task StallAsync(KnownModel model, CancellationToken cancellationToken)
    {
        long arrived = -1;
        TimeSpan still = TimeSpan.Zero;

        while (still < settings.Value.StallTimeout)
        {
            long now = ArrivedOf(model);
            still = now == arrived ? still + Look : TimeSpan.Zero;
            arrived = now;
            await Task.Delay(Look, time, cancellationToken);
        }
    }

    /// <remarks>A file that hf renames between the listing and the measuring is nothing to stop a download for.</remarks>
    private long ArrivedOf(KnownModel model)
    {
        try
        {
            return storage.BytesOf(model) + storage.IncompleteBytesOf(model);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return -1;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Installation of {Model} for {Client} ended as {Outcome} in {Seconds:F1} s")]
    private static partial void Ended(ILogger logger, string model, string client, string outcome, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "The installations broke off and go on")]
    private static partial void Stumbled(ILogger logger, Exception failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "Installation of {Model} broke off")]
    private static partial void Broke(ILogger logger, Exception failure, string model);
}
