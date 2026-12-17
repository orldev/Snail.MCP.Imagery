using System.Diagnostics;
using Snail.Imagery.Server.Application.Models;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>Does the work of the queue one piece at a time: two models at once would share the memory of one Mac.</summary>
internal sealed partial class Worker(
    WorkQueue queue,
    ChangeSignal changes,
    IEnumerable<IWorkHandler> handlers,
    ModelCatalog catalog,
    IModelStorage storage,
    TimeProvider time,
    ILogger<Worker> logger) : BackgroundService
{
    /// <summary>How long the worker stands back after a failure of the queue itself: a full disk fills the log otherwise.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    private readonly IReadOnlyList<IWorkHandler> _handlers = [.. handlers];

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
                queue.Recover();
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
            using RunningWork? running = queue.TakeNext();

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
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, running.Stopped);

        limit.CancelAfter(KindOf(work).LimitOf(work.Task));
        WorkResult? result = await OutcomeAsync(running, limit.Token, stoppingToken);

        if (result is null)
        {
            queue.PutBack(running);
            WentBack(logger, work.Task.GetType().Name, work.Id, work.Client);

            return;
        }

        queue.Finish(running, result);
        string end = running.IsRemoved ? "removed" : result.Failure?.Type ?? "done";
        Ended(logger, work.Task.GetType().Name, work.Id, work.Client, work.Model, end, Stopwatch.GetElapsedTime(since).TotalSeconds);
    }

    /// <remarks>Null means the work goes back into the queue: the server is stopping, or urgent work came. A failure nobody foresaw ends this work and not the worker: the queue goes on.</remarks>
    private async Task<WorkResult?> OutcomeAsync(RunningWork running, CancellationToken limit, CancellationToken stoppingToken)
    {
        Work work = running.Work;

        try
        {
            return catalog.Find(work.Model) is { } model && storage.IsInstalled(model)
                ? await KindOf(work).DoAsync(work.Id, work.Task, model, limit)
                : WorkResult.Failed(new ImageryRefusal($"The model '{work.Model}' is no longer on the server.", "Ask again with another model.", RefusalTypes.NotInstalled));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested || running.IsGivingWay)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            return WorkResult.Failed(new ImageryRefusal($"The work took longer than {KindOf(work).LimitOf(work.Task)}.", "Ask for less: a smaller picture or scale, fewer seeds, steps or boxes.", RefusalTypes.Timeout));
        }
        catch (Exception failure)
        {
            Broke(logger, failure, work.Id);

            return WorkResult.Failed(Refusals.Unforeseen);
        }
    }

    private IWorkHandler KindOf(Work work) =>
        _handlers.FirstOrDefault(handler => handler.CanDo(work.Task)) ?? throw new InvalidOperationException($"Nothing here does {work.Task.GetType().Name}.");

    [LoggerMessage(Level = LogLevel.Information, Message = "{Task} {Id} of {Client} with {Model} ended as {Outcome} in {Seconds:F1} s")]
    private static partial void Ended(ILogger logger, string task, Guid id, string client, string model, string outcome, double seconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Task} {Id} of {Client} goes back into the queue")]
    private static partial void WentBack(ILogger logger, string task, Guid id, string client);

    [LoggerMessage(Level = LogLevel.Error, Message = "The queue broke off and goes on")]
    private static partial void Stumbled(ILogger logger, Exception failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "The work {Id} broke off")]
    private static partial void Broke(ILogger logger, Exception failure, Guid id);
}
