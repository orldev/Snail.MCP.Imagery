using System.Diagnostics;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>Downloads the models somebody asked for, one at a time.</summary>
/// <remarks>A server stopped in the middle leaves the model asked for, and the next start goes on with the files it lacks.</remarks>
internal sealed partial class Installer(ModelDesk desk, IModelShelf shelf, IWeightSource weights, Changes changes, ILogger<Installer> logger) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            Task changed = changes.Next;
            using RunningInstallation? running = desk.TakeNext();

            if (running is null)
                await changed.WaitAsync(stoppingToken);
            else
                await InstallAsync(running, stoppingToken);
        }
    }

    private async Task InstallAsync(RunningInstallation running, CancellationToken stoppingToken)
    {
        long since = Stopwatch.GetTimestamp();
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, running.Removed);
        ImageryRefusal? failure = await FailureAsync(running.Model, limit.Token);

        if (stoppingToken.IsCancellationRequested)
            return;

        desk.Finish(running, failure);
        string end = running.IsRemoved ? "removed" : failure?.Type ?? "installed";
        Ended(logger, running.Model.Name, running.Client, end, Stopwatch.GetElapsedTime(since).TotalSeconds);
    }

    /// <remarks>A failure nobody foresaw ends this installation and not the installer. A cancelled one has no reason to tell: its model is removed, or the server stops.</remarks>
    private async Task<ImageryRefusal?> FailureAsync(KnownModel model, CancellationToken cancellationToken)
    {
        try
        {
            shelf.DeleteIncomplete(model);
            ImageryRefusal? failure = await weights.DownloadAsync(model, cancellationToken);

            return failure is null && !shelf.IsInstalled(model)
                ? new ImageryRefusal($"The download of '{model.Name}' ended, and {model.Bytes - shelf.BytesOf(model)} bytes are missing.", "Ask for it again: what is there already is not downloaded twice.", RefusalTypes.Engine)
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Installation of {Model} for {Client} ended as {Outcome} in {Seconds:F1} s")]
    private static partial void Ended(ILogger logger, string model, string client, string outcome, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Installation of {Model} broke off")]
    private static partial void Broke(ILogger logger, Exception failure, string model);
}
