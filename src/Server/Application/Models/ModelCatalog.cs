using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>The list of models: those the server was built with and those somebody added.</summary>
internal sealed class ModelCatalog
{
    private readonly IAddedModelStore _store;

    private readonly Lock _gate = new();

    private volatile IReadOnlyList<KnownModel> _all;

    /// <summary>The list as it was when the server stopped.</summary>
    /// <remarks>A model that came with a newer server takes the place of the same one somebody had added.</remarks>
    public ModelCatalog(IAddedModelStore store)
    {
        _store = store;
        IEnumerable<KnownModel> added = store.All().Select(model => model.Known()).OfType<KnownModel>();

        _all = [.. BuiltInModels.All, .. added.Where(model => !BuiltInModels.All.Any(builtIn => IsSame(builtIn, model.Name, model.Repository)))];
    }

    /// <summary>All of them, installed or not.</summary>
    public IReadOnlyList<KnownModel> All => _all;

    /// <summary>Their names in one line, for a refusal.</summary>
    public string Names => string.Join(", ", All.Select(model => model.Name));

    /// <summary>The names of those for <paramref name="purpose"/> in one line, for a refusal.</summary>
    public string NamesFor(ModelPurpose purpose) => string.Join(", ", All.Where(model => model.Purpose == purpose).Select(model => model.Name));

    /// <summary>The model of that name; null when there is none.</summary>
    public KnownModel? Find(string name) => All.FirstOrDefault(model => string.Equals(model.Name, name, StringComparison.Ordinal));

    /// <summary>The model of that name for <paramref name="purpose"/>; null when there is none.</summary>
    public KnownModel? Find(string name, ModelPurpose purpose) => Find(name) is { } model && model.Purpose == purpose ? model : null;

    /// <summary>The model of that repository; null when there is none.</summary>
    public KnownModel? FindByRepository(string repository) =>
        All.FirstOrDefault(model => string.Equals(model.Repository, repository, StringComparison.OrdinalIgnoreCase));

    /// <summary>Puts a model on the list; false when its name or its repository is there already.</summary>
    public bool TryAdd(AddedModel model)
    {
        lock (_gate)
        {
            if (model.Known() is not { } known || _all.Any(listed => IsSame(listed, model.Name, model.Repository)))
                return false;

            _store.Add(model);
            _all = [.. _all, known];

            return true;
        }
    }

    /// <summary>Takes an added model off the list; one the server was built with stays.</summary>
    public void Remove(KnownModel model)
    {
        if (!model.IsAdded)
            return;

        lock (_gate)
        {
            _store.Remove(model.Name);
            _all = [.. _all.Where(listed => listed != model)];
        }
    }

    private static bool IsSame(KnownModel listed, string name, string repository) =>
        string.Equals(listed.Name, name, StringComparison.Ordinal) || string.Equals(listed.Repository, repository, StringComparison.OrdinalIgnoreCase);
}
