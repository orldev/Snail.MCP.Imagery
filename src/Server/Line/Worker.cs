using System.Diagnostics;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Cutouts;
using Snail.Imagery.Server.Drawings;
using Snail.Imagery.Server.Enlargements;
using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Line;

/// <summary>Does the work of the line one piece at a time: two models at once would share the memory of one Mac.</summary>
internal sealed partial class Worker(
    LineDesk desk,
    Changes changes,
    Painter painter,
    Cutter cutter,
    Enlarger enlarger,
    ModelShelf shelf,
    IOptions<ServerSettings> settings,
    ILogger<Worker> logger) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        desk.Recover();

        while (!stoppingToken.IsCancellationRequested)
        {
            Task changed = changes.Next;
            using RunningWork? running = desk.TakeNext();

            if (running is null)
                await changed.WaitAsync(stoppingToken);
            else
                await DoAsync(running, stoppingToken);
        }
    }

    private async Task DoAsync(RunningWork running, CancellationToken stoppingToken)
    {
        Work work = running.Work;
        long since = Stopwatch.GetTimestamp();
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, running.Removed);

        limit.CancelAfter(LimitOf(work));
        WorkOutcome? outcome = await OutcomeAsync(work, limit.Token, stoppingToken);

        if (outcome is null)
        {
            desk.PutBack(running);

            return;
        }

        desk.Finish(running, outcome);
        string end = running.IsRemoved ? "removed" : outcome.Failure?.Type ?? "done";
        Ended(logger, work.Task.GetType().Name, work.Id, work.Client, work.Model, end, Stopwatch.GetElapsedTime(since).TotalSeconds);
    }

    /// <remarks>Null means the server is stopping. A failure nobody foresaw ends this work and not the worker: the line goes on.</remarks>
    private async Task<WorkOutcome?> OutcomeAsync(Work work, CancellationToken limit, CancellationToken stoppingToken)
    {
        try
        {
            return ModelCatalog.Find(work.Model) is { } model && shelf.IsInstalled(model)
                ? await OutcomeAsync(work, model, limit)
                : WorkOutcome.Failed(new ImageryRefusal($"The model '{work.Model}' is no longer on the server.", "Ask again with another model.", RefusalTypes.NotInstalled));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            return WorkOutcome.Failed(new ImageryRefusal($"The work took longer than {LimitOf(work)}.", "Ask for less: a smaller picture or scale, fewer seeds, steps or boxes.", RefusalTypes.Timeout));
        }
        catch (Exception failure)
        {
            Broke(logger, failure, work.Id);

            return WorkOutcome.Failed(Refusals.Unforeseen.Reason);
        }
    }

    private TimeSpan LimitOf(Work work) =>
        work.Task is DrawingTask { Photos.Count: > 0 } drawing ? settings.Value.EditingTimeout * drawing.Seeds.Count : settings.Value.WorkTimeout;

    private Task<WorkOutcome> OutcomeAsync(Work work, KnownModel model, CancellationToken cancellationToken) => work.Task switch
    {
        DrawingTask drawing => painter.DrawAsync(work.Id, drawing, model, cancellationToken),
        CutoutTask cutout => cutter.CutAsync(work.Id, cutout, model, cancellationToken),
        EnlargementTask enlargement => enlarger.EnlargeAsync(work.Id, enlargement, model, cancellationToken),
        _ => throw new InvalidOperationException($"Nothing here does {work.Task.GetType().Name}.")
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "{Task} {Id} of {Client} with {Model} ended as {Outcome} in {Seconds:F1} s")]
    private static partial void Ended(ILogger logger, string task, Guid id, string client, string model, string outcome, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "The work {Id} broke off")]
    private static partial void Broke(ILogger logger, Exception failure, Guid id);
}
