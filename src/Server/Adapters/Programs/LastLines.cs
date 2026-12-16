namespace Snail.Imagery.Server.Adapters.Programs;

/// <summary>The last lines a program wrote into one of its streams.</summary>
/// <remarks>One per stream: the two are read side by side, and a long output would push the one line of the error out.</remarks>
internal sealed class LastLines(int most)
{
    private readonly Queue<string> _lines = new();

    private readonly Lock _gate = new();

    /// <summary>Whether it wrote nothing.</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_gate)
                return _lines.Count == 0;
        }
    }

    /// <summary>Keeps a line and forgets the oldest past the most; an empty one is not kept.</summary>
    public void Add(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        lock (_gate)
        {
            _lines.Enqueue(line.Trim());

            if (_lines.Count > most)
                _lines.Dequeue();
        }
    }

    /// <summary>The lines in their order, in one line.</summary>
    public override string ToString()
    {
        lock (_gate)
            return string.Join(" | ", _lines);
    }
}
