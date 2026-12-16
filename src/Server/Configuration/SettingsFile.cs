namespace Snail.Imagery.Server.Configuration;

/// <summary>The settings file kept apart from the program, so an update never overwrites it.</summary>
internal static class SettingsFile
{
    /// <summary>The variable that names the file.</summary>
    public const string Variable = "SNAIL_IMAGERY_SETTINGS";

    extension(WebApplicationBuilder builder)
    {
        /// <summary>Reads the file <see cref="Variable"/> names, when it is set, over appsettings.json.</summary>
        public WebApplicationBuilder AddSettingsFile()
        {
            string? file = builder.Configuration[Variable];

            if (!string.IsNullOrWhiteSpace(file))
                builder.Configuration.AddJsonFile(ServerSettings.Resolved(file), optional: false, reloadOnChange: false);

            return builder;
        }
    }
}
