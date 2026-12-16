using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>The other thing this program does: run as "cut folder", it cuts what the folder says and ends.</summary>
internal static class CuttingProgram
{
    /// <summary>The first argument that makes the program cut instead of serve.</summary>
    public const string Command = "cut";

    /// <summary>The file in <paramref name="folder"/> that says what to cut.</summary>
    public static string TaskIn(string folder) => Path.Combine(folder, "task.json");

    /// <summary>The file in <paramref name="folder"/> that says what was found.</summary>
    public static string SilhouettesIn(string folder) => Path.Combine(folder, "silhouettes.json");

    /// <summary>Cuts and writes the files; the exit code is 0, or 1 with the reason in the error stream.</summary>
    public static int Run(string folder)
    {
        try
        {
            CutoutInstructions task = JsonSerializer.Deserialize(File.ReadAllBytes(TaskIn(folder)), ServerJson.Default.CutoutInstructions)!;
            using SKBitmap? picture = UprightPicture.Read(task.Source);

            if (picture is null)
                return Failed("The picture is damaged: it cannot be decoded to its end.");

            IReadOnlyList<Silhouette> silhouettes = [.. Found(task, picture).Select(found => Written(found, picture, folder))];
            File.WriteAllBytes(SilhouettesIn(folder), JsonSerializer.SerializeToUtf8Bytes(silhouettes, ServerJson.Default.IReadOnlyListSilhouette));

            return 0;
        }
        catch (Exception failure) when (failure is OnnxRuntimeException or IOException or JsonException or InvalidOperationException)
        {
            return Failed(failure.Message);
        }
    }

    private static IEnumerable<FoundThing> Found(CutoutInstructions task, SKBitmap picture) => task.Purpose switch
    {
        ModelPurpose.Subject => SubjectNetwork.Find(task.Networks[0], picture),
        ModelPurpose.Boxes => BoxNetworks.Find(task.Networks[0], task.Networks[1], picture, task.Boxes),
        _ => throw new InvalidOperationException($"A model for {task.Purpose} cuts nothing out.")
    };

    private static Silhouette Written(FoundThing found, SKBitmap picture, string folder)
    {
        using SKBitmap mask = found.Mask;
        using SKBitmap cutout = CleanCutout.Of(picture, mask);

        PngFile.Write(mask, Path.Combine(folder, PictureKind.Mask.NameOf(found.Number)));
        PngFile.Write(cutout, Path.Combine(folder, PictureKind.Original.NameOf(found.Number)));
        Preview.Write(cutout, Path.Combine(folder, PictureKind.Preview.NameOf(found.Number)));

        return new Silhouette(found.Number, Math.Round(found.Coverage, 4), found.Sureness is { } sureness ? Math.Round(sureness, 4) : null);
    }

    private static int Failed(string reason)
    {
        Console.Error.WriteLine(reason);

        return 1;
    }
}
