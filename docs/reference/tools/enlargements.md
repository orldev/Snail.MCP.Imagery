# Enlargements

## <code>imagery_<wbr>enlarge</code>

Make a picture of this machine 2 to 4 times larger on the Imagery server, its details drawn sharper by a model, and save
it as a PNG. Answers with the path, the size and a small copy; the picture itself stays as it is and no file is written
over. What the small picture does not show is made up: lettering too small to read becomes other letters. What is
transparent comes back on white. Takes from 15 seconds to 4 minutes, more the larger the result, in the queue all projects
share, so this is a job: past the wait it answers with the running job, whose resource job://imagery/enlarge/&lt;id&gt;
carries the result once it ends.

*only adds · every call adds · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `picture` | `string` | yes | — | The absolute path of the PNG, JPEG or WebP file to enlarge, up to 50 MB. |
| `file` | `string` | yes | — | The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-large.png; its folder is made when there is none. |
| `scale` | `integer` | — | `2` | How many times longer each side becomes, 2 to 4; 2 when not given. The larger picture has at most 16777216 pixels, as many as 4096 by 4096. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose enlarging; the server's usual one when not given. |
| `urgency` | `low` \| `normal` \| `high` | — | `normal` | Who goes first when several works wait: high when a person waits for this one picture, normal, or low for work nobody waits for; normal when not given. Other projects stand in the same queue: do not ask for many pictures as high. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "picture": {
      "description": "The absolute path of the PNG, JPEG or WebP file to enlarge, up to 50 MB.",
      "type": "string"
    },
    "file": {
      "description": "The absolute path of the .png file to save to, such as /Users/me/pictures/lemon-large.png; its folder is made when there is none.",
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

