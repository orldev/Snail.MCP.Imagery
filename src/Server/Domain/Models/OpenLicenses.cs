namespace Snail.Imagery.Server.Domain.Models;

/// <summary>The licenses that let what a model makes go into products.</summary>
internal static class OpenLicenses
{
    private static readonly IReadOnlyDictionary<string, string> Identifiers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["apache-2.0"] = "Apache-2.0",
        ["mit"] = "MIT",
        ["bsd-2-clause"] = "BSD-2-Clause",
        ["bsd-3-clause"] = "BSD-3-Clause",
        ["isc"] = "ISC",
        ["cc0-1.0"] = "CC0-1.0",
        ["cc-by-4.0"] = "CC-BY-4.0",
        ["unlicense"] = "Unlicense"
    };

    /// <summary>Their names in one line, for a refusal.</summary>
    public static string Names => string.Join(", ", Identifiers.Values);

    /// <summary>The SPDX identifier of a license as Hugging Face writes it; null when it is not an open one.</summary>
    public static string? IdentifierOf(string? license) => license is null ? null : Identifiers.GetValueOrDefault(license);
}
