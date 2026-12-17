using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>What makes the vectors of a call: the model it names, or the server's usual one.</summary>
internal static class EmbeddingModels
{
    /// <summary>The model of that name, or the usual one when there is no name.</summary>
    /// <remarks>Asked before anything is sent: the revision says which remembered vectors still hold.</remarks>
    public static async Task<Answer<EmbeddingModel>> FindAsync(IModels models, string? name, CancellationToken cancellationToken)
    {
        string? wanted = string.IsNullOrWhiteSpace(name) ? null : name;
        IReadOnlyList<ImageryModel> known = await models.GetAllAsync(cancellationToken);
        ImageryModel? found = known
            .Where(model => model.Purpose == ModelPurpose.Embedding)
            .FirstOrDefault(model => wanted is null ? model.IsDefault : string.Equals(model.Name, wanted, StringComparison.Ordinal));

        if (found is not null)
            return Answer.Ok(new EmbeddingModel(found.Name, found.Revision));

        return wanted is null
            ? Refusals.Arguments("The server has no usual model that makes vectors.", "Name one imagery_models lists with the purpose embedding, or install one with imagery_model_install.")
            : Refusals.Arguments($"The server has no model '{wanted}' that makes vectors.", "Leave model out, or name one imagery_models lists with the purpose embedding.");
    }
}
