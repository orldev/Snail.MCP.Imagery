using System.Net;
using System.Text;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>The answers of huggingface.co as they were on 17 December 2026, shortened, and those that are none.</summary>
public sealed class HuggingFaceApiTests
{
    private const string ZImage =
        """
        {"id":"Tongyi-MAI/Z-Image","sha":"04cc4abb","gated":false,"tags":["diffusers","safetensors"],"cardData":{"license":"apache-2.0","language":["en"]},
         "siblings":[{"rfilename":"README.md","size":12,"blobId":"a1"},{"rfilename":"vae/model.safetensors","size":167666902,"blobId":"b2","lfs":{"sha256":"c3","size":167666902,"pointerSize":134}}]}
        """;

    [Fact]
    public async Task Find_AModel_ReadsWhatThePageSays()
    {
        (HubModel? model, ImageryRefusal? refusal) = await AskAsync(HttpStatusCode.OK, ZImage);

        Assert.Null(refusal);
        Assert.Equal(("Tongyi-MAI/Z-Image", "04cc4abb", "apache-2.0", false), (model!.Repository, model.Revision, model.License, model.IsGated));
        Assert.Equal(new HubFile("vae/model.safetensors", "b2", 167_666_902), model.Files[1]);
        Assert.Equal(["diffusers", "safetensors"], model.Tags);
        Assert.Empty(model.BaseModels);
    }

    [Theory]
    [InlineData("""{"license":"mit","base_model":"x/y"}""", "\"auto\"", "mit", true, 1)]
    [InlineData("""{"license":["mit"],"base_model":["x/y","x/z"]}""", "false", "mit", false, 2)]
    [InlineData("""{"license":["mit","other"],"base_model":null}""", "false", null, false, 0)]
    [InlineData("null", "\"manual\"", null, true, 0)]
    public async Task Find_WithAPageWrittenByHand_ReadsItAnyWay(string card, string gated, string? license, bool isGated, int madeFrom)
    {
        (HubModel? model, _) = await AskAsync(HttpStatusCode.OK, $$"""{"id":"a/b","sha":"r","gated":{{gated}},"cardData":{{card}},"siblings":[]}""");

        Assert.Equal((license, isGated, madeFrom), (model!.License, model.IsGated, model.BaseModels.Count));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "", RefusalTypes.NotFound)]
    [InlineData(HttpStatusCode.NotFound, "", RefusalTypes.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests, "", RefusalTypes.Engine)]
    [InlineData(HttpStatusCode.OK, "<html>", RefusalTypes.Engine)]
    [InlineData(HttpStatusCode.OK, "[]", RefusalTypes.Engine)]
    [InlineData(HttpStatusCode.OK, """{"id":"a/b"}""", RefusalTypes.Engine)]
    [InlineData(HttpStatusCode.OK, """{"id":"a/b","sha":"r","siblings":[{"rfilename":"x"}]}""", RefusalTypes.Engine)]
    public async Task Find_WhenTheAnswerIsNoModel_SaysSo(HttpStatusCode status, string body, string type)
    {
        (HubModel? model, ImageryRefusal? refusal) = await AskAsync(status, body);

        Assert.Null(model);
        Assert.Equal(type, refusal!.Type);
    }

    [Fact]
    public async Task Find_WithoutANetwork_SaysSo()
    {
        using HttpClient http = new(new Answering(() => throw new HttpRequestException("no route"))) { BaseAddress = HuggingFaceApi.Address };

        (_, ImageryRefusal? refusal) = await new HuggingFaceApi(http).FindAsync("a/b", null, CancellationToken.None);

        Assert.Contains("no route", refusal!.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Find_ARevision_AsksForIt()
    {
        Answering hub = new(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ZImage) });
        using HttpClient http = new(hub) { BaseAddress = HuggingFaceApi.Address };
        HuggingFaceApi api = new(http);

        await api.FindAsync("a/b", null, CancellationToken.None);
        await api.FindAsync("a/b", "r1", CancellationToken.None);

        Assert.Equal(["https://huggingface.co/api/models/a/b?blobs=true", "https://huggingface.co/api/models/a/b/revision/r1?blobs=true"], hub.Asked);
    }

    private static async Task<(HubModel? Model, ImageryRefusal? Refusal)> AskAsync(HttpStatusCode status, string body)
    {
        using HttpClient http = new(new Answering(() => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") })) { BaseAddress = HuggingFaceApi.Address };

        return await new HuggingFaceApi(http).FindAsync("a/b", null, CancellationToken.None);
    }

    private sealed class Answering(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.ToString());

            return Task.FromResult(answer());
        }
    }
}
