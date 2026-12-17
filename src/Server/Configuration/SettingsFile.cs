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
        /// <remarks>launchd starts the server again every 30 seconds: a file it cannot read is said in one line, not in a trace per start.</remarks>
        /// <exception cref="StartRefusedException">The file is not there, or is no JSON.</exception>
        public WebApplicationBuilder AddSettingsFile()
        {
            if (PathIn(builder.Configuration) is not { } file)
                return builder;

            if (!File.Exists(file))
                throw new StartRefusedException($"{Variable} names {file}, and there is no such file.");

            try
            {
                builder.Configuration.AddJsonFile(file, optional: false, reloadOnChange: false);
            }
            catch (InvalidDataException unreadable)
            {
                throw new StartRefusedException($"{Variable} names {file}, which cannot be read as JSON: {unreadable.GetBaseException().Message}");
            }

            return builder;
        }
    }
}
