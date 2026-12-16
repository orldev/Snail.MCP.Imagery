namespace Snail.Imagery.Server.Tests;

/// <summary>A clock whose timers go off a hundred times sooner, so that a wait of a minute is one of half a second.</summary>
internal sealed class HurriedTime : TimeProvider
{
    private const int Hurry = 100;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        base.CreateTimer(callback, state, dueTime > TimeSpan.Zero ? dueTime / Hurry : dueTime, period);
}
