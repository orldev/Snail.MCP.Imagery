using Microsoft.Extensions.Options;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Testing;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests;

/// <summary>A folder of its own for one server: its data, and a Hugging Face cache with or without the weights.</summary>
internal sealed class ServerFolder : IDisposable
{
    public ServerFolder(bool hasModel = true)
    {
        Directory.CreateDirectory(Models);

        if (hasModel)
            InstallModel(Flux);
    }

    /// <summary>The model the server draws with when a request names none.</summary>
    public static KnownModel Flux { get; } = BuiltInModels.Find("flux2-klein-4b")!;

    /// <summary>The other one, which no test finds installed.</summary>
    public static KnownModel ZImage { get; } = BuiltInModels.Find("z-image-turbo")!;

    /// <summary>The model that draws from photos, with an adapter from a repository of its own.</summary>
    public static KnownModel Qwen { get; } = BuiltInModels.Find("qwen-image-edit-2511")!;

    /// <summary>A model that finds the subject of a picture.</summary>
    public static KnownModel BiRefNet { get; } = BuiltInModels.Find("birefnet-lite")!;

    /// <summary>The model that finds things in boxes.</summary>
    public static KnownModel Sam { get; } = BuiltInModels.Find("sam-vit-b")!;

    /// <summary>The model that makes pictures larger.</summary>
    public static KnownModel SeedVr { get; } = BuiltInModels.Find("seedvr2-3b")!;

    /// <summary>The model that turns pictures and words into vectors.</summary>
    public static KnownModel SigLip { get; } = BuiltInModels.Find("siglip2-base-224")!;

    public string Root { get; } = TestFolder.Create();

    public string Data => Path.Combine(Root, "data");

    public string Models => Path.Combine(Root, "hub");

    public string Programs => Path.Combine(Root, "mflux", "bin");

    /// <summary>The folder of a model in the cache.</summary>
    public string FolderOf(KnownModel model) => Path.Combine(Models, $"models--{model.Repository.Replace("/", "--", StringComparison.Ordinal)}");

    /// <summary>The file that holds the weights of a model, shared by the cache.</summary>
    public string WeightsOf(KnownModel model) => Path.Combine(Models, "blobs", model.Name);

    /// <summary>Lays the weights out the way the real cache does: a snapshot of links into a store shared by the models.</summary>
    /// <remarks>The file has the size of the real weights and takes no room: nothing is ever written into it.</remarks>
    public void InstallModel(KnownModel model, long? bytes = null)
    {
        string named = model.Files.FirstOrDefault(file => !file.EndsWith("/*", StringComparison.Ordinal)) ?? "transformer/model.safetensors";
        string link = Path.Combine(FolderOf(model), "snapshots", model.Revision, named);
        string blob = Path.Combine(FolderOf(model), "blobs", "w1");

        Directory.CreateDirectory(Path.Combine(Models, "blobs"));
        Directory.CreateDirectory(Path.GetDirectoryName(blob)!);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);

        using (FileStream weights = File.Create(WeightsOf(model)))
            weights.SetLength(bytes ?? model.Bytes);

        File.CreateSymbolicLink(blob, WeightsOf(model));
        File.CreateSymbolicLink(link, blob);
    }

    /// <summary>Lays the adapter of a model out beside it, as a file of that size that takes no room.</summary>
    public void InstallAdapter(KnownModel model, long bytes)
    {
        string file = new ModelStorage(Options.Create(new ServerSettings { ModelsFolder = Models })).AdapterOf(model)!;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using FileStream adapter = File.Create(file);

        adapter.SetLength(bytes);
    }

    /// <summary>Puts the tiny networks of tests/Networks in the place of a model that runs in ONNX Runtime.</summary>
    public void InstallNetworks(KnownModel model)
    {
        string[] networks = model.Purpose switch
        {
            ModelPurpose.Subject => ["subject"],
            ModelPurpose.Embedding => ["embedding"],
            _ => ["looking", "outlining"]
        };

        string snapshot = Path.Combine(FolderOf(model), "snapshots", model.Revision);

        foreach ((string file, string network) in model.Files.Zip(networks))
            StandInNetwork.Write(network, Path.Combine(snapshot, file), model.Bytes);

        if (model.Purpose != ModelPurpose.Embedding)
            return;

        StandInNetwork.Copy("reading.onnx", Path.Combine(snapshot, model.Files[1]));
        StandInNetwork.Copy("pieces.model", Path.Combine(snapshot, model.Files[2]));
    }

    /// <summary>Deletes a model the way hf does.</summary>
    public void RemoveModel(KnownModel model)
    {
        Directory.Delete(FolderOf(model), recursive: true);
        File.Delete(WeightsOf(model));
    }

    /// <summary>Puts a script in the place of a program.</summary>
    public void WriteProgram(string name, string script)
    {
        string program = Path.Combine(Directory.CreateDirectory(Programs).FullName, name);

        File.WriteAllText(program, $"#!/bin/sh\n{script}\n");
        File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public static void WritePicture(string file, int width, int height)
    {
        using SKBitmap bitmap = new(width, height);
        bitmap.Erase(SKColors.Olive);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(file);

        data.SaveTo(stream);
    }

    /// <summary>A grey picture with a dark rectangle in every part of <paramref name="things"/>.</summary>
    public string WriteScene(string name, int width, int height, params SKRectI[] things) =>
        Scene.Write(Path.Combine(Root, name), width, height, things);

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
