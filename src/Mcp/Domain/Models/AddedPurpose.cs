using System.Text.Json.Serialization;

namespace Snail.MCP.Imagery.Domain.Models;

/// <summary>What a model can be added for: the others need code of their own at the server.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AddedPurpose>))]
public enum AddedPurpose
{
    /// <summary>It draws from words.</summary>
    [JsonStringEnumMemberName("drawing")]
    Drawing = 0,

    /// <summary>It draws from photos and words about them.</summary>
    [JsonStringEnumMemberName("editing")]
    Editing = 1
}
