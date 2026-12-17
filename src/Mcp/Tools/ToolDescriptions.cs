namespace Snail.MCP.Imagery.Tools;

/// <summary>What a model reads about the tools: instructions it acts on, changed with care, apart from the words a person reads.</summary>
/// <remarks>Attributes take constants, so every description is static and a guard test can hold its words to the code.</remarks>
internal static class ToolDescriptions
{
    public const string Generate =
        """
        Draw pictures from words on the Imagery server and save them as PNG files on this machine. Answers with the paths
        and a small copy of each picture to look at; a file that is already there is never written over, the next free
        name is taken. The work of all projects waits in one queue, and each picture takes the graphics chip a while, so
        this is a job: past the wait it answers with the running job, whose resource job://imagery/generate/<id> carries
        the result once it ends. Draw variants with count, then repeat the chosen one at another size or prompt by its seed.
        """;

    /// <summary>The limit is <see cref="Snail.Toolkit.Imagery.Drawings.DrawingLimits.MaxPromptLength"/>; a guard test holds the words to it.</summary>
    public const string Prompt = "The picture in words, up to 8000 characters: the subject, the setting, the light, the style. Say what is there, not what is not: the model has no negative prompt.";

    public const string File = "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon.png; its folder is made when there is none. Several pictures become lemon.png, lemon-2.png and so on.";

    public const string Width = "Width in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.";

    public const string Height = "Height in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.";

    public const string Count = "How many pictures of the same prompt, 1 to 8, each from a seed of its own; 1 when not given.";

    public const string Seeds = "The seeds to draw from, one picture each, up to 8: the same seed, prompt, size, steps and model draw the same picture again. New ones are picked when not given.";

    public const string Steps = "Steps of the model, 1 to 50; the model's own number when not given, which is right for a distilled model.";

    public const string Model = "The name of a model imagery_models lists as installed with the purpose drawing; the server's usual one when not given.";

    public const string Edit =
        """
        Draw pictures from photos and words about them on the Imagery server: change what is in a photo, put it in another
        place or style, or bring the things of up to 3 photos together. Saves PNG files on this machine and answers with the
        paths and a small copy of each to look at; the photos stay as they are and no file is written over. The whole picture
        is drawn anew, so small things may change where nothing was asked: look at faces and lettering. To take a background
        away, imagery_remove_background is exact and faster. About five minutes a picture, and nothing else of the queue all
        projects share is done meanwhile, so ask for one picture first. This is a job: past the wait it answers with the
        running job, whose resource job://imagery/edit/<id> carries the result once it ends, and imagery_cancel stops it.
        """;

    public const string EditPrompt = "What to make of the photos in words, up to 8000 characters, such as \"Put the car of the first photo on the road of the second, in evening light\". Say what stays as it is too.";

    /// <summary>The number is <see cref="Snail.Toolkit.Imagery.Drawings.DrawingLimits.MaxPhotos"/>; a guard test holds the words to it.</summary>
    public const string Photos = "The absolute paths of 1 to 3 PNG, JPEG or WebP files on this machine, each up to 50 MB and 50 megapixels; the prompt calls them the first, the second and the third.";

    public const string EditedFile = "The absolute path of the .png file to save to, such as /Users/me/pictures/car-evening.png; its folder is made when there is none. Several pictures become car-evening.png, car-evening-2.png and so on.";

    public const string EditedWidth = "Width in pixels: a multiple of 16 from 256 to 2048. Without width and height the picture keeps the shape of the first photo at about a megapixel; with one of them the other follows from that shape.";

    public const string EditedHeight = "Height in pixels: a multiple of 16 from 256 to 2048, left out the same way as width.";

    public const string EditSeeds = "The seeds to draw from, one picture each, up to 8: the same seed, prompt, photos, size, steps and model draw the same picture again. New ones are picked when not given.";

    public const string EditingModel = "The name of a model imagery_models lists as installed with the purpose editing; the server's usual one when not given.";

    public const string Enlarge =
        """
        Make a picture of this machine 2 to 4 times larger on the Imagery server, its details drawn sharper by a model, and save
        it as a PNG. Answers with the path, the size and a small copy; the picture itself stays as it is and no file is written
        over. What the small picture does not show is made up: lettering too small to read becomes other letters. What is
        transparent comes back on white. Takes from 15 seconds to 4 minutes, more the larger the result, in the queue all projects
        share, so this is a job: past the wait it answers with the running job, whose resource job://imagery/enlarge/<id>
        carries the result once it ends.
        """;

    public const string EnlargedPicture = "The absolute path of the PNG, JPEG or WebP file to enlarge, up to 50 MB.";

    public const string EnlargedFile = "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-large.png; its folder is made when there is none.";

    /// <summary>The limits are those of <see cref="Snail.Toolkit.Imagery.Enlargements.EnlargementLimits"/>; a guard test holds the words to them.</summary>
    public const string Scale = "How many times longer each side becomes, 2 to 4; 2 when not given. The larger picture has at most 16777216 pixels, as many as 4096 by 4096.";

    public const string EnlargingModel = "The name of a model imagery_models lists as installed with the purpose enlarging; the server's usual one when not given.";

    public const string Search =
        """
        Find pictures on this machine by what they show: those that words describe, or those like another picture. Goes through
        the files and folders given, compares what is in the pictures and not their names, and answers with the nearest, the most
        alike first. There is always a nearest one, so open the first few before you say it is there. The similarity orders the
        answers of one search: the right picture has about 0.1 for words and about 0.7 for another picture. Each picture goes to
        the Imagery server once, which keeps nothing of it, and its vector is remembered on this machine, for 7 days after the last search of its folder:
        the first search of a large folder takes minutes, the next ones a second or two. A stopped search goes on from where it
        was. No picture is changed. Beside the queue of drawings, though while a drawing from photos is made it waits for it. This is
        a job: past the wait it answers with the running job, whose resource
        job://imagery/search/<id> carries the result once it ends.
        """;

