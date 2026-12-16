using System.Globalization;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server;

/// <summary>How long a client lets the server hold an answer, as the address says it.</summary>
/// <remarks>Read here rather than bound: what does not bind is answered with an empty 400, and nobody can act on that.</remarks>
internal static class Waits
{
    /// <summary>The time in <paramref name="text"/>, none when it is left out; null when it is not a time the server holds.</summary>
    public static TimeSpan? Of(string? text)
    {
        if (text is null)
            return TimeSpan.Zero;

        bool isNumber = double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double seconds);

        return isNumber && seconds >= 0 && seconds <= DrawingLimits.MostWait.TotalSeconds ? TimeSpan.FromSeconds(seconds) : null;
    }

    /// <summary>Why <paramref name="text"/> is not such a time.</summary>
    public static Refused ProblemOf(string? text) =>
        Refusals.Arguments($"wait is '{text}'.", $"It is seconds, from 0 to {DrawingLimits.MostWait.TotalSeconds}.");
}
