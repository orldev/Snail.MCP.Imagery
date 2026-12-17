# Cutouts

## <code>imagery_<wbr>remove_<wbr>background</code>

Cut things out of a picture on this machine: take the background away and save what is left as a PNG on
transparency, as large as the picture. Without boxes the subject of the picture is cut out; with boxes the thing
inside each, one file per box. Answers with the paths and a small copy of each on a checkerboard: look at the
edges before calling it good. The picture itself stays as it is, and no file is written over. The Imagery server
does the work in the queue all projects share, so this is a job: past the wait it answers with the running job,
whose resource job://imagery/cutout/&lt;id&gt; carries the result once it ends.

*only adds · every call adds · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `picture` | `string` | yes | — | The absolute path of the PNG, JPEG or WebP file to cut from, up to 50 MB and 50 megapixels. |
| `file` | `string` | yes | — | The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-cut.png; its folder is made when there is none. Several boxes become lemon-cut.png, lemon-cut-2.png and so on. |
| `boxes` | `array?` | — | `null` | Boxes drawn close around the things to cut out, up to 16, each {left, top, right, bottom} as shares of the picture's width and height from 0 to 1; the subject of the picture when not given. Use them for parts, such as the windows of a car, or when the subject found is the wrong one. |
| `withMask` | `boolean` | — | `false` | Save a mask beside each file too, lemon-cut-mask.png: grey, white where the thing is; false when not given. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed, of the purpose subject without boxes or boxes with them; the server's usual one when not given. |
| `urgency` | `low` \| `normal` \| `high` | — | `normal` | Who goes first when several works wait: high when a person waits for this one picture, normal, or low for work nobody waits for; normal when not given. Other projects stand in the same queue: do not ask for many pictures as high. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "picture": {
      "description": "The absolute path of the PNG, JPEG or WebP file to cut from, up to 50 MB and 50 megapixels.",
      "type": "string"
    },
    "file": {
      "description": "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-cut.png; its folder is made when there is none. Several boxes become lemon-cut.png, lemon-cut-2.png and so on.",
      "type": "string"
    },
    "boxes": {
      "description": "Boxes drawn close around the things to cut out, up to 16, each {left, top, right, bottom} as shares of the picture\u0027s width and height from 0 to 1; the subject of the picture when not given. Use them for parts, such as the windows of a car, or when the subject found is the wrong one.",
      "type": [
        "array",
        "null"
      ],
      "items": {
        "type": [
          "object",
          "null"
        ],
        "properties": {
          "left": {
            "type": "number"
          },
          "top": {
            "type": "number"
          },
          "right": {
            "type": "number"
          },
          "bottom": {
            "type": "number"
          }
        },
        "required": [
          "left",
          "top",
          "right",
          "bottom"
        ]
      },
      "default": null
    },
    "withMask": {
      "description": "Save a mask beside each file too, lemon-cut-mask.png: grey, white where the thing is; false when not given.",
      "type": "boolean",
      "default": false
    },
    "model": {
      "description": "The name of a model imagery_models lists as installed, of the purpose subject without boxes or boxes with them; the server\u0027s usual one when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "urgency": {
      "description": "Who goes first when several works wait: high when a person waits for this one picture, normal, or low for work nobody waits for; normal when not given. Other projects stand in the same queue: do not ask for many pictures as high.",
      "type": "string",
      "enum": [
        "low",
        "normal",
        "high"
      ],
      "default": "normal"
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "picture",
    "file"
  ]
}
```

</details>

