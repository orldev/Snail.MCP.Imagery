# Batches

## <code>imagery_<wbr>generate_<wbr>batch</code>

Draw many pictures, each from a prompt of its own, in one call, and save them as PNG in one folder under the names given. For
variants of a single prompt imagery_generate is enough. About 10 seconds a picture, one after another: draw one or two first
to settle the style, and say the same style in every prompt, for no drawing knows of the others. One that fails does not stop
the rest. Answers with how many were made, skipped and failed, the first 50 results with their names and seeds, why the first
failed, and small copies of up to 8 of them, named in shown. The same call later passes over every drawing that is there under
its name with the same prompt and size, so a stopped batch goes on from where it was; to have one drawn anew, give it seeds or
another name. No file is written over. This is a job: past the wait it answers with the running job, whose resource
job://imagery/generate/&lt;id&gt; carries the result once it ends, and imagery_cancel stops it.

*only adds · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `drawings` | `array` | yes | — | The drawings, 1 to 200, each {name, prompt}: name is that of its file in folder, such as lemon or fruit/lemon, each its own; prompt is the picture in words, up to 8000 characters. A drawing may have count, seeds, width and height too, which then hold for it alone; seeds draw one picture each, and the same seed the same picture. |
| `folder` | `string` | yes | — | The absolute path of the folder to save to, such as /Users/me/pictures/fruit; made when there is none. Several pictures of one drawing become lemon.png, lemon-2.png and so on. |
| `width` | `integer` | — | `1024` | Width of each picture in pixels: a multiple of 16 from 256 to 2048; 1024 when not given. |
| `height` | `integer` | — | `1024` | Height of each picture in pixels: a multiple of 16 from 256 to 2048; 1024 when not given. |
| `count` | `integer` | — | `1` | How many pictures of each drawing, 1 to 8, each from a seed of its own; 1 when not given. |
| `steps` | `integer?` | — | `null` | Steps of the model, 1 to 50; the model's own number when not given, which is right for a distilled model. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose drawing; the server's usual one when not given. |
| `urgency` | `low` \| `normal` \| `high` | — | `low` | Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "drawings": {
      "description": "The drawings, 1 to 200, each {name, prompt}: name is that of its file in folder, such as lemon or fruit/lemon, each its own; prompt is the picture in words, up to 8000 characters. A drawing may have count, seeds, width and height too, which then hold for it alone; seeds draw one picture each, and the same seed the same picture.",
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "name": {
            "type": "string"
          },
          "prompt": {
            "type": "string"
          },
          "count": {
            "type": [
              "integer",
              "null"
            ],
            "default": null
          },
          "seeds": {
            "type": [
              "array",
              "null"
            ],
            "items": {
              "type": "integer"
            },
            "default": null
          },
          "width": {
            "type": [
              "integer",
              "null"
            ],
            "default": null
          },
          "height": {
            "type": [
              "integer",
              "null"
            ],
            "default": null
          }
        },
        "required": [
          "name",
          "prompt"
        ]
      }
    },
    "folder": {
      "description": "The absolute path of the folder to save to, such as /Users/me/pictures/fruit; made when there is none. Several pictures of one drawing become lemon.png, lemon-2.png and so on.",
      "type": "string"
    },
    "width": {
      "description": "Width of each picture in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.",
      "type": "integer",
      "default": 1024
    },
    "height": {
      "description": "Height of each picture in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.",
      "type": "integer",
      "default": 1024
    },
    "count": {
      "description": "How many pictures of each drawing, 1 to 8, each from a seed of its own; 1 when not given.",
      "type": "integer",
      "default": 1
    },
    "steps": {
      "description": "Steps of the model, 1 to 50; the model\u0027s own number when not given, which is right for a distilled model.",
      "type": [
        "integer",
        "null"
      ],
      "default": null
    },
    "model": {
      "description": "The name of a model imagery_models lists as installed with the purpose drawing; the server\u0027s usual one when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "urgency": {
      "description": "Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch.",
      "type": "string",
      "enum": [
        "low",
        "normal",
        "high"
      ],
      "default": "low"
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "drawings",
    "folder"
  ]
}
```

</details>

## <code>imagery_<wbr>remove_<wbr>background_<wbr>batch</code>

Cut the subject out of many pictures of this machine in one call: names files or whole folders and saves each subject as
a PNG on transparency in one folder, each in about 7 seconds. For things in boxes, imagery_remove_background takes one
picture at a time. A picture that fails does not stop the others. Answers with how many were made, skipped and failed, the first 50 results with their
pictures, why the first failed, and small copies of up to 8 of them, named in shown: look at the edges of these before
calling the batch good. The same call later passes over every picture that is done and has not changed, so a stopped batch
goes on from where it was. No picture is changed and no file is written over. This is a job: past the wait it answers with the
running job, whose resource job://imagery/cutout/&lt;id&gt; carries the result once it ends, and imagery_cancel stops it.

*only adds · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `pictures` | `array` | yes | — | The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 1000 pictures in all. |
| `folder` | `string` | yes | — | The absolute path of the folder to save to, such as /Users/me/pictures/cut; made when there is none. Each result has the name of its picture, and the folders below a named one are kept. Not the folder the pictures lie in; one below it is fine, and what is in it is not taken for pictures. |
| `withMask` | `boolean` | — | `false` | Save a mask beside each file too, lemon-mask.png beside lemon.png: grey, white where the thing is; false when not given. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose subject; the server's usual one when not given. |
| `urgency` | `low` \| `normal` \| `high` | — | `low` | Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "pictures": {
      "description": "The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 1000 pictures in all.",
      "type": "array",
      "items": {
        "type": "string"
      }
    },
    "folder": {
      "description": "The absolute path of the folder to save to, such as /Users/me/pictures/cut; made when there is none. Each result has the name of its picture, and the folders below a named one are kept. Not the folder the pictures lie in; one below it is fine, and what is in it is not taken for pictures.",
      "type": "string"
    },
    "withMask": {
      "description": "Save a mask beside each file too, lemon-mask.png beside lemon.png: grey, white where the thing is; false when not given.",
      "type": "boolean",
      "default": false
    },
    "model": {
      "description": "The name of a model imagery_models lists as installed with the purpose subject; the server\u0027s usual one when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "urgency": {
      "description": "Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch.",
      "type": "string",
      "enum": [
        "low",
        "normal",
        "high"
      ],
      "default": "low"
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "pictures",
    "folder"
  ]
}
```

