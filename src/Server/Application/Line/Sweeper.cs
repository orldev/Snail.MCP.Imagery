namespace Snail.Imagery.Server.Application.Line;

/// <summary>Forgets the work whose keeping time is over, at start and every few minutes.</summary>
internal sealed partial class Sweeper(LineDesk desk, TimeProvider time, ILogger<Sweeper> logger) : BackgroundService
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

    /// <remarks>A file the disk does not let go of today is tried again at the next sweep.</remarks>
    private void Sweep()
    {
        try
        {
            if (desk.RemoveExpired() is > 0 and int count)
                Swept(logger, count);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            Stuck(logger, failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Forgot {Count} pieces of work whose keeping time was over")]
    private static partial void Swept(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Some files could not be deleted")]
    private static partial void Stuck(ILogger logger, Exception failure);
}
