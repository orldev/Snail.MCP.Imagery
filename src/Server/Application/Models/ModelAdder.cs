using System.Text.RegularExpressions;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>Puts models of Hugging Face on the list, once it is sure that the server can run them and products may use them.</summary>
internal sealed partial class ModelAdder(ModelCatalog catalog, IModelHub hub)
{
    private const string WholeFolder = "/*";

    /// <summary>Adds a model, or finds it on the list.</summary>
    public async Task<AddResult> AddAsync(ModelAddition addition, CancellationToken cancellationToken)
    {
        if (ProblemOf(addition) is { } problem)
            return Refused(problem);

        if (catalog.FindByRepository(addition.Repository) is { } listed)
            return Listed(listed, addition.Purpose);

        (HubModel? found, ImageryError? silent) = await hub.FindAsync(addition.Repository, null, cancellationToken);

        if (found is null)
            return Refused(silent!);

        if (ProblemOfLicense(found) is { } closed)
            return Refused(closed);

        (ModelFamily? family, ImageryError? foreign) = await FamilyOfAsync(addition, found, cancellationToken);

        if (family is null)
            return Refused(foreign!);

        (HubModel? held, ImageryError? lost) = await HeldAsync(found, family, cancellationToken);

        if (held is null)
            return Refused(lost!);

        if (ProblemOfUse(addition, held, family) is { } unfit)
            return Refused(unfit);

        AddedModel model = new(
            NameOf(held, family),
            family.Name,
            held.Repository,
            held.Revision,
            OpenLicenses.IdentifierOf(found.License)!,
            addition.Purpose ?? family.Purposes[0],
            BytesOf(held, family));

        if (catalog.TryAdd(model))
            return new AddResult(model.Known(), IsNew: true);

        return catalog.FindByRepository(model.Repository) is { } same ? Listed(same, addition.Purpose) : Refused(Untaken(model));
    }

    /// <summary>Why a model was not put on the list while no other of its repository is there.</summary>
    /// <remarks>Its name was taken between the look for one and the addition, or a model this server cannot run keeps it.</remarks>
    private ImageryError Untaken(AddedModel model)
    {
        if (catalog.IsKept(model))
        {
            return new ImageryError(
                $"The name '{model.Name}' or the repository '{model.Repository}' is kept for a model added before, of a family this server does not know.",
                "A server that knows the family runs it again; until then it is not added anew.",
                ErrorTypes.Conflict);
        }

        return new ImageryError($"The name '{model.Name}' was taken by another model a moment ago.", "Ask again: the repository gets a name of its own.", ErrorTypes.Conflict);
    }

    private static ImageryError? ProblemOf(ModelAddition addition)
    {
        if (!RepositoryName().IsMatch(addition.Repository))
            return Refusals.Arguments($"repository is '{addition.Repository}'.", "It is owner/name, as in the address of the model on huggingface.co.");

        return addition.Purpose is null or ModelPurpose.Drawing or ModelPurpose.Editing
            ? null
            : Refusals.Arguments("A model of this purpose cannot be added.", "Those that draw and those that edit photos can; the others need a new version of the server.");
    }

    private static AddResult Listed(KnownModel model, ModelPurpose? purpose) =>
        purpose is null || purpose == model.Purpose
            ? new AddResult(model)
            : Refused(new ImageryError($"'{model.Repository}' is on the list as '{model.Name}' for another purpose.", "One repository stands there once.", ErrorTypes.Conflict));

    private static ImageryError? ProblemOfLicense(HubModel model)
    {
        if (OpenLicenses.IdentifierOf(model.License) is null)
            return Closed($"The license of '{model.Repository}' is '{model.License ?? "not named"}', and it is not known to allow products.");

        return model.IsGated
            ? Closed($"The files of '{model.Repository}' are for signed-in people who agreed to its terms.")
            : null;
    }

