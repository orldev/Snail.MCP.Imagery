# How it is built

## The server

It is laid out in layers: `Domain` holds records and what is known without asking anybody, `Application` the queue,
the registry of models and a handler for each kind of work, with what they need of the outside as interfaces in `Ports`, and `Adapters` speak HTTP,
SQLite, SkiaSharp, mflux, `hf` and ONNX Runtime. A new kind of work brings a `WorkTask`, a `WorkHandler` and its
registration in `Extensions`; the queue and its worker do not change.

Cutting out runs in a process of its own, `snail-imagery-server cut <folder>`, which the server starts for each cutout:
a network takes more than 10 GB for a few seconds, and only the end of a process gives all of it back. Each batch of
pictures to turn into vectors has one too, `snail-imagery-server embed <folder>`, and one of texts, `snail-imagery-server embed-text <folder>`.

Downloading and deleting is done by `hf`, the program of Hugging Face that comes with mflux: models share files in the
cache, and it knows which are still needed. The catalog holds each model to one revision. For those that draw
or enlarge it is the one mflux 0.24 asks for, so a new version of mflux is a reason to look at `BuiltInModels` and `ModelFamilies` before updating.

## The MCP server

It has the same layers: the methods of `Tools` only pass a call on, `Application` checks it and does the work,
with the disk, the history and the cache of vectors as interfaces in `Ports`, and `Adapters` hold both. Work that takes time is a
`JobWork`, checked before its job begins.

## Tests and benchmarks

The tests start both programs the way a client does; `SNAIL_IMAGERY_SERVER` and `SNAIL_IMAGERY_HTTP_SERVER` name published ones
to test instead. What a native build gets wrong shows only in a published program, so before a release publish both with
`-r osx-arm64` and test those.

`benchmarks` measures what a search costs on this machine and what a tool costs without the network; the numbers to compare
with lie in `benchmarks/baseline`.
