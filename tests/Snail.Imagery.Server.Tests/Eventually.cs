namespace Snail.Imagery.Server.Tests;

/// <summary>Waiting for what another thread does, with a limit.</summary>
internal static class Eventually
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    public static async Task TrueAsync(Func<bool> condition)
    {
        using CancellationTokenSource limit = new(Limit);

        while (!condition())
            await Task.Delay(10, limit.Token);
    }
}
