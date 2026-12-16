# Pictures

## <code>imagery_<wbr>generate</code>

Draw pictures from words on the Imagery server and save them as PNG files on this machine. Answers with the paths
and a small copy of each picture to look at; a file that is already there is never written over, the next free
name is taken. The work of all projects waits in one line, and each picture takes the graphics chip a while, so
this is a job: past the wait it answers with the running job, whose resource job://imagery/generate/&lt;id&gt; carries
the result once it ends. Draw variants with count, then repeat the chosen one at another size or prompt by its seed.

*only adds · every call adds · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `prompt` | `string` | yes | — | The picture in words, up to 8000 characters: the subject, the setting, the light, the style. Say what is there, not what is not: the model has no negative prompt. |
| `file` | `string` | yes | — | The absolute path of the .png file to save to, such as /Users/me/pictures/lemon.png; its folder is made when there is none. Several pictures become lemon.png, lemon-2.png and so on. |
| `width` | `integer` | — | `1024` | Width in pixels: a multiple of 16 from 256 to 2048; 1024 when not given. |
| `height` | `integer` | — | `1024` | Height in pixels: a multiple of 16 from 256 to 2048; 1024 when not given. |
| `count` | `integer` | — | `1` | How many pictures of the same prompt, 1 to 8, each from a seed of its own; 1 when not given. |
| `seeds` | `array?` | — | `null` | The seeds to draw from, one picture each, up to 8: the same seed, prompt, size, steps and model draw the same picture again. New ones are picked when not given. |
| `steps` | `integer?` | — | `null` | Steps of the model, 1 to 50; the model's own number when not given, which is right for a distilled model. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose drawing; the server's usual one when not given. |
| `urgency` | `low` \| `normal` \| `high` | — | `high` | Who goes first when several works wait: high when a person waits, normal, or low for work nobody waits for; high when not given. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "prompt": {
      "description": "The picture in words, up to 8000 characters: the subject, the setting, the light, the style. Say what is there, not what is not: the model has no negative prompt.",
      "type": "string"
    },
    "file": {
      "description": "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon.png; its folder is made when there is none. Several pictures become lemon.png, lemon-2.png and so on.",
      "type": "string"
    },
    "width": {
      "description": "Width in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.",
      "type": "integer",
      "default": 1024
    },
    "height": {
      "description": "Height in pixels: a multiple of 16 from 256 to 2048; 1024 when not given.",
      "type": "integer",
      "default": 1024
    },
    "count": {
      "description": "How many pictures of the same prompt, 1 to 8, each from a seed of its own; 1 when not given.",
      "type": "integer",
      "default": 1
    },
    "seeds": {
      "description": "The seeds to draw from, one picture each, up to 8: the same seed, prompt, size, steps and model draw the same picture again. New ones are picked when not given.",
      "type": [
        "array",
        "null"
      ],
      "items": {
        "type": "integer"
      },
      "default": null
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
      "description": "Who goes first when several works wait: high when a person waits, normal, or low for work nobody waits for; high when not given.",
      "type": "string",
      "enum": [
        "low",
        "normal",
        "high"
      ],
      "default": "high"
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "prompt",
    "file"
  ]
}
```

</details>

