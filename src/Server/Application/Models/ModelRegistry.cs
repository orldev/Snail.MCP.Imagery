using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>Where models are looked up, asked for and removed, and where the installer takes the next one.</summary>
internal sealed class ModelRegistry(
    ModelCatalog catalog,
    WorkQueue queue,
    IModelUsageStore usage,
    IModelStorage storage,
    IModelSource weights,
    ChangeSignal changes,
    TimeProvider time,
    LiveSettings live,
    IOptions<ServerSettings> settings)
{
    /// <summary>How long after its last work a model still counts as used.</summary>
    /// <summary>How long a model stays needed after its last work; one unused longer is marked as one to delete.</summary>
    public static readonly TimeSpan Recent = TimeSpan.FromDays(30);

    private readonly Lock _gate = new();

    private RunningInstallation? _running;

    /// <summary>Every model of the catalog.</summary>
    public IReadOnlyList<ImageryModel> All()
    {
        IReadOnlyList<ModelUse> uses = usage.ModelUses();
        IReadOnlyList<Installation> installations = usage.Installations();

        return [.. catalog.All.Select(model => Described(model, uses, installations))];
    }

    /// <summary>The model of that name; null when there is none.</summary>
    public ImageryModel? Find(string name) =>
        catalog.Find(name) is { } model ? Described(model, usage.ModelUses(), usage.Installations()) : null;

    /// <summary>The word the weights of no model are asked for by in place of a name, which no model is given.</summary>
    public const string UnlistedName = "unlisted";

    /// <summary>The weights on this Mac that are of no model of the catalog.</summary>
    public IReadOnlyList<UnlistedModel> Unlisted() => storage.Unlisted(catalog.All);

    /// <summary>The model of that name once its installation is over, or as it is when <paramref name="wait"/> is over.</summary>
    public Task<ImageryModel?> FindSettledAsync(string name, TimeSpan wait, CancellationToken cancellationToken) =>
        changes.WaitForAsync(() => Find(name), model => model.Installation is not { Failure: null }, wait, cancellationToken);

    /// <summary>Asks for a model, or finds it installed or on its way.</summary>
    public InstallResult Install(string client, string name)
    {
        if (catalog.Find(name) is not { } model)
            return new InstallResult(null, Refusal: Refusals.NoModel(name, catalog.Names));

        lock (_gate)
        {
            if (storage.IsWithdrawn(model))
                return new InstallResult(null, Refusal: Leaving(model));

            if (storage.IsInstalled(model) || usage.Installations().Any(known => IsOf(model, known) && known.Failure is null))
                return new InstallResult(Find(name));

            if (ProblemOfSpace(model) is { } full)
                return new InstallResult(null, Refusal: full);

            usage.AddInstallation(new Installation(model.Name, client, time.GetUtcNow()));
        }

        changes.Announce();

        return new InstallResult(Find(name), IsNew: true);
    }

    /// <summary>Removes a model: stops its download and deletes its weights; null when it is gone, or why it is not.</summary>
    /// <remarks>
    /// Not cancelled with the request: weights deleted by half are worse than either. Once the model is withdrawn, whatever
    /// fails returns it: one left withdrawn could be neither used, installed nor removed until the server was started again.
    /// </remarks>
    public async Task<ImageryError?> RemoveAsync(string client, string name, bool evenIfUsed)
    {
        if (catalog.Find(name) is not { } model)
            return Refusals.NoModel(name, catalog.Names);

        lock (_gate)
        {
            if (RefusalToRemove(client, model, evenIfUsed) is { } refused)
                return refused;
        }

        try
        {
            await StopInstalling(model);

            ImageryError? failure = storage.HasFilesOf(model) ? await weights.RemoveAsync(model, CancellationToken.None) : null;

            if (failure is null)
                catalog.Remove(model);

            return failure;
        }
        finally
        {
            storage.Return(model);
            changes.Announce();
        }
    }

    /// <summary>Takes the first model somebody asked for; null when nobody did.</summary>
    public RunningInstallation? TakeNext()
    {
        lock (_gate)
        {
            Installation? next = usage.Installations().FirstOrDefault(known => known.Failure is null);
            _running = next is not null && catalog.Find(next.Model) is { } model ? new RunningInstallation(model, next.Client) : null;

            if (next is not null && _running is null)
                usage.RemoveInstallation(next.Model);

            return _running;
        }
    }

    /// <summary>Writes down how the running installation ended; a removed one is written nowhere.</summary>
    public void Finish(RunningInstallation running, ImageryError? failure)
    {
        lock (_gate)
        {
            _running = null;

            if (running.IsRemoved)
                return;

            if (failure is null)
                usage.RemoveInstallation(running.Model.Name);
            else
                usage.FailInstallation(running.Model.Name, failure);
        }

        changes.Announce();
    }

    /// <summary>Lets go of an installation that is over, whether it was written down or not.</summary>
    /// <remarks>Held on to after a failure or at the stop of the server, it would be told to stop after it was disposed.</remarks>
    public void Release(RunningInstallation running)
    {
        lock (_gate)
        {
            if (_running == running)
                _running = null;
        }
    }

    /// <summary>Takes a model off the list of those asked for, and stops its download; ends once the download lets go of the files.</summary>
    private Task StopInstalling(KnownModel model)
    {
        lock (_gate)
        {
            usage.RemoveInstallation(model.Name);

            if (_running is not { } running || running.Model != model)
                return Task.CompletedTask;

            running.Remove();

            return running.Ended;
        }
    }

    /// <remarks>The withdrawal comes last: a refusal before it leaves the model to be used.</remarks>
    private ImageryError? RefusalToRemove(string client, KnownModel model, bool evenIfUsed)
    {
        if (storage.IsWithdrawn(model))
            return Leaving(model);

        if (!model.IsAdded && !storage.HasFilesOf(model) && !usage.Installations().Any(known => IsOf(model, known)))
            return new ImageryError($"The model '{model.Name}' is not installed.", null, ErrorTypes.NotFound);

        if (!evenIfUsed && storage.IsInstalled(model) && UsersOf(client, model) is { Count: > 0 } users)
            return InUse($"The model '{model.Name}' is in use: {string.Join("; ", users)}.", "Remove it only when a person agrees to that: ask again with evenIfUsed=true.");

        int unfinished = queue.Withdraw(model);

        return unfinished == 0
            ? null
            : InUse($"{unfinished} pieces of work with the model '{model.Name}' are not finished.", "Wait for them to finish, or remove them first.");
    }

    private List<string> UsersOf(string client, KnownModel model)
    {
        List<string> users = [];
        DateTimeOffset since = time.GetUtcNow() - Recent;
        IEnumerable<ModelUse> others = usage.ModelUses()
            .Where(use => string.Equals(use.Model, model.Name, StringComparison.Ordinal) && !string.Equals(use.Client, client, StringComparison.Ordinal))
            .Where(use => use.LastUsedAt >= since);

        users.AddRange(NeighboursOf(model).Select(neighbour => $"{neighbour} runs it past this server"));
        users.AddRange(others.Select(use => $"{use.Client} used it on {use.LastUsedAt:yyyy-MM-dd}"));

        if (IsDefault(model))
            users.Add("it is the one used when a request names no model");

        return users;
    }

    /// <remarks>The downloads asked for before take their room too: each was let in against the same free bytes, and together they filled the disk.</remarks>
    private ImageryError? ProblemOfSpace(KnownModel model)
    {
        long missing = MissingBytesOf(model);
        long promised = usage.Installations()
            .Where(installation => installation.Failure is null && !IsOf(model, installation))
            .Select(installation => catalog.Find(installation.Model))
            .OfType<KnownModel>()
            .Sum(MissingBytesOf);
        long free = storage.FreeBytes;

        if (free - promised - missing >= settings.Value.SpareBytes)
            return null;

        return new ImageryError(
            $"The model '{model.Name}' needs {missing} more bytes, and the disk has {free} free, of which {promised} go to the downloads asked for before and {settings.Value.SpareBytes} stay free.",
            "Remove a model nobody uses first, or wait for the downloads under way.",
            ErrorTypes.NoSpace);
    }

    private long MissingBytesOf(KnownModel model) => Math.Max(0, model.Bytes - storage.BytesOf(model));

    private ImageryModel Described(KnownModel model, IReadOnlyList<ModelUse> uses, IReadOnlyList<Installation> installations)
    {
        List<ModelUse> latest = [.. uses.Where(use => string.Equals(use.Model, model.Name, StringComparison.Ordinal)).OrderByDescending(use => use.LastUsedAt)];
        bool isInstalled = storage.IsInstalled(model);
        Installation? installation = isInstalled ? null : installations.FirstOrDefault(known => IsOf(model, known));

        ImageryModel described = new()
        {
            Name = model.Name,
            Title = model.Title,
            Purpose = model.Purpose,
            License = model.License,
            IsInstalled = isInstalled,
            IsDefault = IsDefault(model),
            DefaultSteps = model.UsualSteps,
            Bytes = model.Bytes,
            Revision = model.Revision,
            Installation = installation is null ? null : Described(model, installation),
            LastUsedAt = latest.FirstOrDefault()?.LastUsedAt,
            UsedBy = [.. latest.Select(use => use.Client)],
            SharedWith = NeighboursOf(model),
            UnusedSince = isInstalled ? UnusedSince(model, latest.FirstOrDefault()?.LastUsedAt) : null,
            IsAdded = model.IsAdded
        };

        return described;
    }

    /// <summary>Since when nobody needs an installed model; null when somebody may.</summary>
    /// <remarks>One nobody used yet counts from the day it came: it may have been installed for tomorrow.</remarks>
    private DateTimeOffset? UnusedSince(KnownModel model, DateTimeOffset? lastUsedAt)
    {
        if (IsDefault(model) || NeighboursOf(model).Count > 0)
            return null;

        DateTimeOffset? since = new[] { lastUsedAt, storage.ArrivedAt(model) }.Max();

        return since <= time.GetUtcNow() - Recent ? since : null;
    }

    private ModelInstallation Described(KnownModel model, Installation installation) => new()
    {
        CreatedAt = installation.AskedAt,
        DoneBytes = Math.Min(model.Bytes, storage.BytesOf(model) + storage.IncompleteBytesOf(model)),
        Failure = installation.Failure
    };

    private IReadOnlyList<string> NeighboursOf(KnownModel model) =>
        [.. live.Neighbours.Where(neighbour => neighbour.Models.Contains(model.Name, StringComparer.Ordinal)).Select(neighbour => neighbour.Name)];

    private bool IsDefault(KnownModel model) => string.Equals(model.Name, settings.Value.DefaultFor(model.Purpose), StringComparison.Ordinal);

    private static bool IsOf(KnownModel model, Installation installation) => string.Equals(installation.Model, model.Name, StringComparison.Ordinal);

    private static ImageryError Leaving(KnownModel model) =>
        new($"The model '{model.Name}' is being removed at this moment.", "That takes seconds.", ErrorTypes.Conflict);

    private static ImageryError InUse(string error, string hint) => new(error, hint, ErrorTypes.InUse);
}
