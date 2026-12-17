# History

## <code>imagery_<wbr>history</code>

Find how pictures were made from this machine: drawn, edited, cut out of their background or enlarged. Give a file to learn
how that picture came to be, or search by words, by what was done and by days; with nothing given the newest work is listed.
For a file the first of works made it, and the next ones made the pictures that one began with, back to the first known here.
Each names its model and revision, when, the pictures it began with in sources and those it was saved as in files, where they
lay then; a drawing its prompt, steps and the seed and size of each picture, a cutout its boxes, an enlargement its scale. To do
it again, pass the same to the tool that did it. A source nobody made here, such as a photo, ends the way back; so does one
changed by another program. Old drawings may name no files. The history lies on this machine alone and
keeps the newest 10000 works. Changes nothing.

*read-only · repeat-safe · stays on this machine.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `words` | `string?` | — | `null` | Words the prompt or the name of a file contains, a source or a result, each of them anywhere and in any case, in the language the prompt was written in; any work when not given. |
| `file` | `string?` | — | `null` | The absolute path of a picture this server made, to learn how; it may have been renamed or moved, but a copy another program saved anew is not known. Give it alone. |
| `kind` | `drawing` \| `editing` \| `cutout` \| `enlargement` \| `` | — | `null` | What was done: drawing from words, editing of photos, cutout of a thing from its background, or enlargement; any of them when not given. |
| `since` | `string?` | — | `null` | The first day to look at, such as 2026-12-01; from the beginning when not given. |
| `until` | `string?` | — | `null` | The last day to look at, itself included; to this day when not given. |
| `most` | `integer` | — | `20` | How many works to answer with, the newest ones, 1 to 100; 20 when not given. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "words": {
      "description": "Words the prompt or the name of a file contains, a source or a result, each of them anywhere and in any case, in the language the prompt was written in; any work when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "file": {
      "description": "The absolute path of a picture this server made, to learn how; it may have been renamed or moved, but a copy another program saved anew is not known. Give it alone.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "kind": {
      "description": "What was done: drawing from words, editing of photos, cutout of a thing from its background, or enlargement; any of them when not given.",
      "type": [
        "string",
        "null"
      ],
      "enum": [
        "drawing",
        "editing",
        "cutout",
        "enlargement",
        null
      ],
      "default": null
    },
    "since": {
      "description": "The first day to look at, such as 2026-12-01; from the beginning when not given.",
      "type": [
        "string",
        "null"
      ],
      "format": "date",
      "default": null
    },
    "until": {
      "description": "The last day to look at, itself included; to this day when not given.",
      "type": [
        "string",
        "null"
      ],
      "format": "date",
      "default": null
    },
    "most": {
      "description": "How many works to answer with, the newest ones, 1 to 100; 20 when not given.",
      "type": "integer",
      "default": 20
    }
  }
}
```

</details>