    /// <summary>The family a model runs as, or why it runs as none.</summary>
    /// <remarks>
    /// What a model was made from is asked for its license too: a copy of FLUX.2 klein 9B calls itself Apache-2.0 on its page, and the
    /// weights in it may not be used in products.
    /// </remarks>
    private async Task<(ModelFamily? Family, ImageryError? Refusal)> FamilyOfAsync(ModelAddition addition, HubModel model, CancellationToken cancellationToken)
    {
        if (ModelFamilies.Find(model.Repository) is { } itself)
            return (itself, null);

        foreach (string origin in model.BaseModels.Where(origin => ModelFamilies.Find(origin) is null))
        {
            (HubModel? found, ImageryError? silent) = RepositoryName().IsMatch(origin)
                ? await hub.FindAsync(origin, null, cancellationToken)
                : (null, Closed($"'{model.Repository}' was made from '{origin}', whose license cannot be looked up."));

            if (found is null)
                return (null, silent);

            if (ProblemOfLicense(found) is { } closed)
                return (null, closed with { Message = $"'{model.Repository}' was made from another model. {closed.Message}" });
        }

        if (addition.BaseModel is { } named)
            return ModelFamilies.Find(named) is { } given ? (given, null) : (null, Refusals.Arguments($"baseModel is '{named}'.", $"It is one of: {ModelFamilies.Names}."));

        ModelFamily? family = model.BaseModels.Select(ModelFamilies.Find).FirstOrDefault(known => known is not null);

        return family is null
            ? (null, Refusals.Arguments($"The server cannot tell how to run '{model.Repository}'.", $"If it was made from one of these, name that one as baseModel: {ModelFamilies.Names}."))
            : (family, null);
    }

    /// <summary>The model at the revision mflux holds it to, which is the newest one for all but the families themselves.</summary>
    private async Task<(HubModel? Model, ImageryError? Refusal)> HeldAsync(HubModel newest, ModelFamily family, CancellationToken cancellationToken)
    {
        bool isAsItShouldBe = !string.Equals(newest.Repository, family.Repository, StringComparison.Ordinal) || string.Equals(newest.Revision, family.Revision, StringComparison.Ordinal);

        return isAsItShouldBe ? (newest, null) : await hub.FindAsync(family.Repository, family.Revision, cancellationToken);
    }

    private static ImageryError? ProblemOfUse(ModelAddition addition, HubModel model, ModelFamily family)
    {
        if (addition.Purpose is { } purpose && !family.Purposes.Contains(purpose))
            return Refusals.Arguments(
                purpose == ModelPurpose.Editing ? $"'{model.Repository}' does not draw from photos." : $"'{model.Repository}' does not draw from words alone.",
                "Leave the purpose out to add it for what it does.");

        if (ForeignFormats.Find(model.Tags) is { } format)
            return Refusals.Arguments(
                $"The weights of '{model.Repository}' are packed as {format}, which mflux cannot read.",
                "Look for the same model unpacked, or packed for mflux or MLX.");

        string? missing = family.Files.FirstOrDefault(folder => !model.Files.Any(file => IsIn(folder, file)));

        return missing is null
            ? null
            : Refusals.Arguments(
                $"'{model.Repository}' has no folder {missing[..^WholeFolder.Length]}, so it is not a whole model mflux can read.",
                "An adapter (LoRA) and a model in one file for another program cannot be added.");
    }

    /// <remarks>Files with the same contents lie in the cache once, and are counted once when it is looked at.</remarks>
    private static long BytesOf(HubModel model, ModelFamily family)
    {
        IEnumerable<HubFile> needed = model.Files.Where(file => family.Files.Any(folder => IsIn(folder, file)));

        return needed.DistinctBy(file => file.Content, StringComparer.Ordinal).Sum(file => file.Bytes);
    }

    private static bool IsIn(string folder, HubFile file) => file.Path.StartsWith(folder[..^1], StringComparison.Ordinal);

    /// <summary>The family's name for the family itself; for another model the name of its repository, with the owner when that name is taken or reserved.</summary>
    private string NameOf(HubModel model, ModelFamily family)
    {
        if (string.Equals(model.Repository, family.Repository, StringComparison.Ordinal) && catalog.Find(family.Name) is null)
            return family.Name;

        string whole = model.Repository.ToLowerInvariant();
        string name = whole[(whole.IndexOf('/', StringComparison.Ordinal) + 1)..];
        bool isTaken = catalog.Find(name) is not null || ModelFamilies.Find(name) is not null || name == ModelRegistry.UnlistedName;

        return isTaken ? whole.Replace('/', '-') : name;
    }

    private static AddResult Refused(ImageryError refusal) => new(null, Refusal: refusal);

    private static ImageryError Closed(string error) =>
        new(error, $"The server takes models under these licenses, open to everybody: {OpenLicenses.Names}.", ErrorTypes.License);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_.-]{0,95}/[A-Za-z0-9][A-Za-z0-9_.-]{0,95}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RepositoryName();
}
