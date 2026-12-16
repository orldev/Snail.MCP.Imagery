using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Line;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Models;

/// <summary>What asking for a model came to: the model, or a refusal.</summary>
/// <param name="Model">The model; null when it was refused.</param>
/// <param name="IsNew">Whether this call began the installation.</param>
/// <param name="Refused">Why not; null when it was accepted.</param>
internal sealed record Ordered(ImageryModel? Model, bool IsNew = false, Refused? Refused = null);

/// <summary>Where models are looked up, asked for and removed, and where the installer takes the next one.</summary>
internal sealed class ModelDesk(
    LineDesk line,
    LineStore store,
    ModelShelf shelf,
    IWeightSource weights,
    Changes changes,
    TimeProvider time,
    IOptions<ServerSettings> settings)
{
    /// <summary>How long after its last work a model still counts as used by a client.</summary>
    private static readonly TimeSpan Recent = TimeSpan.FromDays(30);

    private readonly Lock _gate = new();

    private RunningInstallation? _running;

    /// <summary>Every model of the catalog.</summary>
    public IReadOnlyList<ImageryModel> All()
    {
        IReadOnlyList<ModelUse> uses = store.ModelUses();
        IReadOnlyList<Installation> installations = store.Installations();

        return [.. ModelCatalog.All.Select(model => Described(model, uses, installations))];
    }

    /// <summary>The model of that name; null when there is none.</summary>
    public ImageryModel? Find(string name) =>
        ModelCatalog.Find(name) is { } model ? Described(model, store.ModelUses(), store.Installations()) : null;

    /// <summary>The model of that name once its installation is over, or as it is when <paramref name="wait"/> is over.</summary>
    public Task<ImageryModel?> FindSettledAsync(string name, TimeSpan wait, CancellationToken cancellationToken) =>
        changes.WaitForAsync(() => Find(name), model => model.Installation is not { Failure: null }, wait, cancellationToken);

    /// <summary>Asks for a model, or finds it installed or on its way.</summary>
    public Ordered Order(string client, string name)
    {
        if (ModelCatalog.Find(name) is not { } model)
            return new Ordered(null, Refused: Refusals.NoModel(name));

        lock (_gate)
        {
            if (shelf.IsWithdrawn(model))
                return new Ordered(null, Refused: Leaving(model));

            if (shelf.IsInstalled(model) || store.Installations().Any(known => IsOf(model, known) && known.Failure is null))
                return new Ordered(Find(name));

            if (ProblemOfSpace(model) is { } full)
                return new Ordered(null, Refused: full);

            store.AddInstallation(new Installation(model.Name, client, time.GetUtcNow()));
        }

        changes.Announce();

        return new Ordered(Find(name), IsNew: true);
    }

    /// <summary>Removes a model: stops its download and deletes its weights; null when it is gone, or why it is not.</summary>
    /// <remarks>Not cancelled with the request: weights deleted by half are worse than either.</remarks>
    public async Task<Refused?> RemoveAsync(string client, string name, bool evenIfUsed)
    {
        if (ModelCatalog.Find(name) is not { } model)
            return Refusals.NoModel(name);

        RunningInstallation? running;

        lock (_gate)
        {
            if (RefusalToRemove(client, model, evenIfUsed) is { } refused)
                return refused;

            store.RemoveInstallation(model.Name);
            running = _running?.Model == model ? _running : null;
            running?.Remove();
        }

        try
        {
            await (running?.Ended ?? Task.CompletedTask);
            ImageryRefusal? failure = shelf.HasFilesOf(model) ? await weights.RemoveAsync(model, CancellationToken.None) : null;

            return failure is null ? null : new Refused(StatusCodes.Status500InternalServerError, failure);
        }
        finally
        {
            shelf.Return(model);
            changes.Announce();
        }
    }

    /// <summary>Takes the first model somebody asked for; null when nobody did.</summary>
    public RunningInstallation? TakeNext()
    {
        lock (_gate)
        {
            Installation? next = store.Installations().FirstOrDefault(known => known.Failure is null);
            _running = next is not null && ModelCatalog.Find(next.Model) is { } model ? new RunningInstallation(model, next.Client) : null;

            if (next is not null && _running is null)
                store.RemoveInstallation(next.Model);

            return _running;
        }
    }

    /// <summary>Writes down how the running installation ended; a removed one is written nowhere.</summary>
    public void Finish(RunningInstallation running, ImageryRefusal? failure)
    {
        lock (_gate)
        {
            _running = null;

            if (running.IsRemoved)
                return;

            if (failure is null)
                store.RemoveInstallation(running.Model.Name);
            else
                store.FailInstallation(running.Model.Name, failure);
        }

        changes.Announce();
    }

    /// <remarks>The withdrawal comes last: a refusal before it leaves the model on the shelf.</remarks>
    private Refused? RefusalToRemove(string client, KnownModel model, bool evenIfUsed)
    {
        if (shelf.IsWithdrawn(model))
            return Leaving(model);

        if (!shelf.HasFilesOf(model) && !store.Installations().Any(known => IsOf(model, known)))
            return new Refused(StatusCodes.Status404NotFound, new ImageryRefusal($"The model '{model.Name}' is not installed.", null, RefusalTypes.NotFound));

        if (!evenIfUsed && shelf.IsInstalled(model) && UsersOf(client, model) is { Count: > 0 } users)
            return InUse($"The model '{model.Name}' is in use: {string.Join("; ", users)}.", "Remove it only when a person agrees to that: ask again with evenIfUsed=true.");

        int unfinished = line.Withdraw(model);

        return unfinished == 0
            ? null
            : InUse($"{unfinished} drawings or cutouts with the model '{model.Name}' are not finished.", "Wait for them to finish, or remove them first.");
    }

    private List<string> UsersOf(string client, KnownModel model)
    {
        List<string> users = [];
        DateTimeOffset since = time.GetUtcNow() - Recent;
        IEnumerable<ModelUse> others = store.ModelUses()
            .Where(use => string.Equals(use.Model, model.Name, StringComparison.Ordinal) && !string.Equals(use.Client, client, StringComparison.Ordinal))
            .Where(use => use.LastUsedAt >= since);

        users.AddRange(NeighboursOf(model).Select(neighbour => $"{neighbour} runs it past this server"));
        users.AddRange(others.Select(use => $"{use.Client} used it on {use.LastUsedAt:yyyy-MM-dd}"));

        if (IsDefault(model))
            users.Add("it is the one used when a request names no model");

        return users;
    }

    private Refused? ProblemOfSpace(KnownModel model)
    {
        long missing = model.Bytes - shelf.BytesOf(model);
        long free = shelf.FreeBytes;

        if (free - missing >= settings.Value.SpareBytes)
            return null;

        ImageryRefusal full = new(
            $"The model '{model.Name}' needs {missing} more bytes, and the disk has {free} free, of which {settings.Value.SpareBytes} stay free.",
            "Remove a model nobody uses first.",
            RefusalTypes.NoSpace);

        return new Refused(StatusCodes.Status507InsufficientStorage, full);
    }

    private ImageryModel Described(KnownModel model, IReadOnlyList<ModelUse> uses, IReadOnlyList<Installation> installations)
    {
        List<ModelUse> latest = [.. uses.Where(use => string.Equals(use.Model, model.Name, StringComparison.Ordinal)).OrderByDescending(use => use.LastUsedAt)];
        bool isInstalled = shelf.IsInstalled(model);
        Installation? installation = isInstalled ? null : installations.FirstOrDefault(known => IsOf(model, known));

        ImageryModel described = new()
        {
            Name = model.Name,
            Title = model.Title,
            Purpose = model.Purpose,
            License = model.License,
            IsInstalled = isInstalled,
            IsDefault = IsDefault(model),
            UsualSteps = model.Drawing?.UsualSteps,
            Bytes = model.Bytes,
            Revision = model.Revision,
            Installation = installation is null ? null : Described(model, installation),
            LastUsedAt = latest.FirstOrDefault()?.LastUsedAt,
            UsedBy = [.. latest.Select(use => use.Client)],
            SharedWith = NeighboursOf(model)
        };

        return described;
    }

    private ModelInstallation Described(KnownModel model, Installation installation) => new()
    {
        AskedAt = installation.AskedAt,
        DoneBytes = Math.Min(model.Bytes, shelf.BytesOf(model) + shelf.IncompleteBytesOf(model)),
        Failure = installation.Failure
    };

    private IReadOnlyList<string> NeighboursOf(KnownModel model) =>
        [.. settings.Value.Neighbours.Where(neighbour => neighbour.Models.Contains(model.Name, StringComparer.Ordinal)).Select(neighbour => neighbour.Name)];

    private bool IsDefault(KnownModel model) => string.Equals(model.Name, settings.Value.DefaultFor(model.Purpose), StringComparison.Ordinal);

    private static bool IsOf(KnownModel model, Installation installation) => string.Equals(installation.Model, model.Name, StringComparison.Ordinal);

    private static Refused Leaving(KnownModel model) => new(
        StatusCodes.Status409Conflict,
        new ImageryRefusal($"The model '{model.Name}' is being removed at this moment.", "That takes seconds.", RefusalTypes.Conflict));

    private static Refused InUse(string error, string hint) => new(StatusCodes.Status409Conflict, new ImageryRefusal(error, hint, RefusalTypes.InUse));
}
