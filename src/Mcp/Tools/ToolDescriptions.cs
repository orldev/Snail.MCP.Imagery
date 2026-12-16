namespace Snail.MCP.Imagery.Tools;

/// <summary>What a model reads about the tools: instructions it acts on, changed with care, apart from the words a person reads.</summary>
/// <remarks>Attributes take constants, so every description is static and a guard test can hold its words to the code.</remarks>
internal static class ToolDescriptions
{
    public const string Generate =
        """
        Draw pictures from words on the Imagery server and save them as PNG files on this machine. Answers with the paths
        and a small copy of each picture to look at; a file that is already there is never written over, the next free
        name is taken. The work of all projects waits in one line, and each picture takes the graphics chip a while, so
        this is a job: past the wait it answers with the running job, whose resource job://imagery/generate/<id> carries
        the result once it ends. Draw variants with count, then repeat the chosen one at another size or prompt by its seed.
        """;

    /// <summary>The limit is <see cref="Snail.Toolkit.Imagery.Drawings.DrawingLimits.MostPromptLength"/>; a guard test holds the words to it.</summary>
    public const string Prompt = "The picture in words, up to 8000 characters: the subject, the setting, the light, the style. Say what is there, not what is not: the model has no negative prompt.";

    public const string File = "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon.png; its folder is made when there is none. Several pictures become lemon.png, lemon-2.png and so on.";

    public const string Width = "Width in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.";

    public const string Height = "Height in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.";

    public const string Count = "How many pictures of the same prompt, 1 to 8, each from a seed of its own; 1 when not given.";

    public const string Seeds = "The seeds to draw from, one picture each, up to 8: the same seed, prompt, size, steps and model draw the same picture again. New ones are picked when not given.";

    public const string Steps = "Steps of the model, 1 to 50; the model's own number when not given, which is right for a distilled model.";

    public const string Model = "The name of a model imagery_models lists as installed with the purpose drawing; the server's usual one when not given.";

    public const string Urgency = "Who goes first when several works wait: high when a person waits, normal, or low for work nobody waits for; high when not given.";

    public const string Wait = "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.";

    public const string RemoveBackground =
        """
        Cut things out of a picture on this machine: take the background away and save what is left as a PNG on
        transparency, as large as the picture. Without boxes the subject of the picture is cut out; with boxes the thing
        inside each, one file per box. Answers with the paths and a small copy of each on a checkerboard: look at the
        edges before calling it good. The picture itself stays as it is, and no file is written over. The Imagery server
        does the work in the line all projects share, so this is a job: past the wait it answers with the running job,
        whose resource job://imagery/cutout/<id> carries the result once it ends.
        """;

    public const string Picture = "The absolute path of the PNG, JPEG or WebP file to cut from, up to 50 MB and 50 megapixels.";

    public const string CutoutFile = "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-cut.png; its folder is made when there is none. Several boxes become lemon-cut.png, lemon-cut-2.png and so on.";

    /// <summary>The limit is <see cref="Snail.Toolkit.Imagery.Cutouts.CutoutLimits.MostBoxes"/>; a guard test holds the words to it.</summary>
    public const string Boxes = "Boxes drawn close around the things to cut out, up to 16, each {left, top, right, bottom} as shares of the picture's width and height from 0 to 1; the subject of the picture when not given. Use them for parts, such as the windows of a car, or when the subject found is the wrong one.";

    public const string WithMask = "Save a mask beside each file too, lemon-cut-mask.png: grey, white where the thing is; false when not given.";

    public const string CutoutModel = "The name of a model imagery_models lists as installed, of the purpose subject without boxes or boxes with them; the server's usual one when not given.";

    public const string Models =
        """
        List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures
        from words, editing photos, cutting out the subject, cutting out things in boxes, or enlarging pictures), its license,
        what it takes on the server's disk, how far an installation is, when it last worked, for which projects (usedBy) and
        which programs run the same files past the server (sharedWith). No tool here edits photos or enlarges yet. Changes nothing.
        """;

    public const string Install =
        """
        Download a model to the Imagery server, so calls can name it. Up to gigabytes that take minutes, so this is a
        job: past the wait it answers with the running job, whose resource job://imagery/install/<id> carries the result once
        it ends. The download goes on at the server whatever happens to this call, and asking for the same model again
        joins it. imagery_model_remove stops it.
        """;

    public const string InstalledName = "The name of a model imagery_models lists; its bytes say what it will take on the server's disk.";

    public const string InstallWait = "Seconds to wait for the download before answering with the running job; 60 when not given, 0 answers at once.";

    public const string Remove =
        """
        Delete a model from the Imagery server's disk, or stop its download. A model others use is refused with type
        inUse and their names: show them to the person and ask before anything else. A removed model has to be downloaded
        again before anybody works with it.
        """;

    public const string RemovedName = "The name of the model to delete, as imagery_models lists it.";

    public const string EvenIfUsed = "Delete it although others use it, which breaks them until it is installed again; true only after a person has seen who they are and said so, false when not given.";

    public const string Diagnose = "Say what state this server is in and whether the Imagery server behind it answers: its version, the program that draws, whether it is busy, how many works wait and how much disk is free. Changes nothing.";
}
