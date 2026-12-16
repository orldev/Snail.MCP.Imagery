namespace Snail.Imagery.Server.Domain.Models;

/// <summary>How a model draws.</summary>
/// <param name="Program">The program of mflux that draws with it.</param>
/// <param name="UsualSteps">Steps it takes when a request names none.</param>
/// <param name="Bits">What its weights are quantized to while it draws.</param>
/// <param name="Guidance">How hard it is held to the prompt; the program's own choice when null.</param>
internal sealed record DrawingHabits(string Program, int UsualSteps, int Bits, int? Guidance = null);
