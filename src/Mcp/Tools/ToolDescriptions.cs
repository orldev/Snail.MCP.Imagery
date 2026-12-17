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

    public const string History =
        """
        Find how pictures were made from this machine: drawn, edited, cut out of their background or enlarged. Give a file to learn
        how that picture came to be, or search by words, by what was done and by days; with nothing given the newest work is listed.
        For a file the first of works made it, and the next ones made the pictures that one began with, back to the first known here.
        Each names its model and revision, when, the pictures it began with in sources and those it was saved as in files, where they
        lay then; a drawing its prompt, steps and the seed and size of each picture, a cutout its boxes, an enlargement its scale. To do
        it again, pass the same to the tool that did it. A source nobody made here, such as a photo, ends the way back; so does one
        changed by another program. Old drawings may name no files. The history lies on this machine alone and
        keeps the newest 10000 works. Changes nothing.
        """;

    public const string PastWords = "Words the prompt or the name of a file contains, a source or a result, each of them anywhere and in any case, in the language the prompt was written in; any work when not given.";

    public const string MadeFile = "The absolute path of a picture this server made, to learn how; it may have been renamed or moved, but a copy another program saved anew is not known. Give it alone.";

    public const string Kind = "What was done: drawing from words, editing of photos, cutout of a thing from its background, or enlargement; any of them when not given.";

    public const string Since = "The first day to look at, such as 2026-12-01; from the beginning when not given.";

    public const string Until = "The last day to look at, itself included; to this day when not given.";

    /// <summary>The limits are those of <see cref="Snail.MCP.Imagery.Application.History.HistoryParameters"/>; a guard test holds the words to them.</summary>
    public const string MostWorks = "How many works to answer with, the newest ones, 1 to 100; 20 when not given.";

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

    /// <summary>The numbers are those of <see cref="Snail.MCP.Imagery.Application.Batches.BatchLimits"/>; a guard test holds the words to them.</summary>
    public const string GenerateMany =
        """
        Draw many pictures, each from a prompt of its own, in one call, and save them as PNG in one folder under the names given. For
        variants of a single prompt imagery_generate is enough. About 10 seconds a picture, one after another: draw one or two first
        to settle the style, and say the same style in every prompt, for no drawing knows of the others. One that fails does not stop
        the rest. Answers with how many were made, skipped and failed, the first 50 results with their names and seeds, why the first
        failed, and small copies of up to 8 of them, named in shown. The same call later passes over every drawing that is there under
        its name with the same prompt and size, so a stopped batch goes on from where it was; to have one drawn anew, give it seeds or
        another name. No file is written over. This is a job: past the wait it answers with the running job, whose resource
        job://imagery/generate/<id> carries the result once it ends, and imagery_cancel stops it.
        """;

    /// <summary>The limits are those of <see cref="Snail.MCP.Imagery.Application.Batches.BatchLimits"/> and <see cref="Snail.Toolkit.Imagery.Drawings.DrawingLimits"/>; a guard test holds the words to them.</summary>
    public const string WantedDrawings = "The drawings, 1 to 200, each {name, prompt}: name is that of its file in folder, such as lemon or fruit/lemon, each its own; prompt is the picture in words, up to 8000 characters. A drawing may have count, seeds, width and height too, which then hold for it alone; seeds draw one picture each, and the same seed the same picture.";

    public const string DrawingsFolder = "The absolute path of the folder to save to, such as /Users/me/pictures/fruit; made when there is none. Several pictures of one drawing become lemon.png, lemon-2.png and so on.";

    public const string EachWidth = "Width of each picture in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.";

    public const string EachHeight = "Height of each picture in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.";

    public const string EachCount = "How many pictures of each drawing, 1 to 8, each from a seed of its own; 1 when not given.";

    /// <summary>The numbers are those of <see cref="Snail.MCP.Imagery.Application.Batches.BatchLimits"/>; a guard test holds the words to them.</summary>
    public const string RemoveBackgrounds =
        """
        Cut the subject out of many pictures of this machine in one call: names files or whole folders and saves each subject as
        a PNG on transparency in one folder, each in about 7 seconds. For things in boxes, imagery_remove_background takes one
        picture at a time. A picture that fails does not stop the others. Answers with how many were made, skipped and failed, the first 50 results with their
        pictures, why the first failed, and small copies of up to 8 of them, named in shown: look at the edges of these before
        calling the batch good. The same call later passes over every picture that is done and has not changed, so a stopped batch
        goes on from where it was. No picture is changed and no file is written over. This is a job: past the wait it answers with the
        running job, whose resource job://imagery/cutout/<id> carries the result once it ends, and imagery_cancel stops it.
        """;

    /// <summary>The numbers are those of <see cref="Snail.MCP.Imagery.Application.Batches.BatchLimits"/>; a guard test holds the words to them.</summary>
    public const string EnlargeMany =
        """
        Make many pictures of this machine 2 to 4 times larger in one call: names files or whole folders and saves the larger ones
        as PNG in one folder. Each takes from 15 seconds to 4 minutes, one after another, so count the pictures first and tell the
        person when it will be hours. What imagery_enlarge says of made up details and of transparency holds for each. A picture that
        fails does not stop the others. Answers with how many were made, skipped and failed, the first 50 results with their
        pictures, why the first failed, and small copies of up to 8 of them, named in shown. The same call later passes over every
        picture that is done and has not changed, so a stopped batch goes on from where it was. No picture is changed and no file is
        written over. This is a job: past the wait it answers with the running job, whose resource job://imagery/enlarge/<id> carries
        the result once it ends, and imagery_cancel stops it.
        """;

    /// <summary>The number is <see cref="Snail.MCP.Imagery.Application.Batches.BatchLimits.MaxPictures"/>; a guard test holds the words to it.</summary>
    public const string BatchedPictures = "The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 1000 pictures in all.";

    public const string BatchFolder = "The absolute path of the folder to save to, such as /Users/me/pictures/cut; made when there is none. Each result has the name of its picture, and the folders below a named one are kept. Not the folder the pictures lie in; one below it is fine, and what is in it is not taken for pictures.";

    public const string BatchUrgency = "Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch.";

    public const string WithMasks = "Save a mask beside each file too, lemon-mask.png beside lemon.png: grey, white where the thing is; false when not given.";

    public const string SubjectModel = "The name of a model imagery_models lists as installed with the purpose subject; the server's usual one when not given.";

    public const string Models =
        """
        List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures
        from words, editing photos, cutting out the subject, cutting out things in boxes, enlarging pictures, or embedding,
        which is what a search goes by), its license, what it takes on the server's disk,
        how far an installation is, when it last worked, for which projects (usedBy) and which programs run the same files
        past the server (sharedWith). unusedSince marks a model nobody needed for a month, and unusedBytes says what deleting
        all of those frees: tell the person when it is much, and delete one only when they say so. unlisted names weights on the
        server's disk that are of no model here: imagery_model_add can put one on the list. Changes nothing.
        """;

    public const string Add =
        """
        Put a model of Hugging Face on the list of the Imagery server, so imagery_model_install can download it and calls can name it.
        For models that draw from words or edit photos and that mflux runs: those it knows itself and whole models made from them, not
        adapters (LoRA). The server looks the model up and answers with the name it got, its size and its license; nothing is downloaded
        yet. Refused with type license when products may not use it, and with arguments when the server cannot run it: the hint then names
        the models it can. A model already there is answered as it is. imagery_model_remove takes an added one off the list again.
        """;

    public const string Repository = "The model's repository at huggingface.co, as owner/name, such as Tongyi-MAI/Z-Image.";

    public const string AddedPurpose = "What to use it for, drawing or editing; what the model does when not given, and drawing for one that does both.";

    public const string BaseModel = "The model it was made from, such as z-image-turbo, when its page does not say so itself; a refusal names those there are.";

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
