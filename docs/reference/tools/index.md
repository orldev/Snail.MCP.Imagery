# Tools

16 tools in 9 families.
The names, descriptions and schemas are generated from the server itself, so they are exactly what the model receives in `tools/list`.

| Tool | Family | What it does |
| --- | --- | --- |
| [`imagery_diagnose`](diagnostics.md#imagery_diagnose) | Diagnostics | Say what state this server is in and whether the Imagery server behind it answers: the version of each with its commit, the program that draws, whether it is… |
| [`imagery_generate`](pictures.md#imagery_generate) | Pictures | Draw pictures from words on the Imagery server and save them as PNG files on this machine. |
| [`imagery_edit`](pictures.md#imagery_edit) | Pictures | Draw pictures from photos and words about them on the Imagery server: change what is in a photo, put it in another place or style, or bring the things of up … |
| [`imagery_remove_background`](cutouts.md#imagery_remove_background) | Cutouts | Cut things out of a picture on this machine: take the background away and save what is left as a PNG on transparency, as large as the picture. |
| [`imagery_enlarge`](enlargements.md#imagery_enlarge) | Enlargements | Make a picture of this machine 2 to 4 times larger on the Imagery server, its details drawn sharper by a model, and save it as a PNG. |
| [`imagery_generate_batch`](batches.md#imagery_generate_batch) | Batches | Draw many pictures, each from a prompt of its own, in one call, and save them as PNG in one folder under the names given. |
| [`imagery_remove_background_batch`](batches.md#imagery_remove_background_batch) | Batches | Cut the subject out of many pictures of this machine in one call: names files or whole folders and saves each subject as a PNG on transparency in one folder,… |
| [`imagery_enlarge_batch`](batches.md#imagery_enlarge_batch) | Batches | Make many pictures of this machine 2 to 4 times larger in one call: names files or whole folders and saves the larger ones as PNG in one folder. |
| [`imagery_search`](search.md#imagery_search) | Search and vectors | Find pictures on this machine by what they show: those that words describe, or those like another picture. |
| [`imagery_embed`](search.md#imagery_embed) | Search and vectors | Turn pictures of this machine and texts into vectors and save them in one JSON file, for a program that groups pictures or searches among them; to find a pic… |
| [`imagery_history`](history.md#imagery_history) | History | Find how pictures were made from this machine: drawn, edited, cut out of their background or enlarged. |
| [`imagery_cancel`](jobs.md#imagery_cancel) | Jobs | Stop a running job of this server, a drawing, an edit, a cutout, an enlargement, a search or an embedding, by the job resource its tool answered with: its wo… |
| [`imagery_models`](models.md#imagery_models) | Models | List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures from words, editing photos, cutting out the subject… |
| [`imagery_model_add`](models.md#imagery_model_add) | Models | Put a model of Hugging Face on the list of the Imagery server, so imagery_model_install can download it and calls can name it. For models that draw from word… |
| [`imagery_model_install`](models.md#imagery_model_install) | Models | Download a model to the Imagery server, so calls can name it. |
| [`imagery_model_remove`](models.md#imagery_model_remove) | Models | Delete a model from the Imagery server's disk, or stop its download. |
