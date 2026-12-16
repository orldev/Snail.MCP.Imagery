namespace Snail.Imagery.Server.Application.Queue;

/// <summary>Forgets the work whose keeping time is over, at start and every few minutes.</summary>
internal sealed partial class ExpiredWorkCleaner(WorkQueue queue, TimeProvider time, ILogger<ExpiredWorkCleaner> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(10);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Pause, time);

        do
        {
            Sweep();
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <remarks>Whatever stops a sweep, a file the disk does not let go of or the store itself, is tried again at the next one and never stops the server.</remarks>
    private void Sweep()
    {
        try
        {
            if (queue.RemoveExpired() is > 0 and int count)
                Swept(logger, count);
        }
        catch (Exception failure)
        {
            Stuck(logger, failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Forgot {Count} pieces of work whose keeping time was over")]
    private static partial void Swept(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The sweep broke off; the next one tries again")]
    private static partial void Stuck(ILogger logger, Exception failure);
}
