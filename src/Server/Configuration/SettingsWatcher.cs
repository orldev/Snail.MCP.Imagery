using Microsoft.Extensions.Options;

namespace Snail.Imagery.Server.Configuration;

/// <summary>Takes new clients and neighbours over from the settings file while the server works.</summary>
/// <remarks>
/// The file is looked at rather than subscribed to: an editor that puts a new file in the place of the old one, or a link to
/// it, is seen the same way. A file that cannot be used changes nothing, for one slip in it would lock every client out.
/// </remarks>
internal sealed partial class SettingsWatcher(
    IConfiguration configuration,
    LiveSettings live,
    IValidateOptions<ServerSettings> validation,
    TimeProvider time,
    ILogger<SettingsWatcher> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    private readonly string? _file = SettingsFile.PathIn(configuration);

    private DateTime _takenAt = StampOf(SettingsFile.PathIn(configuration));

    private string? _toldProblem;

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_file is null)
            return;

        using PeriodicTimer timer = new(Pause, time);

        while (await timer.WaitForNextTickAsync(stoppingToken))
            await LookAsync(_file, stoppingToken);
    }

    /// <remarks>A refused file is read again at every look, so one that only became readable is taken too; its problem is told once.</remarks>
    private async Task LookAsync(string file, CancellationToken stoppingToken)
    {
        DateTime writtenAt = StampOf(file);

        if (writtenAt == _takenAt)
            return;

        try
        {
            ServerSettings latest = await ReadAsync(file, stoppingToken);

            live.Take(latest);
            _takenAt = writtenAt;
            _toldProblem = null;
            Taken(logger, string.Join(", ", latest.Clients.Select(client => client.Name)), string.Join(", ", latest.Neighbours.Select(neighbour => neighbour.Name)));
        }
        catch (Exception failure) when (!stoppingToken.IsCancellationRequested)
        {
            if (string.Equals(failure.Message, _toldProblem, StringComparison.Ordinal))
                return;

            _toldProblem = failure.Message;
            Refused(logger, failure.Message);
        }
    }

    private async Task<ServerSettings> ReadAsync(string file, CancellationToken stoppingToken)
    {
        using MemoryStream content = new(await File.ReadAllBytesAsync(file, stoppingToken));
        ServerSettings latest = new();

        new ConfigurationBuilder().AddJsonStream(content).Build().GetSection(ServerSettings.SectionName).Bind(latest);
        ValidateOptionsResult result = validation.Validate(Options.DefaultName, latest);

        if (result.Failed)
            throw new OptionsValidationException(Options.DefaultName, typeof(ServerSettings), result.Failures);

        return latest;
    }

    private static DateTime StampOf(string? file) => file is null ? default : File.GetLastWriteTimeUtc(file);

    [LoggerMessage(Level = LogLevel.Information, Message = "The settings file changed. Clients: {Clients}. Neighbours: {Neighbours}. Other settings wait for the next start.")]
    private static partial void Taken(ILogger logger, string clients, string neighbours);

    [LoggerMessage(Level = LogLevel.Error, Message = "The settings file changed and cannot be used; the clients and neighbours stay as they were, and the server would not start again with it. {Problem}")]
    private static partial void Refused(ILogger logger, string problem);
}
