using Snail.Imagery.Server.Domain.Drawings;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The program that draws.</summary>
internal interface IDrawingEngine
{
    /// <summary>Its name and version; null when it is not installed.</summary>
    string? Version { get; }

    /// <summary>Draws into <paramref name="folder"/>; cancelling stops the program and everything it started.</summary>
    Task<DrawingResult> DrawAsync(DrawingInstructions task, string folder, CancellationToken cancellationToken);
}
