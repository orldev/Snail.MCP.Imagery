using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>Models somebody puts on the list of a running server, and those that may not stand there.</summary>
public sealed class AdditionTests : IDisposable
{
    private const string Turbo = "Tongyi-MAI/Z-Image-Turbo";

    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Add_AModelMadeFromAKnownOne_LetsItBeInstalledAndDrawWith()
    {
        HeldDrawingEngine engine = new();
        KnownModel? drawn = null;
        await using HostedServer server = With(WrittenHub.Whole("Someone/My-Z-Image", madeFrom: Turbo), engine);
        engine.Instead = told =>
        {
            drawn = told.Model;

            return null!;
        };
        ImageryClient client = server.Client();

        ImageryModel added = await client.Models.AddAsync(new ModelAddition { Repository = "someone/my-z-image" });
        ImageryModel installed = await client.Models.InstallAsync(added.Name);
        DrawingReport report = await client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon", Model = added.Name });

        Assert.Equal(("my-z-image", "My-Z-Image", ModelPurpose.Drawing, "Apache-2.0"), (added.Name, added.Title, added.Purpose, added.License));
        Assert.Equal((4000L, "r1", 9, true, false), (added.Bytes, added.Revision, added.DefaultSteps, added.IsAdded, added.IsInstalled));
        Assert.True(installed.IsInstalled);
        Assert.Equal((DrawingState.Drawn, "my-z-image", 9), (report.State, report.Model, report.Steps));
        Assert.Equal(("Someone/My-Z-Image", "z-image-turbo"), (drawn!.Repository, drawn.Family));
    }

    /// <summary>mflux holds its own models to one revision and finds no other on the disk.</summary>
    [Fact]
    public async Task Add_AFamilyItself_TakesTheRevisionOfMflux()
    {
        ModelFamily family = ModelFamilies.Find("z-image")!;
        WrittenHub hub = new(WrittenHub.Whole(family.Repository, revision: "newer"), WrittenHub.Whole(family.Repository, revision: family.Revision));
        await using HostedServer server = With(hub);

        ImageryModel added = await server.Client().Models.AddAsync(new ModelAddition { Repository = family.Repository });

        Assert.Equal(("z-image", "Z-Image", family.Revision, 50), (added.Name, added.Title, added.Revision, added.DefaultSteps));
        Assert.Equal([(family.Repository, null), (family.Repository, family.Revision)], hub.Asked);
    }

