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
        Assert.Equal((4000L, "r1", 9, true, false), (added.Bytes, added.Revision, added.UsualSteps, added.IsAdded, added.IsInstalled));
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

        Assert.Equal(("z-image", "Z-Image", family.Revision, 50), (added.Name, added.Title, added.Revision, added.UsualSteps));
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
        Assert.Equal("flux2-klein-4b", (await client.Models.AddAsync(new ModelAddition { Repository = ServerFolder.Flux.Repository })).Name);
        Assert.Equal(RefusalTypes.Conflict, (await RefusalOf(client, addition with { Purpose = ModelPurpose.Editing })).Type);
    }

    [Fact]
    public async Task Add_ANameThatIsTaken_PutsTheOwnerBeforeIt()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/Z-Image-Turbo", madeFrom: Turbo), WrittenHub.Whole("b/BiRefNet", madeFrom: Turbo));
        ImageryClient client = server.Client();

        Assert.Equal("a-z-image-turbo", (await client.Models.AddAsync(new ModelAddition { Repository = "a/Z-Image-Turbo" })).Name);
        Assert.Equal("b-birefnet", (await client.Models.AddAsync(new ModelAddition { Repository = "b/BiRefNet" })).Name);
    }

    [Fact]
    public async Task Restart_OfTheServer_KeepsWhatWasAdded()
    {
        await using (HostedServer first = With(WrittenHub.Whole("a/one", madeFrom: "black-forest-labs/FLUX.2-klein-4B")))
            await first.Client().Models.AddAsync(new ModelAddition { Repository = "a/one", Purpose = ModelPurpose.Editing });

        await using HostedServer second = With();
        ImageryModel kept = (await second.Client().Models.FindAsync("one"))!;

        Assert.Equal((ModelPurpose.Editing, 4000L, 4, true), (kept.Purpose, kept.Bytes, kept.UsualSteps, kept.IsAdded));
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

        Assert.Equal(RefusalTypes.License, (await RefusalOf(server.Client(), new ModelAddition { Repository = "a/closed" })).Type);
    }

    /// <summary>The page of mlx-community/flux2-klein-9b-8bit says Apache-2.0, and the weights in it are FLUX.2 klein 9B.</summary>
    [Fact]
    public async Task Add_ACopyOfAClosedModelThatCallsItselfOpen_IsRefused()
    {
        HubModel copy = WrittenHub.Whole("a/klein-9b-8bit", madeFrom: "black-forest-labs/FLUX.2-klein-9B");
        await using HostedServer server = With(copy, WrittenHub.Whole("black-forest-labs/FLUX.2-klein-9B", "other"));

        ImageryRefusal refused = await RefusalOf(server.Client(), new ModelAddition { Repository = copy.Repository, BaseModel = "flux2-klein-4b" });

        Assert.Equal(RefusalTypes.License, refused.Type);
        Assert.Contains("FLUX.2-klein-9B", refused.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_WithFilesForSignedInPeople_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/gated", madeFrom: Turbo) with { IsGated = true });

        Assert.Equal(RefusalTypes.License, (await RefusalOf(server.Client(), new ModelAddition { Repository = "a/gated" })).Type);
    }

    /// <summary>An adapter names the same model it was made from, and has none of its folders.</summary>
    [Fact]
    public async Task Add_AnAdapter_IsRefused()
    {
        HubModel adapter = WrittenHub.Whole("a/lora", madeFrom: Turbo) with { Files = [new HubFile("lora.safetensors", "b1", 1000)] };
        await using HostedServer server = With(adapter);

        ImageryRefusal refused = await RefusalOf(server.Client(), new ModelAddition { Repository = "a/lora" });

        Assert.Equal(RefusalTypes.Arguments, refused.Type);
        Assert.Contains("text_encoder", refused.Error, StringComparison.Ordinal);
    }

    /// <summary>Such a model has every folder it needs: seen live, it took 5.5 GB to download and mflux then ended on its first weight.</summary>
    [Fact]
    public async Task Add_AModelPackedForAnotherProgram_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/packed", madeFrom: Turbo) with { Tags = ["diffusers", "SDNQ"] });

        ImageryRefusal refused = await RefusalOf(server.Client(), new ModelAddition { Repository = "a/packed" });

        Assert.Equal(RefusalTypes.Arguments, refused.Type);
        Assert.Contains("SDNQ", refused.Error, StringComparison.Ordinal);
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

        Assert.Equal(RefusalTypes.Arguments, (await RefusalOf(client, new ModelAddition { Repository = "a/one", Purpose = ModelPurpose.Editing })).Type);
        Assert.Equal(RefusalTypes.Arguments, (await RefusalOf(client, new ModelAddition { Repository = "a/one", Purpose = ModelPurpose.Subject })).Type);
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

        Assert.Equal(RefusalTypes.Arguments, (await RefusalOf(server.Client(), new ModelAddition { Repository = repository })).Type);
        Assert.Empty(hub.Asked);
    }

    [Fact]
    public async Task Add_WithAKeyThatMayOnlyDraw_IsRefused()
    {
        await using HostedServer server = With(WrittenHub.Whole("a/one", madeFrom: Turbo));

        Assert.Equal(RefusalTypes.Forbidden, (await RefusalOf(server.Client(HostedServer.KeynexKey), new ModelAddition { Repository = "a/one" })).Type);
    }

    private static async Task<ImageryRefusal> RefusalOf(ImageryClient client, ModelAddition addition) =>
        (await Assert.ThrowsAsync<ImageryException>(() => client.Models.AddAsync(addition))).Refusal;

    private HostedServer With(params HubModel[] models) => With(new WrittenHub(models));

    private HostedServer With(HubModel model, HeldDrawingEngine engine) => new(_folder, engine) { Hub = new WrittenHub(model), Weights = new HeldWeights(_folder) };

    private HostedServer With(WrittenHub hub) => new(_folder, new HeldDrawingEngine()) { Hub = hub, Weights = new HeldWeights(_folder) };
}
