using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>What is written down about models: who used them, and which are on their way.</summary>
internal interface IModelUsageStore
{
    /// <summary>Writes down that a model worked for a client.</summary>
    void RecordUse(ModelUse use);

    /// <summary>Who used which model, and when last; kept after the work is forgotten.</summary>
    IReadOnlyList<ModelUse> ModelUses();

    /// <summary>Writes down that a model is asked for, in place of an earlier attempt.</summary>
    void AddInstallation(Installation installation);

    /// <summary>The installations under way and those that failed, the oldest first.</summary>
    IReadOnlyList<Installation> Installations();

    /// <summary>Writes down why an installation ended without the weights.</summary>
    void FailInstallation(string model, ImageryRefusal failure);

    /// <summary>Forgets an installation: it is over, or nobody wants it.</summary>
    void RemoveInstallation(string model);
}
