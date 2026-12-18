namespace Snail.Imagery.Server.Tests;

/// <summary>Waiting for what another thread does, with a limit.</summary>
internal static class Eventually
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    /// <summary>Ends once the condition holds; fails when it has not within the limit.</summary>
    public static async Task TrueAsync(Func<bool> condition)
    {
        using CancellationTokenSource limit = new(Limit);

        while (!condition())
            await Task.Delay(10, limit.Token);
    }

    /// <summary>Ends once the condition, which has to ask over the network, holds; fails when it has not within the limit.</summary>
    public static async Task TrueAsync(Func<Task<bool>> condition)
    {
        using CancellationTokenSource limit = new(Limit);

        while (!await condition())
            await Task.Delay(10, limit.Token);
    }
}
