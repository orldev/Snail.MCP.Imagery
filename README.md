# Snail.MCP.Imagery

An MCP server that draws, edits, enlarges, cuts out and finds pictures on a Mac of your own, with open models instead of a
cloud service. What it makes is saved as files beside the agent, which is shown small copies to judge by.

It is two programs:

- **`s3l-mcp-imagery`** (`src/Mcp`) is the MCP server. It runs beside the agent, passes the work on and saves the pictures here.
- **`snail-imagery-server`** (`src/Server`) runs on the Mac with the models and answers over HTTP. It keeps one queue for every
  project and does one thing at a time, since one picture can take all the memory of the graphics chip. It draws and enlarges
  through [mflux](https://github.com/filipstrand/mflux) and cuts out through [ONNX Runtime](https://onnxruntime.ai).

Both may run on the same Mac. Other programs use the server too, through its C# client
[Snail.Toolkit.Imagery](https://github.com/orldev/Snail.Toolkit.Imagery) or [plain HTTP](docs/http.md).

## What an agent can do with it

| Ask for | Tools |
| --- | --- |
| a picture from words, or a new one from 1 to 3 photos | `imagery_generate`, `imagery_edit` |
| the subject of a picture, or the things in boxes, without the background | `imagery_remove_background` |
| a picture 2 to 4 times larger | `imagery_enlarge` |
| the same for a long list or whole folders, going on where it stopped | `imagery_generate_batch`, `imagery_remove_background_batch`, `imagery_enlarge_batch` |
| the pictures on this machine that words describe or that are like another one | `imagery_search`, `imagery_embed` |
| how a picture was made, step by step back to the first | `imagery_history` |
| the models: which there are, adding, installing and removing them | `imagery_models`, `imagery_model_add`, `imagery_model_install`, `imagery_model_remove` |
| whether the server answers, and stopping a job | `imagery_diagnose`, `imagery_cancel` |

Every parameter is in the [tool reference](docs/reference/tools/index.md). Three things hold for all of them:

- **No file is written over.** When the name is taken, the next free one is used.
- **Long work is a job.** Past the wait a tool answers with the resource `job://imagery/<kind>/<id>`, which carries the result.
- **A picture from words takes seconds, one from photos about five minutes** and 63 GB of memory at its peak:
  [time and memory](docs/models.md#time-and-memory).

## Getting started

You need the [.NET SDK](https://dotnet.microsoft.com/download) that `global.json` names, and for the server a Mac with Apple
silicon and mflux.

**1. Start the server** on the Mac with the models, with a key for this client: [The server](docs/server.md).

**2. Install the MCP server** beside the agent. From a clone of this repository:

```bash
dotnet publish src/Mcp -c Release -r osx-arm64 -p:SnailMcpInstall=true
```

**3. Tell it where the server is**, in `~/.config/s3l-mcp-imagery/config.json`, readable by its owner alone (`chmod 600`):

```json
{ "Address": "http://mini:11540", "ApiKey": "the key the server gave this client" }
```

The variables `SNAIL_MCP_IMAGERY_ADDRESS` and `SNAIL_MCP_IMAGERY_API_KEY` say the same and win over the file.

**4. Add it to the agent**, here Claude Code:

```bash
claude mcp add -s user s3l-mcp-imagery -- ~/.s3l-mcp/Snail.MCP.Imagery/current/Snail.MCP.Imagery
```

**5. Install a model** and draw. Ask the agent to run `imagery_diagnose`, then to install `flux2-klein-4b` (16 GB), then for a picture.

## What it keeps on this machine

| Folder | Holds | Cleans itself |
| --- | --- | --- |
| `~/.s3l-mcp-imagery/history` | how each picture was made: prompt, model, parameters, files | the newest 10,000 works stay |
| `~/.s3l-mcp-imagery/vectors` | what a search learned about your pictures | after 7 days without a look |

Either may be deleted at any time; the pictures themselves are never touched. The server forgets a finished picture after a day.

## Documentation

- [The server](docs/server.md): installing, starting at login, keys, every setting
- [The models](docs/models.md): which there are, their licenses, adding and removing, time and memory
- [Batches, search and history](docs/batches-search-history.md): how a stopped batch goes on, when a picture is sent again
- [The HTTP API](docs/http.md): every address, with examples
- [How it is built](docs/architecture.md): the layers, the tests, the benchmarks
- [The tool reference](docs/reference/tools/index.md): written from the server itself

## Building

```bash
dotnet build
dotnet test
```

Built on [Snail.Sdk](https://github.com/orldev/Snail.Sdk), which brings the rules, the packaging and the shared workflows.
[MIT](LICENSE).
