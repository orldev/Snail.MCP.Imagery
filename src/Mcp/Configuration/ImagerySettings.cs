using System.Collections;
using Microsoft.Extensions.Configuration;
using Snail.Sdk.Mcp.Hosting;

namespace Snail.MCP.Imagery.Configuration;

/// <summary>Where the Imagery server is and the key it knows this one by: the settings file, then the <c>SNAIL_MCP_IMAGERY_</c> variables.</summary>
/// <param name="Address">The server's address; empty when it is not set.</param>
/// <param name="ApiKey">The key; empty when it is not set.</param>
public sealed record ImagerySettings(string Address, string ApiKey)
{
    /// <summary>The server's short name, which names its settings file, its jobs and the prefix of its variables.</summary>
    public const string Name = "imagery";

    /// <summary>Whether there is a server to ask; without one this server starts, and its tools say what to set.</summary>
    public bool HasServer => Address.Length > 0;

    /// <summary>The variables a person sets, for an answer that says nothing is set.</summary>
    public static string WhatToSet => $"Set {SettingOf(nameof(Address))} to the address of the Imagery server and {SettingOf(nameof(ApiKey))} to the key it gave this client, and start this server again.";

    /// <summary>The settings as they stand: the settings file found, then the process's variables.</summary>
    public static ImagerySettings Read() => Read(ServerSettings.FileOf(Name), Environment.GetEnvironmentVariables());

    /// <summary>The settings of <paramref name="file"/>, when there is one, under the server's variables among <paramref name="variables"/>.</summary>
    /// <exception cref="StartRefusedException">A setting holds what it cannot mean.</exception>
    public static ImagerySettings Read(string? file, IDictionary variables)
    {
        IConfiguration source = new ConfigurationBuilder().AddServerSettings(Name, file, variables).Build();
        ImagerySettings settings = new(source[nameof(Address)]?.Trim() ?? "", source[nameof(ApiKey)]?.Trim() ?? "");
        IReadOnlyList<string> problems = [.. settings.Problems()];

        return problems.Count == 0 ? settings : throw new StartRefusedException(string.Join(' ', problems));
    }

    private IEnumerable<string> Problems()
    {
        bool isAddress = Uri.TryCreate(Address, UriKind.Absolute, out Uri? address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);

        if (HasServer && !isAddress)
            yield return $"{SettingOf(nameof(Address))} is '{Address}'; it is an http or https address, such as http://mini:11540.";

        if (HasServer && ApiKey.Length == 0)
            yield return $"{SettingOf(nameof(ApiKey))} is empty; it is the key the Imagery server gave this client.";

        if (!ApiKey.All(char.IsAsciiLetterOrDigit))
            yield return $"{SettingOf(nameof(ApiKey))} holds something that is not a latin letter or a digit, so it is not a key of the Imagery server.";

        if (!HasServer && ApiKey.Length > 0)
            yield return $"{SettingOf(nameof(Address))} is empty while {SettingOf(nameof(ApiKey))} is set; it is the address of the Imagery server.";
    }

    private static string SettingOf(string key) => ServerSettings.NameOfSetting(Name, key);
}
