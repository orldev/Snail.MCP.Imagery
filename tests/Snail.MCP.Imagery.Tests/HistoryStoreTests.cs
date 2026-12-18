using Microsoft.Extensions.Logging.Abstractions;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Tests;

/// <summary>The history on the disk: what comes back of it, in which order, and what a spoiled file does to the rest.</summary>
public sealed class HistoryStoreTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly HistorySearch Everything = new([], null, DateTimeOffset.MinValue, DateTimeOffset.MaxValue, 100);

    private readonly string _root = TestFolder.Create();

    private string Folder => Path.Combine(_root, "history");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Find_WhatWasAdded_GivesAllOfIt()
    {
        HistoryEntry entry = Made("a lemon", Noon) with { Revision = "r1", Engine = "mflux 1", Photos = 2, Pictures = [new DrawnPicture(1, 7, 640, 480, 12)] };

        await Store().AddAsync(entry, CancellationToken.None);
        HistoryEntry found = Store().Find(entry.Id)!.Entry;

        Assert.Equal(entry.Pictures, found.Pictures);
        Assert.Equal(WithoutLists(entry), WithoutLists(found));
        Assert.Null(Store().Find(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task Search_AmongMany_GivesTheNewestFirst()
    {
        foreach (int hour in Enumerable.Range(0, 5).Reverse())
            await Store().AddAsync(Made($"lemon {hour}", Noon.AddHours(hour)), CancellationToken.None);

        Assert.Equal(["lemon 4", "lemon 3"], Found(Everything with { Most = 2 }));
        Assert.Equal(["lemon 2", "lemon 1"], Found(Everything with { Since = Noon.AddHours(1), Until = Noon.AddHours(3) }));
    }

    [Theory]
    [InlineData("ЛИМОН стол", 1)]
    [InlineData("лимон стул", 0)]
    [InlineData("%", 0)]
    public async Task Search_ByWords_WantsEachInAnyCase(string words, int count)
    {
        await Store().AddAsync(Made("Жёлтый лимон на столе", Noon), CancellationToken.None);

        Assert.Equal(count, Found(Everything with { Words = words.Split(' ') }).Count);
    }

    [Fact]
    public async Task AddSourcesAndFile_ToKnownWork_AreFoundByTheNamesOfTheirFiles()
    {
        await KnownWorkAsync();

        Assert.Equal(["a lemon"], Found(Everything with { Words = ["kitchen", "yellow", "LEMON"], Kind = WorkKind.Editing }));
    }

    [Fact]
    public async Task AddSourcesAndFile_ToKnownWork_AreNotFoundByTheirFolders()
    {
        await KnownWorkAsync();

        Assert.Empty(Found(Everything with { Words = ["photos"] }));
    }

    [Fact]
    public async Task Search_OfAnotherKind_LeavesTheWorkOut()
    {
        await KnownWorkAsync();

        Assert.Empty(Found(Everything with { Kind = WorkKind.Drawing }));
    }

    /// <summary>A file is made when its work ends: a search for what made it before then finds nothing.</summary>
    [Fact]
    public async Task FindMaker_OfASavedFile_IsItsWorkFromTheMomentItEnded()
    {
        (HistoryEntry entry, _, WorkFile saved) = await KnownWorkAsync();

        Assert.Equal(entry.Id, Maker(saved.Hash, Noon.AddTicks(1))?.Entry.Id);
        Assert.Null(Maker(saved.Hash, Noon));
    }

    [Fact]
    public async Task FindMaker_OfAPictureAWorkBeganWith_IsNone()
    {
        (_, WorkFile source, _) = await KnownWorkAsync();

        Assert.Null(Maker(source.Hash, DateTimeOffset.MaxValue));
    }

    /// <summary>An editing that ended at noon, of a photo of a kitchen, saved as a yellow picture.</summary>
    private async Task<(HistoryEntry Entry, WorkFile Source, WorkFile Saved)> KnownWorkAsync()
    {
        HistoryEntry entry = Made("a lemon", Noon) with { Kind = WorkKind.Editing };
        WorkFile source = WorkFile.Of(1, "/photos/Kitchen.jpg", [1]);
        WorkFile saved = WorkFile.Of(1, "/pictures/yellow.png", [2]);
        await Store().AddAsync(entry, CancellationToken.None);

        Store().AddSources(entry.Id, [source]);
        Store().AddFile(entry.Id, saved);

        return (entry, source, saved);
    }

    /// <summary>The store of the history could not write the entry: its files have nowhere to go, and nobody is told of it twice.</summary>
    [Fact]
    public void AddFile_ToUnknownWork_LeavesNoTrace()
    {
        Store().AddFile(Guid.CreateVersion7(), WorkFile.Of(1, "/pictures/yellow.png", [2]));

        Assert.Empty(Found(Everything));
    }

    /// <summary>The picture is saved by then: a history that takes no more must not turn it into a failure.</summary>
    [Fact]
    public async Task AddFile_WhenTheFolderTakesNothing_KeepsWhatWasThere()
    {
        HistoryEntry entry = Made("a lemon", Noon);
        await Store().AddAsync(entry, CancellationToken.None);
        File.SetUnixFileMode(Folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Store().AddFile(entry.Id, WorkFile.Of(1, "/pictures/yellow.png", [2]));

        File.SetUnixFileMode(Folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Assert.Empty(Store().Find(entry.Id)!.Files);
    }

    /// <summary>As the first version wrote it, with no kind and no files.</summary>
    [Theory]
    [InlineData(0, WorkKind.Drawing)]
    [InlineData(2, WorkKind.Editing)]
    public async Task Find_AFileOfTheFirstVersion_ReadsIt(int photos, WorkKind kind)
    {
        Guid id = Guid.CreateVersion7();
        Directory.CreateDirectory(Folder);
        await File.WriteAllTextAsync(
            Path.Combine(Folder, $"{id:N}.json"),
            $$"""
            {"id":"{{id}}","prompt":"a quince","model":"m","revision":"r1","engine":null,"steps":4,"photos":{{photos}},"endedAt":"2026-12-17T10:00:00+00:00",
             "pictures":[{"number":1,"seed":7,"width":640,"height":480,"bytes":12}]}
            """);

        PastWork work = Store().Find(id)!;

        Assert.Equal((kind, "a quince", 7), (work.Entry.Kind, work.Entry.Prompt, work.Entry.Pictures[0].Seed));
        Assert.Empty(work.Files);
    }

    /// <summary>The order is that of the asking and not of the writing: a long work ends after a short one that was asked for later.</summary>
    [Fact]
    public async Task Add_PastTheMost_DeletesTheOldest()
    {
        HistoryStore small = new(Folder, NullLogger<HistoryStore>.Instance, most: 3);

        foreach (int hour in new[] { 2, 0, 4, 1, 3 })
            await small.AddAsync(Made($"lemon {hour}", Noon.AddHours(hour)), CancellationToken.None);

        Assert.Equal(["lemon 4", "lemon 3", "lemon 2"], Found(Everything));
    }

    /// <summary>Every window of the agent trims the same folder.</summary>
    [Fact]
    public async Task Add_PastTheMostFromManyAtOnce_LeavesTheMost()
    {
        await Parallel.ForEachAsync(Enumerable.Range(0, 200), async (number, token) =>
            await new HistoryStore(Folder, NullLogger<HistoryStore>.Instance, most: 5).AddAsync(Made($"lemon {number}", Noon.AddMinutes(number)), token));

        Assert.Equal(["lemon 199", "lemon 198", "lemon 197", "lemon 196", "lemon 195"], Found(Everything));
    }

    /// <summary>A disk that was full, or somebody's editor: one bad file must not take the whole history with it.</summary>
    [Fact]
    public async Task Search_WithASpoiledFile_PassesItOver()
    {
        await Store().AddAsync(Made("a lemon", Noon), CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(Folder, $"{Guid.CreateVersion7():N}.json"), "{\"prompt\":");
        await File.WriteAllTextAsync(Path.Combine(Folder, $"{Guid.CreateVersion7():N}.json"), "null");
        await File.WriteAllTextAsync(Path.Combine(Folder, $"{Guid.CreateVersion7():N}.json.draft"), "half");

        Assert.Equal(["a lemon"], Found(Everything));
    }

    /// <summary>Every window of the agent has a server of its own, and all of them write here.</summary>
    [Fact]
    public async Task Add_FromManyAtOnce_KeepsEach()
    {
        await Parallel.ForEachAsync(Enumerable.Range(0, 200), async (number, token) => await Store().AddAsync(Made($"lemon {number}", Noon), token));

        Assert.Equal(200, Store().Search(Everything with { Most = 1000 }, CancellationToken.None).Count);
    }

    [Fact]
    public void Search_BeforeAnythingWasDrawn_IsEmpty() => Assert.Empty(Found(Everything));

    /// <summary>Two lists are equal only when they are one, so they are compared apart.</summary>
    private static HistoryEntry WithoutLists(HistoryEntry entry) => entry with { Pictures = [], Boxes = [], Silhouettes = [] };

    private static HistoryEntry Made(string prompt, DateTimeOffset endedAt) =>
        new() { Id = Guid.CreateVersion7(endedAt), Prompt = prompt, Model = "m", Steps = 4, EndedAt = endedAt };

    private IReadOnlyList<string?> Found(HistorySearch search) => [.. Store().Search(search, CancellationToken.None).Select(work => work.Entry.Prompt)];

    private PastWork? Maker(string hash, DateTimeOffset before) => Store().FindMaker(hash, before, CancellationToken.None);

    private HistoryStore Store() => new(Folder, NullLogger<HistoryStore>.Instance);
}
