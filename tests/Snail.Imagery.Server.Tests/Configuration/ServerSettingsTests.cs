using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;

namespace Snail.Imagery.Server.Tests.Configuration;

/// <summary>Settings that cannot work are refused at start, each with the name of what is wrong.</summary>
public sealed class ServerSettingsTests
{
    private static readonly string Hash = new('a', 64);

    [Fact]
    public void Validate_WithOneClient_Accepts() => Assert.True(Validated(Usable()).Succeeded);

    [Fact]
    public void Validate_WithEverythingWrong_NamesEveryProblem()
    {
        ServerSettings settings = new()
        {
            DataFolder = "",
            ProgramsFolder = " ",
            ModelsFolder = "",
            DefaultModel = "sdxl",
            WorkTimeout = TimeSpan.Zero,
            EditingTimeout = TimeSpan.Zero,
            KeptFor = TimeSpan.Zero,
            MostUnfinished = 0,
            SpareBytes = -1,
            Neighbours = [new NeighbourSettings { Models = ["sdxl"] }]
        };

        Assert.Equal(12, Validated(settings).Failures!.Count());
    }

    [Theory]
    [InlineData("folio", "FOLIO", "a", "b", "names a client twice")]
    [InlineData("folio", "keynex", "a", "A", "one key")]
    [InlineData("folio", "", "a", "b", "without a Name")]
    [InlineData("folio", "keynex", "a", "z", "not the SHA-256")]
    public void Validate_WithClientsThatCannotBeToldApart_Refuses(string first, string second, string firstDigit, string secondDigit, string problem)
    {
        ServerSettings settings = new()
        {
            Clients =
            [
                new ClientSettings { Name = first, KeyHash = string.Concat(Enumerable.Repeat(firstDigit, 64)) },
                new ClientSettings { Name = second, KeyHash = string.Concat(Enumerable.Repeat(secondDigit, 64)) }
            ]
        };

        Assert.Contains(problem, Assert.Single(Validated(settings).Failures!), StringComparison.Ordinal);
    }

    private static ServerSettings Usable() => new() { Clients = [new ClientSettings { Name = "folio", KeyHash = Hash }] };

    private static ValidateOptionsResult Validated(ServerSettings settings) => new ServerSettingsValidation().Validate(null, settings);
}
