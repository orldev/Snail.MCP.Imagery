namespace Snail.Imagery.Server.Tests;

/// <summary>The clock of the system, moved on by a test.</summary>
internal sealed class ShiftedTime : TimeProvider
{
    /// <summary>How far it is ahead.</summary>
    public TimeSpan Shift { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
}