    [Fact]
    public async Task Add_Twice_FindsTheFirst()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));
        ImageryClient client = server.Client();
        ModelAddition addition = new() { Repository = "a/one" };

        ImageryModel[] added = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.Models.AddAsync(addition)));

        Assert.All(added, model => Assert.Equal("one", model.Name));
        Assert.Single(await client.Models.GetAllAsync(), model => model.IsAdded);
    }

    [Fact]
    public async Task Add_TheRepositoryOfABuiltInModel_FindsThatModel()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));

        Assert.Equal("flux2-klein-4b", (await server.Client().Models.AddAsync(new ModelAddition { Repository = ServerFolder.Flux.Repository })).Name);
    }

    [Fact]
    public async Task Add_AgainForAnotherPurpose_IsRefusedAsAConflict()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));
        ImageryClient client = server.Client();
        ModelAddition addition = new() { Repository = "a/one" };
        await client.Models.AddAsync(addition);

        Assert.Equal(ErrorTypes.Conflict, (await RefusalOf(client, addition with { Purpose = ModelPurpose.Editing })).Type);
    }

    [Fact]
    public async Task Add_ANameThatIsTaken_PutsTheOwnerBeforeIt()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/Z-Image-Turbo", madeFrom: Turbo), WrittenHub.Whole("b/BiRefNet", madeFrom: Turbo));
        ImageryClient client = server.Client();

        Assert.Equal("a-z-image-turbo", (await client.Models.AddAsync(new ModelAddition { Repository = "a/Z-Image-Turbo" })).Name);
        Assert.Equal("b-birefnet", (await client.Models.AddAsync(new ModelAddition { Repository = "b/BiRefNet" })).Name);
    }

    /// <summary>The address of the weights of no model is /models/unlisted: a model of that name could never be asked for.</summary>
    [Fact]
    public async Task Add_ARepositoryNamedLikeTheUnlistedWeights_PutsTheOwnerBeforeIt()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/unlisted", madeFrom: Turbo));

        Assert.Equal("a-unlisted", (await server.Client().Models.AddAsync(new ModelAddition { Repository = "a/unlisted" })).Name);
    }

    [Fact]
    public async Task Restart_OfTheServer_KeepsWhatWasAdded()
    {
        await using (HostedServer first = With(WrittenHub.Whole("a/one", madeFrom: "black-forest-labs/FLUX.2-klein-4B")))
            await first.Client().Models.AddAsync(new ModelAddition { Repository = "a/one", Purpose = ModelPurpose.Editing });

        await using HostedServer second = With();
        ImageryModel kept = (await second.Client().Models.FindAsync("one"))!;

        Assert.Equal((ModelPurpose.Editing, 4000L, 4, true), (kept.Purpose, kept.Bytes, kept.DefaultSteps, kept.IsAdded));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryRemove_AnAddedModel_TakesItOffTheList(bool isInstalled)
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));
        ImageryClient client = server.Client();
        await client.Models.AddAsync(new ModelAddition { Repository = "a/one" });

        if (isInstalled)
            await client.Models.InstallAsync("one");

        Assert.True(await client.Models.TryRemoveAsync("one"));
        Assert.Null(await client.Models.FindAsync("one"));
        Assert.False(await client.Models.TryRemoveAsync("one"));
        Assert.Equal("one", (await client.Models.AddAsync(new ModelAddition { Repository = "a/one" })).Name);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("cc-by-nc-4.0")]
    [InlineData(null)]
    public async Task Add_UnderALicenseThatIsNotOpen_IsRefused(string? license)
    {
        await using HostedServer server = With(WrittenHub.Whole("a/closed", license, madeFrom: Turbo));

        Assert.Equal(ErrorTypes.License, (await RefusalOf(server.Client(), new ModelAddition { Repository = "a/closed" })).Type);
    }

    /// <summary>The page of mlx-community/flux2-klein-9b-8bit says Apache-2.0, and the weights in it are FLUX.2 klein 9B.</summary>
    [Fact]
    public async Task Add_ACopyOfAClosedModelThatCallsItselfOpen_IsRefused()
    {
        HubModel copy = WrittenHub.Whole("a/klein-9b-8bit", madeFrom: "black-forest-labs/FLUX.2-klein-9B");
        await using HostedServer server = With(copy, WrittenHub.Whole("black-forest-labs/FLUX.2-klein-9B", "other"));

        ImageryError refused = await RefusalOf(server.Client(), new ModelAddition { Repository = copy.Repository, BaseModel = "flux2-klein-4b" });

        Assert.Equal(ErrorTypes.License, refused.Type);
        Assert.Contains("FLUX.2-klein-9B", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_WithFilesForSignedInPeople_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/gated", madeFrom: Turbo) with { IsGated = true });

        Assert.Equal(ErrorTypes.License, (await RefusalOf(server.Client(), new ModelAddition { Repository = "a/gated" })).Type);
    }

    /// <summary>An adapter names the same model it was made from, and has none of its folders.</summary>
    [Fact]
    public async Task Add_AnAdapter_IsRefused()
    {
        HubModel adapter = WrittenHub.Whole("a/lora", madeFrom: Turbo) with { Files = [new HubFile("lora.safetensors", "b1", 1000)] };
        await using HostedServer server = With(adapter);

        ImageryError refused = await RefusalOf(server.Client(), new ModelAddition { Repository = "a/lora" });

        Assert.Equal(ErrorTypes.Arguments, refused.Type);
        Assert.Contains("text_encoder", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Such a model has every folder it needs: seen live, it took 5.5 GB to download and mflux then ended on its first weight.</summary>
    [Fact]
    public async Task Add_AModelPackedForAnotherProgram_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/packed", madeFrom: Turbo) with { Tags = ["diffusers", "SDNQ"] });

        ImageryError refused = await RefusalOf(server.Client(), new ModelAddition { Repository = "a/packed" });

        Assert.Equal(ErrorTypes.Arguments, refused.Type);
        Assert.Contains("SDNQ", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_OfAnUnknownFamily_NamesThoseThereAre()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/strange"));
        ImageryClient client = server.Client();
        ModelAddition addition = new() { Repository = "a/strange" };

        Assert.Contains("z-image-turbo", (await RefusalOf(client, addition)).Hint, StringComparison.Ordinal);
        Assert.Contains("z-image-turbo", (await RefusalOf(client, addition with { BaseModel = "sdxl" })).Hint, StringComparison.Ordinal);
        Assert.Equal("strange", (await client.Models.AddAsync(addition with { BaseModel = "Z-Image-Turbo" })).Name);
    }

    [Fact]
    public async Task Add_ForWhatTheModelDoesNot_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));
        ImageryClient client = server.Client();

        Assert.Equal(ErrorTypes.Arguments, (await RefusalOf(client, new ModelAddition { Repository = "a/one", Purpose = ModelPurpose.Editing })).Type);
        Assert.Equal(ErrorTypes.Arguments, (await RefusalOf(client, new ModelAddition { Repository = "a/one", Purpose = ModelPurpose.Subject })).Type);
    }

    /// <summary>The name becomes a folder of the cache and part of an address.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("z-image")]
    [InlineData("../../etc/passwd")]
    [InlineData("a/..")]
    [InlineData("a/b/c")]
    [InlineData("a/b?x=1")]
    [InlineData("a/b\n")]
    [InlineData("--yes/b")]
    public async Task Add_WhatIsNoRepository_IsRefusedWithoutAsking(string repository)
    {
        WrittenHub hub = new();
        await using HostedServer server = With(hub);

        Assert.Equal(ErrorTypes.Arguments, (await RefusalOf(server.Client(), new ModelAddition { Repository = repository })).Type);
        Assert.Empty(hub.Asked);
    }

    [Fact]
    public async Task Add_WithAKeyThatMayOnlyDraw_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));

        Assert.Equal(ErrorTypes.Forbidden, (await RefusalOf(server.Client(HostedServer.KeynexKey), new ModelAddition { Repository = "a/one" })).Type);
    }

    /// <summary>A newer server brought a model of the same name: the line of the added one goes, and its repository can be added anew.</summary>
    [Fact]
    public async Task Add_ARepositoryWhoseNameABuiltInModelTook_AddsItAnew()
    {
        WriteAdded(new AddedModel(ServerFolder.Flux.Name, "z-image-turbo", "someone/one", "r1", "Apache-2.0", ModelPurpose.Drawing, 4000));
        await using HostedServer server = With(WrittenHub.Whole("someone/one", madeFrom: Turbo));

        ImageryModel added = await server.Client().Models.AddAsync(new ModelAddition { Repository = "someone/one" });

        Assert.Equal("one", added.Name);
    }

    /// <summary>A model of a family this server no longer knows keeps its line for one that does, and its repository is refused, not failed.</summary>
    [Fact]
    public async Task Add_ARepositoryKeptForAnUnknownFamily_IsRefusedAsAConflict()
    {
        WriteAdded(new AddedModel("one", "gone", "someone/one", "r1", "Apache-2.0", ModelPurpose.Drawing, 4000));
        await using HostedServer server = With(WrittenHub.Whole("someone/one", madeFrom: Turbo));

        Assert.Equal(ErrorTypes.Conflict, (await RefusalOf(server.Client(), new ModelAddition { Repository = "someone/one" })).Type);
    }

    private void WriteAdded(AddedModel model)
    {
        using Database database = new(Options.Create(new ServerSettings { DataFolder = _folder.Data }));

        new AddedModelStore(database).Add(model);
    }

    private static async Task<ImageryError> RefusalOf(ImageryClient client, ModelAddition addition) =>
        (await Assert.ThrowsAsync<ImageryException>(() => client.Models.AddAsync(addition))).Error;

    private HostedServer With(params HubModel[] models) => With(new WrittenHub(models));

    private HostedServer With(HubModel model, HeldDrawingEngine engine) => new(_folder, engine) { Hub = new WrittenHub(model), Weights = new HeldWeights(_folder) };

    private HostedServer With(WrittenHub hub) => new(_folder, new HeldDrawingEngine()) { Hub = hub, Weights = new HeldWeights(_folder) };
}
