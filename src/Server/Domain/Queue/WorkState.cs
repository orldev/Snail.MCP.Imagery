namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>Where a piece of work stands; its client reads the same in the words of its kind.</summary>
internal enum WorkState
{
    /// <summary>Others come before it.</summary>
    Waiting = 0,

    /// <summary>Being done now.</summary>
    Running = 1,

    /// <summary>Finished, and its files can be read.</summary>
    Done = 2,

    /// <summary>Finished with a failure.</summary>
    Failed = 3
}
