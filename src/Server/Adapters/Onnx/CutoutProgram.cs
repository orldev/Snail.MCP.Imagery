using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>The other thing this program does: run as "cut folder", it cuts what the folder says and ends.</summary>
internal static class CutoutProgram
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
                return Failed(Refusals.Damaged.Message);

            IReadOnlyList<Silhouette> silhouettes = [.. Found(task, picture).Select(detected => Written(detected, picture, folder))];
            File.WriteAllBytes(SilhouettesIn(folder), JsonSerializer.SerializeToUtf8Bytes(silhouettes, ServerJson.Default.IReadOnlyListSilhouette));

            return 0;
        }
        catch (Exception failure) when (failure is OnnxRuntimeException or IOException or JsonException or InvalidOperationException)
        {
            return Failed(failure.Message);
        }
    }

    private static IEnumerable<DetectedObject> Found(CutoutInstructions task, SKBitmap picture) => task.Purpose switch
    {
        ModelPurpose.Subject => SubjectNetwork.Find(task.Networks[0], picture),
        ModelPurpose.Boxes => BoxNetworks.Find(task.Networks[0], task.Networks[1], picture, task.Boxes),
        _ => throw new InvalidOperationException($"A model for {task.Purpose} cuts nothing out.")
    };

    private static Silhouette Written(DetectedObject detected, SKBitmap picture, string folder)
    {
        using SKBitmap mask = detected.Mask;
        using SKBitmap cutout = CleanCutout.Of(picture, mask);

        PngFile.Write(mask, Path.Combine(folder, PictureKind.Mask.NameOf(detected.Number)));
        PngFile.Write(cutout, Path.Combine(folder, PictureKind.Original.NameOf(detected.Number)));
        Preview.Write(cutout, Path.Combine(folder, PictureKind.Preview.NameOf(detected.Number)));

        return new Silhouette(detected.Number, Math.Round(detected.Coverage, 4), detected.Sureness is { } sureness ? Math.Round(sureness, 4) : null);
    }

    private static int Failed(string reason)
    {
        Console.Error.WriteLine(reason);

        return 1;
    }
}
