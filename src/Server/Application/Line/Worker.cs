using System.Diagnostics;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Line;

/// <summary>Does the work of the line one piece at a time: two models at once would share the memory of one Mac.</summary>
internal sealed partial class Worker(LineDesk desk, Changes changes, IEnumerable<IKindOfWork> kinds, IModelShelf shelf, TimeProvider time, ILogger<Worker> logger) : BackgroundService
{
    /// <summary>How long the worker stands back after a failure of the line itself: a full disk fills the log otherwise.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    private readonly IReadOnlyList<IKindOfWork> _kinds = [.. kinds];

    /// <inheritdoc/>
    /// <remarks>
    /// An exception that leaves this method stops the whole server. A work nobody can read did: launchd brought the server
    /// back every 30 seconds, and it fell three times before it gave that work up.
    /// </remarks>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                desk.Recover();
                await WorkAsync(stoppingToken);
            }
            catch (Exception failure) when (!stoppingToken.IsCancellationRequested)
            {
                Stumbled(logger, failure);
                await Task.Delay(Pause, time, stoppingToken);
            }
        }
    }

    private async Task WorkAsync(CancellationToken stoppingToken)
    {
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

        limit.CancelAfter(KindOf(work).LimitOf(work.Task));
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
                ? await KindOf(work).DoAsync(work.Id, work.Task, model, limit)
                : WorkOutcome.Failed(new ImageryRefusal($"The model '{work.Model}' is no longer on the server.", "Ask again with another model.", RefusalTypes.NotInstalled));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            return WorkOutcome.Failed(new ImageryRefusal($"The work took longer than {KindOf(work).LimitOf(work.Task)}.", "Ask for less: a smaller picture or scale, fewer seeds, steps or boxes.", RefusalTypes.Timeout));
        }
        catch (Exception failure)
        {
            Broke(logger, failure, work.Id);

            return WorkOutcome.Failed(Refusals.Unforeseen);
        }
    }

    private IKindOfWork KindOf(Work work) =>
        _kinds.FirstOrDefault(kind => kind.CanDo(work.Task)) ?? throw new InvalidOperationException($"Nothing here does {work.Task.GetType().Name}.");

    [LoggerMessage(Level = LogLevel.Information, Message = "{Task} {Id} of {Client} with {Model} ended as {Outcome} in {Seconds:F1} s")]
    private static partial void Ended(ILogger logger, string task, Guid id, string client, string model, string outcome, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "The line broke off and goes on")]
    private static partial void Stumbled(ILogger logger, Exception failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "The work {Id} broke off")]
    private static partial void Broke(ILogger logger, Exception failure, Guid id);
}