</details>

## <code>imagery_<wbr>enlarge_<wbr>batch</code>

Make many pictures of this machine 2 to 4 times larger in one call: names files or whole folders and saves the larger ones
as PNG in one folder. Each takes from 15 seconds to 4 minutes, one after another, so count the pictures first and tell the
person when it will be hours. What imagery_enlarge says of made up details and of transparency holds for each. A picture that
fails does not stop the others. Answers with how many were made, skipped and failed, the first 50 results with their
pictures, why the first failed, and small copies of up to 8 of them, named in shown. The same call later passes over every
picture that is done and has not changed, so a stopped batch goes on from where it was. No picture is changed and no file is
written over. This is a job: past the wait it answers with the running job, whose resource job://imagery/enlarge/&lt;id&gt; carries
the result once it ends, and imagery_cancel stops it.

*only adds · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `pictures` | `array` | yes | — | The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 1000 pictures in all. |
| `folder` | `string` | yes | — | The absolute path of the folder to save to, such as /Users/me/pictures/cut; made when there is none. Each result has the name of its picture, and the folders below a named one are kept. Not the folder the pictures lie in; one below it is fine, and what is in it is not taken for pictures. |
| `scale` | `integer` | — | `2` | How many times longer each side becomes, 2 to 4; 2 when not given. The larger picture has at most 16777216 pixels, as many as 4096 by 4096. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose enlarging; the server's usual one when not given. |
| `urgency` | `low` \| `normal` \| `high` | — | `low` | Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "pictures": {
      "description": "The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 1000 pictures in all.",
      "type": "array",
      "items": {
        "type": "string"
      }
    },
    "folder": {
      "description": "The absolute path of the folder to save to, such as /Users/me/pictures/cut; made when there is none. Each result has the name of its picture, and the folders below a named one are kept. Not the folder the pictures lie in; one below it is fine, and what is in it is not taken for pictures.",
      "type": "string"
    },
    "scale": {
      "description": "How many times longer each side becomes, 2 to 4; 2 when not given. The larger picture has at most 16777216 pixels, as many as 4096 by 4096.",
      "type": "integer",
      "default": 2
    },
    "model": {
      "description": "The name of a model imagery_models lists as installed with the purpose enlarging; the server\u0027s usual one when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "urgency": {
      "description": "Who goes first when several works wait: low lets all other waiting work go before each next picture, normal takes its turn with it, high goes before it; low when not given. Other projects stand in the same queue: leave it low unless a person waits for the whole batch.",
      "type": "string",
      "enum": [
        "low",
        "normal",
        "high"
      ],
      "default": "low"
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "pictures",
    "folder"
  ]
}
```

</details>

