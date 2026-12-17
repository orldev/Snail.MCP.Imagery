using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>The model a batch names.</summary>
internal static class BatchModels
{
    /// <summary>Why the server cannot do the batch with the model of that name; null when it can, or when there is no name.</summary>
    /// <remarks>Asked once before the first item: a wrong name would be refused for each of them, one after another.</remarks>
    public static async Task<AnswerFailure?> ProblemOfAsync(IModels models, string? name, ModelPurpose purpose, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        IReadOnlyList<ImageryModel> known = await models.GetAllAsync(cancellationToken);

        return known.Any(model => model.Purpose == purpose && model.Name == name)
            ? null
            : Refusals.Arguments($"The server has no model '{name}' for this.", $"Leave model out, or name one imagery_models lists with the purpose {ToolAnswer.Word(purpose, WordCase.Camel)}.");
    }
}
