using System.Text.Json.Nodes;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>One batch on its way: a few items at a time, and one that fails does not stop the others.</summary>
/// <typeparam name="TItem">What one call is made for: a picture or a drawing.</typeparam>
/// <typeparam name="TDone">What an answer says of one that is done.</typeparam>
/// <param name="step">What is done with each.</param>
/// <param name="items">Everything the call asks for, done a few at a time.</param>
/// <param name="progress">Told after each item.</param>
internal sealed class BatchRun<TItem, TDone>(BatchStep<TItem, TDone> step, IReadOnlyList<TItem> items, IProgress<JobProgress> progress)
    where TDone : class
{
    /// <summary>How many items are under way together.</summary>
    /// <remarks>The server does one thing at a time: one is worked on, one waits ready, one travels. All at once would fill what one client may have unfinished.</remarks>
    private const int Together = 3;

    private readonly Lock _gate = new();

    private readonly SortedDictionary<int, TDone> _done = [];

    private readonly SortedDictionary<int, FailedItem> _failed = [];

    private readonly SortedDictionary<int, IReadOnlyList<ShownPicture>> _shown = [];

    private int _skipped;

    private AnswerFailure? _stop;

    private IReadOnlyList<string> _savedByStop = [];

    /// <summary>The small copies of the first results, in the order the answer names them.</summary>
    public IEnumerable<ReadOnlyMemory<byte>> Previews => _shown.Values.SelectMany(pictures => pictures).Select(picture => picture.Preview);

    /// <summary>Does the whole batch; a failure every next item would meet as well ends it at once.</summary>
    /// <param name="folder">Where the results go.</param>
    /// <param name="cancellationToken">Stops the batch.</param>
    public async Task<Answer<BatchResult<TDone>>> RunAsync(string folder, CancellationToken cancellationToken)
    {
        using CancellationTokenSource stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ParallelOptions few = new() { MaxDegreeOfParallelism = Together, CancellationToken = stopping.Token };

        progress.Report(Stage());

        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, items.Count), few, async (index, token) =>
            {
                if (await TryDoAsync(index, token))
                    return;

                await stopping.CancelAsync();
            });
        }
        catch (OperationCanceledException) when (_stop is not null && !cancellationToken.IsCancellationRequested)
        {
            return Stopped(_stop);
        }

        return _stop is null ? Ended(folder) : Stopped(_stop);
    }

    /// <summary>Does one item; false when there is no use in going on with the others.</summary>
    private async Task<bool> TryDoAsync(int index, CancellationToken cancellationToken)
    {
        TItem item = items[index];

        if (await step.FindAsync(item, cancellationToken) is { } done)
        {
            Keep(() => Skip(index, done));

            return true;
        }

        Answer<MadeItem<TDone>> answer = await step.RunAsync(item, cancellationToken);

        if (answer.TryGet(out MadeItem<TDone>? made))
        {
            Keep(() => Add(index, made));

            return true;
        }

        IReadOnlyList<string> saved = Refusals.SavedIn(answer.Details);

        if (Refusals.IsOfEveryItem(answer.Type))
        {
            Keep(() => Stop(Answer.Failed(answer.Error, $"{answer.Hint} The same call then passes over what is done.".TrimStart(), answer.Type), saved));

            return false;
        }

        Keep(() => _failed[index] = new FailedItem(step.NameOf(item), answer.Type ?? ErrorTypes.Internal, answer.Error) { Saved = saved });

        return true;
    }

    private void Stop(AnswerFailure stop, IReadOnlyList<string> saved)
    {
        if (_stop is not null)
            return;

        _stop = stop;
        _savedByStop = saved;
    }

    private void Skip(int index, TDone done)
    {
        _done[index] = done;
        _skipped++;
    }

    private void Add(int index, MadeItem<TDone> made)
    {
        int room = BatchLimits.MaxShown - _shown.Values.Sum(pictures => pictures.Count);

        _done[index] = made.Done;

        if (room > 0)
            _shown[index] = [.. made.Pictures.Take(room)];
    }

    /// <remarks>Several items end at once, and the progress has to grow in the order it is told.</remarks>
    private void Keep(Action change)
    {
        lock (_gate)
        {
            change();
            progress.Report(Stage());
        }
    }

    private JobProgress Stage()
    {
        int ended = _done.Count + _failed.Count;
        string failed = _failed.Count == 0 ? "" : $", {_failed.Count} failed";

        return new JobProgress(ended, items.Count, $"{ended} of {items.Count} ended{failed}");
    }

    private Answer<BatchResult<TDone>> Ended(string folder)
    {
        if (_done.Count == 0)
            return Refusals.NoneOf(items.Count, _failed.Values.First());

        BatchResult<TDone> result = new(
            folder,
            _done.Count - _skipped,
            _skipped,
            _failed.Count,
            [.. _done.Values.Take(BatchLimits.MaxNamed)],
            [.. _failed.Values.Take(BatchLimits.MaxFailuresNamed)],
            [.. _shown.Values.SelectMany(pictures => pictures).Select(picture => picture.File)]);

        return Answer.Ok(result);
    }

    /// <summary>The failure with how far the batch came and what the item that stopped it saved: those files lie on the disk, and only the answer can say so.</summary>
    private AnswerFailure Stopped(AnswerFailure stop)
    {
        JsonObject reached = new()
        {
            ["done"] = _done.Count,
            ["failed"] = _failed.Count,
            ["left"] = items.Count - _done.Count - _failed.Count,
            ["saved"] = new JsonArray([.. _savedByStop.Select(file => (JsonNode?)JsonValue.Create(file))])
        };

        return stop with { Details = reached };
    }
}