    /// <summary>The number is <see cref="Snail.MCP.Imagery.Adapters.Files.PictureSet.MaxPictures"/>; a guard test holds the words to it.</summary>
    public const string SearchedPictures = "The absolute paths of the pictures to go through, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 5000 pictures in all.";

    /// <summary>The limit is <see cref="Snail.Toolkit.Imagery.Embeddings.EmbeddingLimits.MaxTextLength"/>; a guard test holds the words to it.</summary>
    public const string Words = "What the picture shows, such as \"a red car in front of a garage\", up to 1000 characters, of which the first 30 to 50 words count. Any language, and English finds best. Give this or like, not both.";

    public const string Like = "The absolute path of a picture to find others like; it is left out of the answer itself. Give this or words, not both.";

    /// <summary>The limit is <see cref="Snail.MCP.Imagery.Application.Embeddings.SearchParameters.MaxFound"/>; a guard test holds the words to it.</summary>
    public const string MostFound = "How many of the nearest pictures to answer with, 1 to 100; 10 when not given.";

    public const string EmbeddingModel = "The name of a model imagery_models lists as installed with the purpose embedding; the server's usual one when not given.";

    public const string Embed =
        """
        Turn pictures of this machine and texts into vectors and save them in one JSON file, for a program that groups pictures or
        searches among them; to find a picture now, imagery_search does it without a file. The file holds model, revision,
        dimensions, pictures (file and vector each) and texts (text and vector each). The vectors have the length 1, so the
        product of two is how alike they are; only those of one model and revision compare. Vectors made before are remembered, so only
        new and changed pictures travel to the server. Answers with the path, the counts and
        the pictures that could not be read. No file is written over. This is a job: past the wait it answers with the running
        job, whose resource job://imagery/embed/<id> carries the result once it ends.
        """;

    public const string VectorFile = "The absolute path of the .json file to save to, such as /Users/me/pictures/vectors.json; its folder is made when there is none.";

    public const string EmbeddedPictures = "The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 5000 pictures in all; none when not given, and then there are texts.";

    /// <summary>The limits are those of <see cref="Snail.Toolkit.Imagery.Embeddings.EmbeddingLimits"/>; a guard test holds the words to them.</summary>
    public const string Texts = "Texts in any language, up to 64 of up to 1000 characters, each near the pictures it describes; none when not given, and then there are pictures.";

    public const string Cancel =
        """
        Stop a running job of this server, a drawing, an edit, a cutout, an enlargement, a search or an embedding, by the job
        resource its tool answered with: its work leaves the queue of the Imagery server or stops there, and others get their turn.
        Answers with the state the job ended in: cancelled, or succeeded or failed when it ended before. What it saved already
        stays. A download of a model is stopped with imagery_model_remove instead.
        """;

    public const string CancelledJob = "The job's resource, job://imagery/<kind>/<id>, the uri its tool answered with.";

    public const string Urgency = "Who goes first when several works wait: high when a person waits for this one picture, normal, or low for work nobody waits for; normal when not given. Other projects stand in the same queue: do not ask for many pictures as high.";

    public const string Wait = "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.";

    public const string RemoveBackground =
        """
        Cut things out of a picture on this machine: take the background away and save what is left as a PNG on
        transparency, as large as the picture. Without boxes the subject of the picture is cut out; with boxes the thing
        inside each, one file per box. Answers with the paths and a small copy of each on a checkerboard: look at the
        edges before calling it good. The picture itself stays as it is, and no file is written over. The Imagery server
        does the work in the queue all projects share, so this is a job: past the wait it answers with the running job,
        whose resource job://imagery/cutout/<id> carries the result once it ends.
        """;

    public const string Picture = "The absolute path of the PNG, JPEG or WebP file to cut from, up to 50 MB and 50 megapixels.";

    public const string CutoutFile = "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-cut.png; its folder is made when there is none. Several boxes become lemon-cut.png, lemon-cut-2.png and so on.";

    /// <summary>The limit is <see cref="Snail.Toolkit.Imagery.Cutouts.CutoutLimits.MaxBoxes"/>; a guard test holds the words to it.</summary>
    public const string Boxes = "Boxes drawn close around the things to cut out, up to 16, each {left, top, right, bottom} as shares of the picture's width and height from 0 to 1; the subject of the picture when not given. Use them for parts, such as the windows of a car, or when the subject found is the wrong one.";

    public const string WithMask = "Save a mask beside each file too, lemon-cut-mask.png: grey, white where the thing is; false when not given.";

    public const string CutoutModel = "The name of a model imagery_models lists as installed, of the purpose subject without boxes or boxes with them; the server's usual one when not given.";

    public const string Models =
        """
        List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures
        from words, editing photos, cutting out the subject, cutting out things in boxes, enlarging pictures, or embedding,
        which is what a search goes by), its license, what it takes on the server's disk,
        how far an installation is, when it last worked, for which projects (usedBy) and which programs run the same files
        past the server (sharedWith). Changes nothing.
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

    public const string Diagnose = "Say what state this server is in and whether the Imagery server behind it answers: the version of each with its commit, the program that draws, whether it is busy, how many works wait and how much disk is free. Changes nothing.";
}
