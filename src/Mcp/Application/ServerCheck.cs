using Snail.MCP.Imagery.Configuration;
using Snail.MCP.Imagery.Domain;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Application;

/// <summary>Looks whether the Imagery server answers and how busy it is.</summary>
/// <param name="settings">Where it is.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class ServerCheck(ImagerySettings settings, IImageryClient? imagery = null)
{
    /// <summary>The state of things now.</summary>
    /// <remarks>An Imagery server that does not answer is a finding and not a failure: this is what says so.</remarks>
    public async Task<Diagnosis> LookAsync(CancellationToken cancellationToken)
    {
        if (imagery is null)
            return new Diagnosis(null, null, ImagerySettings.WhatToSet);

        try
        {
            return new Diagnosis(settings.Address, await imagery.GetStatusAsync(cancellationToken), null);
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            AnswerFailure said = Refusals.Of(failure);

            return new Diagnosis(settings.Address, null, $"{said.Error} {said.Hint}".TrimEnd());
        }
    }
}
