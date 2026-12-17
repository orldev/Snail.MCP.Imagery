using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Configuration;

/// <summary>What makes the settings unusable, said at start rather than met by a client.</summary>
internal sealed class ServerSettingsValidation : IValidateOptions<ServerSettings>
{
    private const int HashLength = 64;

    private static readonly IReadOnlyList<(string Setting, ModelPurpose Purpose)> Defaults =
    [
        (nameof(ServerSettings.DefaultModel), ModelPurpose.Drawing),
        (nameof(ServerSettings.DefaultEditingModel), ModelPurpose.Editing),
        (nameof(ServerSettings.DefaultSubjectModel), ModelPurpose.Subject),
        (nameof(ServerSettings.DefaultBoxesModel), ModelPurpose.Boxes),
        (nameof(ServerSettings.DefaultEnlargingModel), ModelPurpose.Enlarging),
        (nameof(ServerSettings.DefaultEmbeddingModel), ModelPurpose.Embedding)
    ];

    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, ServerSettings options)
    {
        IReadOnlyList<string> problems = [.. ProblemsOf(options)];

        return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
    }

    private static IEnumerable<string> ProblemsOf(ServerSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.DataFolder))
            yield return $"{NameOf(nameof(settings.DataFolder))} is empty; it is the folder of the queue and the pictures.";

        if (string.IsNullOrWhiteSpace(settings.ProgramsFolder))
            yield return $"{NameOf(nameof(settings.ProgramsFolder))} is empty; it is the folder of mflux's programs.";

        if (string.IsNullOrWhiteSpace(settings.ModelsFolder))
            yield return $"{NameOf(nameof(settings.ModelsFolder))} is empty; it is the Hugging Face cache with the weights.";

        foreach ((string setting, ModelPurpose purpose) in Defaults)
        {
            if (BuiltInModels.Find(settings.DefaultFor(purpose), purpose) is null)
                yield return $"{NameOf(setting)} is '{settings.DefaultFor(purpose)}'; it is one of: {BuiltInModels.NamesFor(purpose)}.";
        }

        if (settings.WorkTimeout <= TimeSpan.Zero || settings.WorkTimeout > TimeSpan.FromDays(1))
            yield return $"{NameOf(nameof(settings.WorkTimeout))} is {settings.WorkTimeout}; it is more than zero and at most a day.";

        if (settings.EditingTimeout <= TimeSpan.Zero || settings.EditingTimeout > TimeSpan.FromDays(1))
            yield return $"{NameOf(nameof(settings.EditingTimeout))} is {settings.EditingTimeout}; it is more than zero and at most a day.";

        if (settings.StallTimeout <= TimeSpan.Zero || settings.StallTimeout > TimeSpan.FromDays(1))
            yield return $"{NameOf(nameof(settings.StallTimeout))} is {settings.StallTimeout}; it is more than zero and at most a day.";

        if (settings.KeptFor <= TimeSpan.Zero)
            yield return $"{NameOf(nameof(settings.KeptFor))} is {settings.KeptFor}; it is more than zero.";

        if (settings.MaxUnfinished < 1)
            yield return $"{NameOf(nameof(settings.MaxUnfinished))} is {settings.MaxUnfinished}; it is 1 or more.";

        if (settings.SpareBytes < 0)
            yield return $"{NameOf(nameof(settings.SpareBytes))} is {settings.SpareBytes}; it is 0 or more.";

        foreach (string problem in ProblemsOf(settings.Clients).Concat(ProblemsOf(settings.Neighbours)))
            yield return problem;
    }

    private static IEnumerable<string> ProblemsOf(List<NeighbourSettings> neighbours)
    {
        if (neighbours.Any(neighbour => string.IsNullOrWhiteSpace(neighbour.Name)))
            yield return $"{NameOf(nameof(ServerSettings.Neighbours))} holds a program without a {nameof(NeighbourSettings.Name)}.";

        foreach (string model in neighbours.SelectMany(neighbour => neighbour.Models).Where(model => BuiltInModels.Find(model) is null))
            yield return $"{NameOf(nameof(ServerSettings.Neighbours))} names the model '{model}'; it is one of: {BuiltInModels.Names}.";
    }

    private static IEnumerable<string> ProblemsOf(List<ClientSettings> clients)
    {
        if (clients.Count == 0)
            yield return $"{NameOf(nameof(ServerSettings.Clients))} is empty; without a client nobody can draw.";

        foreach (ClientSettings client in clients)
        {
            if (string.IsNullOrWhiteSpace(client.Name))
                yield return $"{NameOf(nameof(ServerSettings.Clients))} holds a client without a {nameof(client.Name)}.";

            if (client.KeyHash.Length != HashLength || !client.KeyHash.All(char.IsAsciiHexDigit))
                yield return $"The {nameof(client.KeyHash)} of the client '{client.Name}' is not the SHA-256 of its key: {HashLength} hex digits.";
        }

        if (clients.DistinctBy(client => client.Name, StringComparer.OrdinalIgnoreCase).Count() != clients.Count)
            yield return $"{NameOf(nameof(ServerSettings.Clients))} names a client twice.";

        if (clients.DistinctBy(client => client.KeyHash, StringComparer.OrdinalIgnoreCase).Count() != clients.Count)
            yield return $"{NameOf(nameof(ServerSettings.Clients))} gives two clients one key.";
    }

    private static string NameOf(string setting) => $"'{ServerSettings.SectionName}:{setting}'";
}
