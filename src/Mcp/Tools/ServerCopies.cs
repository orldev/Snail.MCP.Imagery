namespace Snail.MCP.Imagery.Tools;

/// <summary>What the Imagery server still holds of finished work once this machine has the files.</summary>
internal static class ServerCopies
{
    /// <summary>Has the server forget the work.</summary>
    /// <remarks>The files are saved already: a server that does not hear this forgets the work by itself later.</remarks>
    public static async Task DropAsync(Func<CancellationToken, Task<bool>> remove, CancellationToken cancellationToken)
    {
        try
        {
            await remove(cancellationToken);
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return;
        }
    }

    /// <summary>How long the work took, to a tenth of a second; 0 when the server did not say.</summary>
    public static double SecondsBetween(DateTimeOffset? started, DateTimeOffset? ended) =>
        started is { } from && ended is { } to ? Math.Round((to - from).TotalSeconds, 1) : 0;
}
