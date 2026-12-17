# The server

`snail-imagery-server` runs on the Mac with the models. This page puts it there, gives each client a key and names every
setting. What it answers is in [The HTTP API](http.md), what it draws with in [The models](models.md).

## Installing

It needs a Mac with Apple silicon and [mflux](https://github.com/filipstrand/mflux) (`uv tool install mflux`). It does not
run in Docker: there the graphics chip is out of reach.

```bash
dotnet publish src/Server -c Release -r osx-arm64 -o <folder>
SNAIL_IMAGERY_SETTINGS=~/.snail-imagery/settings.json <folder>/snail-imagery-server
```

It does not start without a client, so [make a key](#keys) first. A model is downloaded only when a client that may manage
models asks for it, the default ones too: [The models](models.md).

## Starting at login

To have it start at login and again whenever it ends, give it to launchd. The job is
[deploy/s3l.imagery.server.plist](../deploy/s3l.imagery.server.plist), which expects the program in `~/.snail-imagery/server`;
`{{HOME}}` in it stands for the home folder:

```bash
mkdir -p ~/.snail-imagery/logs
sed "s#{{HOME}}#$HOME#g" deploy/s3l.imagery.server.plist > ~/Library/LaunchAgents/s3l.imagery.server.plist
launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/s3l.imagery.server.plist
```

What it writes goes to `~/.snail-imagery/logs/server.log`; prompts and pictures never do.

## Keys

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

## Settings

They stand in the file `SNAIL_IMAGERY_SETTINGS` names, in the section `Imagery`; `Urls` stands beside it.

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

## Reaching it from outside

The server speaks plain HTTP and listens on the loopback address unless `Urls` says otherwise: put TLS in front of it
before it is reached from outside.
