using Snail.Imagery.Server.Adapters.Mflux;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>The models as a client sees them, read from a cache laid out like the real one.</summary>
public sealed class ModelTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task GetModels_OfAServerWithNoneAdded_NamesEveryBuiltInModel()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        IReadOnlyList<ImageryModel> models = await server.Client().Models.GetAllAsync();

        (string, ModelPurpose, bool, bool)[] known =
        [
            ("flux2-klein-4b", ModelPurpose.Drawing, true, true),
            ("z-image-turbo", ModelPurpose.Drawing, false, false),
            ("qwen-image-edit-2511", ModelPurpose.Editing, false, true),
            ("birefnet", ModelPurpose.Subject, false, true),
            ("birefnet-lite", ModelPurpose.Subject, false, false),
            ("sam-vit-b", ModelPurpose.Boxes, false, true),
            ("seedvr2-3b", ModelPurpose.Enlarging, false, true),
            ("siglip2-base-224", ModelPurpose.Embedding, false, true)
        ];

        Assert.Equal(known, models.Select(model => (model.Name, model.Purpose, model.IsInstalled, model.IsDefault)));
        Assert.All(models, model => Assert.True(model.Bytes > 100_000_000 && model.Installation is null && model.LastUsedAt is null));
        Assert.All(models, model => Assert.Equal(model.Purpose is ModelPurpose.Drawing or ModelPurpose.Editing, model.DefaultSteps is not null));
    }

    /// <summary>The catalog and the programs of mflux are kept apart: a model added to one alone would fail when it is drawn with.</summary>
    [Fact]
    public void Catalog_OfModelsThatDraw_HasAProgramForEach()
    {
        IEnumerable<KnownModel> drawing = BuiltInModels.All.Where(model => model.UsualSteps is not null);

        Assert.All(drawing, model => Assert.NotNull(MfluxPresets.Of(model)));
    }

    /// <summary>The same for a family somebody may add a model of, and for each thing it can be used for.</summary>
    [Fact]
    public void Families_InEveryUseOfTheirs_HaveAProgram()
    {
        foreach (ModelFamily family in ModelFamilies.All)
        {
            foreach (ModelPurpose purpose in family.Purposes)
            {
                KnownModel itself = new AddedModel(family.Name, family.Name, family.Repository, family.Revision, "MIT", purpose, 1).Known()!;
                KnownModel another = new AddedModel("another", family.Name, "a/another", "r", "MIT", purpose, 1).Known()!;

                Assert.NotNull(MfluxPresets.Of(itself));
                Assert.Equal(MfluxPresets.Of(itself), MfluxPresets.Of(another));
            }
        }
    }

    [Fact]
    public async Task FindModel_WithAWeightMissing_IsNotInstalled()
    {
        File.Delete(_folder.WeightsOf(ServerFolder.Flux));
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        Assert.False((await FluxAsync(server)).IsInstalled);
    }

    /// <summary>The files that did arrive are whole, so only their size tells that some are missing.</summary>
    [Fact]
    public async Task FindModel_WhoseDownloadStoppedInTheMiddle_IsNotInstalled()
    {
        _folder.InstallModel(ServerFolder.ZImage, ServerFolder.ZImage.Bytes - 1);
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        Assert.False((await server.Client().Models.FindAsync("z-image-turbo"))!.IsInstalled);
    }

    /// <summary>Its own weights are whole: without the file that makes eight steps enough it would draw mud.</summary>
    [Fact]
    public async Task FindModel_WithoutItsAdapter_IsNotInstalled()
    {
        long own = ServerFolder.Qwen.Bytes - 849_608_296;
        _folder.InstallModel(ServerFolder.Qwen, own);
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        Assert.False((await server.Client().Models.FindAsync(ServerFolder.Qwen.Name))!.IsInstalled);

        _folder.InstallAdapter(ServerFolder.Qwen, 849_608_296);

        Assert.True((await server.Client().Models.FindAsync(ServerFolder.Qwen.Name))!.IsInstalled);
    }

    [Fact]
    public async Task FindModel_Unknown_IsNull()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        Assert.Null(await server.Client().Models.FindAsync("sdxl"));
    }

    [Fact]
    public async Task FindModel_AfterDrawings_NamesWhoUsedIt()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient folio = server.Client();
        DrawingReport drawn = await folio.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });
        await server.Client(HostedServer.KeynexKey).Drawings.DrawAsync(new DrawingRequest { Prompt = "a car" });
        await folio.Drawings.TryRemoveAsync(drawn.Id);

        ImageryModel model = await FluxAsync(server);

        Assert.Equal(["folio", "keynex"], model.UsedBy.Order(StringComparer.Ordinal));
        Assert.NotNull(model.LastUsedAt);
    }

    [Fact]
    public async Task FindModel_WithNeighbours_NamesThoseThatRunIt()
    {
        await using HostedServer server = new(
            _folder,
            new HeldDrawingEngine(),
            ("Imagery:Neighbours:0:Name", "Cookbook"),
            ("Imagery:Neighbours:0:Models:0", "flux2-klein-4b"),
            ("Imagery:Neighbours:1:Name", "Another"),
            ("Imagery:Neighbours:1:Models:0", "z-image-turbo"));

        Assert.Equal(["Cookbook"], (await FluxAsync(server)).SharedWith);
    }

    private static async Task<ImageryModel> FluxAsync(HostedServer server) => (await server.Client().Models.FindAsync("flux2-klein-4b"))!;
}
