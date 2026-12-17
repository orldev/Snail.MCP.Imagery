using System.Collections.Concurrent;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests;

/// <summary>A hub with the models a test wrote into it.</summary>
internal sealed class WrittenHub(params HubModel[] models) : IModelHub
{
    /// <summary>What was asked for, with the revision.</summary>
    public ConcurrentQueue<(string Repository, string? Revision)> Asked { get; } = [];

    /// <summary>A whole model of a family: a file of a thousand bytes in each folder, the same one in the first two.</summary>
    public static HubModel Whole(string repository, string? license = "apache-2.0", string revision = "r1", params string[] madeFrom) => new(
        repository,
        revision,
        license,
        IsGated: false,
        madeFrom,
        ["safetensors", "4-bit", "mlx"],
        [
            new("README.md", "b0", 9),
            new("text_encoder/model.safetensors", "b1", 1000),
            new("tokenizer/tokenizer.json", "b1", 1000),
            new("transformer/model.safetensors", "b2", 1000),
            new("transformer/more/model.safetensors", "b3", 1000),
            new("vae/model.safetensors", "b4", 1000)
        ]);

    public Task<(HubModel? Model, ImageryRefusal? Refusal)> FindAsync(string repository, string? revision, CancellationToken cancellationToken)
    {
        Asked.Enqueue((repository, revision));
        HubModel? found = models.FirstOrDefault(model => string.Equals(model.Repository, repository, StringComparison.OrdinalIgnoreCase) && (revision ?? model.Revision) == model.Revision);
        ImageryRefusal? refusal = found is null ? new ImageryRefusal($"no '{repository}'", null, RefusalTypes.NotFound) : null;

        return Task.FromResult((found, refusal));
    }
}
