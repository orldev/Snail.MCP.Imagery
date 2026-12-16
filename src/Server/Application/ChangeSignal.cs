namespace Snail.Imagery.Server.Application;

/// <summary>Tells everybody who waits that something changed: work in the queue, or a model on its way.</summary>
/// <remarks>Take <see cref="Next"/> before looking: a change made after the look then ends the wait instead of being missed.</remarks>
internal sealed class ChangeSignal(TimeProvider time)
{
    private TaskCompletionSource _next = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends at the next change.</summary>
    public Task Next => Volatile.Read(ref _next).Task;

    /// <summary>Says that something changed.</summary>
    public void Announce() =>
        Interlocked.Exchange(ref _next, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();

    /// <summary>What <paramref name="look"/> finds once <paramref name="isSettled"/> says so, or as it is when <paramref name="wait"/> is over; null as soon as it finds nothing.</summary>
    public async Task<T?> WaitForAsync<T>(Func<T?> look, Func<T, bool> isSettled, TimeSpan wait, CancellationToken cancellationToken)
        where T : class
    {
        long since = time.GetTimestamp();
        Task changed = Next;
        T? found = look();

        while (found is not null && !isSettled(found))
        {
            TimeSpan left = wait - time.GetElapsedTime(since);

            if (left <= TimeSpan.Zero || !await HasEndedAsync(changed, left, cancellationToken))
                return look();

            changed = Next;
            found = look();
        }

        return found;
    }

    private async Task<bool> HasEndedAsync(Task changed, TimeSpan limit, CancellationToken cancellationToken)
    {
        try
        {
            await changed.WaitAsync(limit, time, cancellationToken);

            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }
}
