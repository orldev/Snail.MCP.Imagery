# Batches, search and history

What the MCP server does beyond passing a picture on, and what it keeps on this machine to do it. The parameters are in the
[tool reference](reference/tools/index.md).

## Batches

A batch takes up to 1,000 pictures and gives the server three at a time with the urgency `low`, so the work of other projects goes
between them. Each result has the name of its picture, and folders below a named one are kept. A picture that fails is named in the
answer and does not stop the others; a server that is lost stops the batch. The same call passes over every picture the history
knows as done with the same parameters, when the result is still there and the picture has not changed: that is how a stopped batch goes on.

`imagery_generate_batch` takes a list of `{name, prompt}`, each with a `count`, `seeds`, `width` and `height` of its own when it
needs them. A drawing is passed over when the history knows it by its prompt, size, number or seeds, and its files are still in the
folder under its name; with other seeds or another name it is drawn anew.

## Search and the cache of vectors

A search and the making of vectors send each picture to the server once: the vectors are remembered in
`~/.s3l-mcp-imagery/vectors`, in a file for each folder of pictures. A picture is sent again when its size or the time of its last
change is another, or when the server has another model or revision. The folder cleans itself: every search deletes what nobody has
looked into for 7 days, and pictures that are gone leave with the next new ones. It may be deleted at any time; do it when a new
version of the server prepares pictures differently with the same model.

## History

How every picture was drawn, edited, cut out or enlarged is written to `~/.s3l-mcp-imagery/history`, a small file for each work: its model and
parameters, the files it began with and those it was saved as. A file is known again by its contents after it was moved or renamed, so
`imagery_history` leads from a picture back to the first one it came from. Searches and vectors are not written down: they make no
picture. The history never leaves this machine. The newest 10,000 works are kept, about 40 MB; the oldest leave as new ones
come, and the pictures themselves stay. Any file of the folder, or all of it, may be deleted at any time.
