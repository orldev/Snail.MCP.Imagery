# Snail.MCP.Imagery

Draws, edits, enlarges, cuts out and finds pictures on a Mac of your own. Two programs:

- **`snail-imagery-server`** (`src/Server`) runs on the Mac with the models. It keeps one queue of work for every
  project and does one thing at a time: draws from words or from photos through [mflux](https://github.com/filipstrand/mflux), makes pictures
  larger through it too, cuts out through [ONNX Runtime](https://onnxruntime.ai). Beside the queue it turns pictures
  into vectors, for programs that group pictures or look for similar ones. It answers over HTTP.
- **`s3l-mcp-imagery`** (`src/Mcp`) runs beside the agent. It asks the server and saves the pictures as files here.

Other programs use the server through its C# client,
[Snail.Toolkit.Imagery](https://github.com/orldev/Snail.Toolkit.Imagery), or through plain HTTP.

## The tools

| Tool | What it does |
| --- | --- |
| `imagery_generate` | draws from words and saves the pictures |
| `imagery_edit` | draws from 1 to 3 photos and words about them; about five minutes a picture |
| `imagery_remove_background` | cuts out the subject of a picture or the things inside boxes, with masks when asked |
| `imagery_enlarge` | makes a picture 2 to 4 times larger |
| `imagery_generate_batch` | draws up to 200 different pictures in one call, each from words and under a name of its own |
| `imagery_remove_background_batch`, `imagery_enlarge_batch` | do it to many pictures or whole folders in one call |
| `imagery_search` | finds among the pictures of this machine those that words describe or that are like another one |
| `imagery_embed` | saves the vectors of pictures and texts in a JSON file, for a program that compares them |
| `imagery_history` | finds how a picture was made from this machine, step by step from a file, or by words, by what was done and by days |
| `imagery_cancel` | stops a running job, at the server too |
| `imagery_models` | lists the models, what each is for and who uses it, those nobody needed for a month and weights it does not know |
| `imagery_model_add` | puts a model of Hugging Face on the list, when products may use it and mflux can run it |
| `imagery_model_install`, `imagery_model_remove` | download a model to the server and delete it |
| `imagery_diagnose` | says whether the server answers and how busy it is |

What takes time is a job: past the wait the answer is its resource `job://imagery/<kind>/<id>`. No tool writes over a file,
the next free name is taken. The parameters: [docs/reference/tools](docs/reference/tools/index.md), written from the server itself.

A batch takes up to 1,000 pictures and gives the server three at a time with the urgency `low`, so the work of other projects goes
between them. Each result has the name of its picture, and folders below a named one are kept. A picture that fails is named in the
answer and does not stop the others; a server that is lost stops the batch. The same call passes over every picture the history
knows as done with the same parameters, when the result is still there and the picture has not changed: that is how a stopped batch goes on.

`imagery_generate_batch` takes a list of `{name, prompt}`, each with a `count`, `seeds`, `width` and `height` of its own when it
needs them. A drawing is passed over when the history knows it by its prompt, size, number or seeds, and its files are still in the
folder under its name; with other seeds or another name it is drawn anew.

A search and the making of vectors send each picture to the server once: the vectors are remembered in
`~/.s3l-mcp-imagery/vectors`, in a file for each folder of pictures. A picture is sent again when its size or the time of its last
change is another, or when the server has another model or revision. The folder cleans itself: every search deletes what nobody has
looked into for 7 days, and pictures that are gone leave with the next new ones. It may be deleted at any time; do it when a new
version of the server prepares pictures differently with the same model.

How every picture was drawn, edited, cut out or enlarged is written to `~/.s3l-mcp-imagery/history`, a small file for each work: its model and
parameters, the files it began with and those it was saved as. A file is known again by its contents after it was moved or renamed, so
`imagery_history` leads from a picture back to the first one it came from. Searches and vectors are not written down: they make no
picture. The history never leaves this machine. The newest 10,000 works are kept, about 40 MB; the oldest leave as new ones
come, and the pictures themselves stay. Any file of the folder, or all of it, may be deleted at any time.

```bash
dotnet publish src/Mcp -c Release -r osx-arm64 -p:SnailMcpInstall=true    # ~/.s3l-mcp/Snail.MCP.Imagery/current
```

The settings stand in `~/.config/s3l-mcp-imagery/config.json`, readable by its owner alone, or in the variables
`SNAIL_MCP_IMAGERY_ADDRESS` and `SNAIL_MCP_IMAGERY_API_KEY`:

```json
{ "Address": "http://mini:11540", "ApiKey": "the key the server gave this client" }
```

## The server

It needs a Mac with Apple silicon and mflux (`uv tool install mflux`). It downloads a model only when a client that may
manage models asks for it. It does not run in Docker: there the graphics chip is out of reach.

```bash
dotnet publish src/Server -c Release -r osx-arm64 -o <folder>
SNAIL_IMAGERY_SETTINGS=~/.snail-imagery/settings.json <folder>/snail-imagery-server
```

To have it start at login and again whenever it ends, give it to launchd. The job is
[deploy/s3l.imagery.server.plist](deploy/s3l.imagery.server.plist), which expects the program in `~/.snail-imagery/server`;
`{{HOME}}` in it stands for the home folder:

```bash
mkdir -p ~/.snail-imagery/logs
sed "s#{{HOME}}#$HOME#g" deploy/s3l.imagery.server.plist > ~/Library/LaunchAgents/s3l.imagery.server.plist
launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/s3l.imagery.server.plist
```

Make a key for each client. The client keeps the key, the server keeps only its hash:

```bash
key=$(openssl rand -hex 32); echo "key:  $key"; printf %s "$key" | shasum -a 256
```

```json
{
  "Urls": "http://127.0.0.1:11540",
  "Imagery": {
    "Clients": [
      { "Name": "laptop", "KeyHash": "…64 hex digits…", "CanManageModels": true },
      { "Name": "folio", "KeyHash": "…64 hex digits…" }
    ],
    "Neighbours": [ { "Name": "Cookbook", "Models": [ "flux2-klein-4b" ] } ]
  }
}
```

`Clients` and `Neighbours` are taken over within seconds of saving the file, without a restart: a new key starts to work, a
removed one stops, and the work of the queue goes on. A file that cannot be used changes nothing: the server keeps the clients
it had and writes the reason to its log. Every other setting waits for the next start.

| Setting of `Imagery` | What it is | Unless set |
| --- | --- | --- |
| `Clients` | who may ask: `Name` and `KeyHash` each, and `CanManageModels` for a key that adds, installs and removes models | none, and the server does not start |
| `Neighbours` | programs that run the same weights past the server: `Name` and `Models` each | none |
| `DataFolder` | the queue, the pictures sent and the finished ones | `~/.snail-imagery` |
| `ProgramsFolder` | the folder of mflux's programs, with `hf` beside them | `~/.local/share/uv/tools/mflux/bin` |
| `ModelsFolder` | the Hugging Face cache | `~/.cache/huggingface/hub` |
| `SpareBytes` | what an installation leaves free on the disk | 20 GB |
| `DefaultModel` | the model that draws from words alone when a request names none | `flux2-klein-4b` |
| `DefaultEditingModel` | the same for drawing from photos | `qwen-image-edit-2511` |
| `DefaultSubjectModel` | the same for cutting out the subject | `birefnet` |
| `DefaultBoxesModel` | the same for cutting out by boxes | `sam-vit-b` |
| `DefaultEnlargingModel` | the same for making pictures larger | `seedvr2-3b` |
| `DefaultEmbeddingModel` | the same for turning pictures and words into vectors | `siglip2-base-224` |
| `WorkTimeout` | the longest each picture of a drawing from words, one cutout or one enlargement may take | 10 minutes |
| `EditingTimeout` | the longest each picture of a drawing from photos may take | 30 minutes |
| `StallTimeout` | how long the download of a model may go without a new byte before it is given up | 10 minutes |
| `KeptFor` | how long finished pictures are kept | a day |
| `MaxUnfinished` | unfinished work of one client, of every kind together | 50 |

The server speaks plain HTTP and listens on the loopback address unless `Urls` says otherwise: put TLS in front of it
before it is reached from outside.

### Its addresses

Every address but `/health` needs `Authorization: Bearer <key>`. A client sees its own work and nobody else's.

| Address | What it does |
| --- | --- |
| `PUT /drawings/{id}` | asks for a drawing under an id (a GUID) the client picks; the same again finds the first one. JSON to draw from words; a form to draw from photos: `request` (JSON) and 1 to 3 files `photo`, each within the limits of a picture to cut |
| `GET /drawings/{id}?wait=50` | where it stands; holds the answer up to `wait` seconds until that changes |
| `GET /drawings/{id}/pictures/{n}` | a picture, PNG; with `/preview` a small JPEG |
| `DELETE /drawings/{id}` | removes it: out of the queue, off the engine or off the disk |
| `PUT /cutouts/{id}` | asks for a cutout: a form of two parts, `request` (JSON) and `picture` (PNG, JPEG or WebP, up to 50 MB and 50 megapixels) |
| `GET /cutouts/{id}?wait=50` | where it stands, the same way |
| `GET /cutouts/{id}/silhouettes/{n}` | a thing on transparency, PNG; `/mask` is its grey mask, `/preview` a small JPEG |
| `DELETE /cutouts/{id}` | removes it, the same way |
| `PUT /enlargements/{id}` | asks for a larger picture: a form of two parts, `request` (JSON, `scale` from 2 to 4) and `picture`, within the same limits; the result is at most 4096x4096 pixels |
| `GET /enlargements/{id}?wait=50` | where it stands, the same way |
| `GET /enlargements/{id}/picture` | the larger picture, PNG; with `/preview` a small JPEG |
| `DELETE /enlargements/{id}` | removes it, the same way |
| `POST /embeddings` | turns 1 to 64 pictures into vectors and answers with them: a form with a file `picture` for each, up to 50 MB together, and `request` (JSON, `model`) when the model is not the usual one |
| `POST /embeddings` | with JSON (`texts`, 1 to 64 of up to 1000 characters, `model`) does the same for words, so that a text finds the pictures it describes |
| `GET /models` | the models, installed or not: their size, how far an installation is, who uses them, since when nobody does |
| `GET /models/unlisted` | weights in the cache that are of no model on the list |
| `POST /models` | puts a model of Hugging Face on the list: JSON with `repository`, and `purpose` and `baseModel` when they are not plain from its page |
| `GET /models/{name}?wait=50` | one model; holds the answer up to `wait` seconds until its installation ends |
| `PUT /models/{name}` | downloads it; the same again finds the download under way |
| `DELETE /models/{name}` | deletes it or stops its download; one others use needs `?evenIfUsed=true` |
| `GET /status` | version with its commit, engine, how many wait, free disk space |
| `GET /health` | `ok` while the server runs |

```bash
curl -X PUT "$address/drawings/$(uuidgen)" -H "Authorization: Bearer $key" -d '{"prompt": "a lemon on a blue plate"}'

curl -X PUT "$address/drawings/$(uuidgen)" -H "Authorization: Bearer $key" \
  -F 'request={"prompt": "The car of the first photo on the road of the second"};type=application/json' -F photo=@car.jpg -F photo=@road.jpg

curl -X PUT "$address/cutouts/$(uuidgen)" -H "Authorization: Bearer $key" \
  -F 'request={"boxes": [{"left": 0.3, "top": 0.2, "right": 0.5, "bottom": 0.4}]};type=application/json' -F picture=@car.jpg

curl -X PUT "$address/enlargements/$(uuidgen)" -H "Authorization: Bearer $key" \
  -F 'request={"scale": 4};type=application/json' -F picture=@car.jpg

curl -X POST "$address/embeddings" -H "Authorization: Bearer $key" -F picture=@car.jpg -F picture=@road.jpg

curl -X POST "$address/embeddings" -H "Authorization: Bearer $key" -d '{"texts": ["a red car", "дорога в горах"]}'
```

`width` and `height` may be left out: from words alone a side is then 1024, from photos the picture keeps the shape of the
first one. A photo of another shape than the picture is laid on a white sheet of that shape: mflux would stretch it.

Without boxes the subject of the picture is cut out; with them each box gives a silhouette under its number, unless
there is nothing in it. `coverage` says how much of the box is filled and `sureness` how sure the model is. Every file is
as large as the picture, turned the right way up.

An enlargement keeps the shape of the picture and draws sharper what is in it. What the small picture does not show is
made up: lettering too small to read becomes other letters. What was transparent comes back on white, and an odd side
loses its last row.

The vectors come as `embeddings`, in the order of the files: `number` from 1, and a `vector` of `dimensions` numbers and of
length 1, so the product of two says how alike the pictures are. A file that is no picture, a damaged one or one past the
limits has an empty `vector` and its own `failure`; the others are not held up by it. Compare only vectors of one `model`
and `revision`. Nothing of a batch is kept.

Words give such vectors too, near those of the pictures they describe: to find pictures by words, take the pictures whose product
with the words is the largest. It is far smaller than between two pictures, about 0.1 for the right picture where two pictures of
one set have 0.7, so a bound found for pictures does not fit words. Any language will do, and English finds best: among 136
drawings of dishes the name put the right one among the first five 130 times in English and 113 times in Russian. Capitals make
no difference, and the first 30 to 50 words are read. One empty or too long text refuses the whole batch.

A batch does not stand in the queue: it is answered at once while the server draws from words, cuts out or enlarges.
Batches go one at a time, and a drawing from photos takes all the memory, so a batch waits until it is done. After 50
seconds of that the answer is 503 with the type `busy`: ask again, as the C# client does by itself.

Pictures are kept for `KeptFor` after the work is finished and then deleted with it, unless the client removes them
before. What a client sent is deleted as soon as its work is finished. The server looks every ten minutes.

Work of the urgency `high` goes before the rest. It does not wait for a drawing from photos or an enlargement of a lower urgency
either: that one is stopped, goes back into the queue and begins anew. It gives way twice at most and is then left to end.

The server keeps no history: a finished drawing is forgotten with its pictures, its prompt too. A client that wants to know later what a
picture was made of keeps that itself, as `s3l-mcp-imagery` does and `IHistoryStore` of the C# client lets any program do. A picture carries the
id of its drawing in a text chunk of the PNG and nothing else, so one handed on gives away no words.

An error is always `{"error": …, "hint": …, "type": …}`. The queue survives a restart: work that was in the middle
is done again, and given up after three interruptions. Prompts and pictures are never written to the log.

### Its models

| Name | Model | For | License | On the disk |
| --- | --- | --- | --- | --- |
| `flux2-klein-4b` | FLUX.2 klein 4B | drawing | Apache-2.0 | 16 GB |
| `z-image-turbo` | Z-Image Turbo | drawing | Apache-2.0 | 33 GB |
| `qwen-image-edit-2511` | Qwen-Image-Edit 2511 with the 8-step Lightning adapter | drawing from photos | Apache-2.0 | 59 GB |
| `birefnet` | BiRefNet | the subject | MIT | 1 GB |
| `birefnet-lite` | BiRefNet lite, faster and rougher | the subject | MIT | 0.2 GB |
| `sam-vit-b` | Segment Anything ViT-B | boxes | Apache-2.0 | 0.4 GB |
| `seedvr2-3b` | SeedVR2 3B | larger pictures | Apache-2.0 | 7 GB |
| `siglip2-base-224` | SigLIP 2 base, 224 pixels, with the half that reads words | vectors | Apache-2.0 | 0.9 GB |

A model has to be installed before it is used, the default ones too: `PUT /models/birefnet`.

More models that draw from words or photos can be added while the server runs, with `imagery_model_add` or `POST /models`, and are then
installed like the others. The server asks Hugging Face and takes a model when

- its license is open to products, and so is that of the model it was made from;
- it is of a family mflux 0.24 knows, itself or made from one: FLUX.2 klein 4B and its base, Z-Image and Turbo, Qwen-Image, Qwen-Image-Edit,
  ERNIE-Image and Turbo, MOSS-Image, Boogu-Image Turbo, Ming-Image Design;
- it is whole, with every folder of its family, and not packed for another program. Adapters (LoRA) cannot be added.

It stays at the revision it was added at. A family mflux learns later is a line in `ModelFamilies`; models that cut out, enlarge or make
vectors need code of their own. An added model leaves the list when it is removed.

Drawing from photos is slow and large: on an M5 Pro with 64 GB one picture of a megapixel from one photo took 5 minutes and
16 seconds and 63 GB at its peak. Nothing else of the queue is done meanwhile, and more photos and more pixels take longer.

Making pictures larger, on the same Mac and by the size of the result: 1.7 megapixels took 22 seconds and 10 GB, 7
megapixels 86 seconds and 12 GB, 16.8 megapixels, which is the most, 209 seconds and 18 GB.

Turning pictures into vectors, on the same Mac: 64 small pictures took 2 seconds, one 0.2 seconds, and 12 photos of 37
megapixels 3.3 seconds, with 0.7 GB for the small ones. One text took 0.4 seconds and 64 took 0.8, with 2 GB.

The weights lie in the Hugging Face cache of the Mac, which other programs use too. The server sees who draws through
it; the programs that take the files past it have to be named in `Neighbours`. A model is not removed while work
waits for it. It takes `evenIfUsed` when a neighbour runs it, when another client used it within 30 days, or when it is
a default one. Nothing is ever removed by itself: `unusedSince` marks an installed model nobody needed for 30 days, never a default
one or one a neighbour runs, and a person decides.

Downloading and deleting is done by `hf`, the program of Hugging Face that comes with mflux: models share files in the
cache, and it knows which are still needed. The catalog holds each model to one revision. For those that draw
or enlarge it is the one mflux 0.24 asks for, so a new version of mflux is a reason to look at `BuiltInModels` and `ModelFamilies` before updating.

Cutting out runs in a process of its own, `snail-imagery-server cut <folder>`, which the server starts for each cutout:
a network takes more than 10 GB for a few seconds, and only the end of a process gives all of it back. Each batch of
pictures to turn into vectors has one too, `snail-imagery-server embed <folder>`, and one of texts, `snail-imagery-server embed-text <folder>`.

## Building

Built on [Snail.Sdk](https://github.com/orldev/Snail.Sdk): the rules, the dotnet tool package, publishing into
`~/.s3l-mcp`, the shared workflows. The client library comes from `packages/` until it is released. The tests start
both programs; `SNAIL_IMAGERY_SERVER` and `SNAIL_IMAGERY_HTTP_SERVER` name published ones to test instead.

The server is laid out in layers: `Domain` holds records and what is known without asking anybody, `Application` the queue,
the registry of models and a handler for each kind of work, with what they need of the outside as interfaces in `Ports`, and `Adapters` speak HTTP,
SQLite, SkiaSharp, mflux, `hf` and ONNX Runtime. A new kind of work brings a `WorkTask`, a `WorkHandler` and its
registration in `Extensions`; the queue and its worker do not change.

The MCP server has the same layers: the methods of `Tools` only pass a call on, `Application` checks it and does the work,
with the disk, the history and the cache of vectors as interfaces in `Ports`, and `Adapters` hold both. Work that takes time is a
`JobWork`, checked before its job begins.

`benchmarks` measures what a search costs on this machine and what a tool costs without the network; the numbers to compare
with lie in `benchmarks/baseline`.
