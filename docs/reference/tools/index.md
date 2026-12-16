# Tools

6 tools in 4 families.
The names, descriptions and schemas are generated from the server itself, so they are exactly what the model receives in `tools/list`.

| Tool | Family | What it does |
| --- | --- | --- |
| [`imagery_diagnose`](diagnostics.md#imagery_diagnose) | Diagnostics | Say what state this server is in and whether the Imagery server behind it answers: its version, the program that draws, whether it is busy, how many works wa… |
| [`imagery_generate`](pictures.md#imagery_generate) | Pictures | Draw pictures from words on the Imagery server and save them as PNG files on this machine. |
| [`imagery_remove_background`](cutouts.md#imagery_remove_background) | Cutouts | Cut things out of a picture on this machine: take the background away and save what is left as a PNG on transparency, as large as the picture. |
| [`imagery_models`](models.md#imagery_models) | Models | List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures from words, editing photos, cutting out the subject… |
| [`imagery_model_install`](models.md#imagery_model_install) | Models | Download a model to the Imagery server, so calls can name it. |
| [`imagery_model_remove`](models.md#imagery_model_remove) | Models | Delete a model from the Imagery server's disk, or stop its download. |
