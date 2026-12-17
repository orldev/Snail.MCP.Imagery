using Snail.Imagery.Server.Domain.Models;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The models somebody put on the list, kept so that they survive a restart.</summary>
internal interface IAddedModelStore
{
    /// <summary>All of them, in the order they were added.</summary>
    IReadOnlyList<AddedModel> All();

    /// <summary>Writes a model down.</summary>
    void Add(AddedModel model);

    /// <summary>Forgets a model.</summary>
    void Remove(string name);
}
