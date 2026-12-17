namespace Snail.Imagery.Server.Configuration;

/// <summary>The settings file kept apart from the program, so an update never overwrites it.</summary>
internal static class SettingsFile
{
    /// <summary>The variable that names the file.</summary>
    public const string Variable = "SNAIL_IMAGERY_SETTINGS";

    /// <summary>The full path <see cref="Variable"/> names; null when it is not set.</summary>
    public static string? PathIn(IConfiguration configuration) =>
        configuration[Variable] is { } file && !string.IsNullOrWhiteSpace(file) ? ServerSettings.Resolved(file) : null;

    extension(WebApplicationBuilder builder)
    {
        /// <summary>Reads the file <see cref="Variable"/> names, when it is set, over appsettings.json.</summary>
        public WebApplicationBuilder AddSettingsFile()
        {
            if (PathIn(builder.Configuration) is { } file)
                builder.Configuration.AddJsonFile(file, optional: false, reloadOnChange: false);

            return builder;
        }
    }
}
