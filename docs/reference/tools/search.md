# Search and vectors

## <code>imagery_<wbr>search</code>

Find pictures on this machine by what they show: those that words describe, or those like another picture. Goes through
the files and folders given, compares what is in the pictures and not their names, and answers with the nearest, the most
alike first. There is always a nearest one, so open the first few before you say it is there. The similarity orders the
answers of one search: the right picture has about 0.1 for words and about 0.7 for another picture. Each picture goes to
the Imagery server once, which keeps nothing of it, and its vector is remembered on this machine, for 7 days after the last search of its folder:
the first search of a large folder takes minutes, the next ones a second or two. A stopped search goes on from where it
was. No picture is changed. Beside the queue of drawings, though while a drawing from photos is made it waits for it. This is
a job: past the wait it answers with the running job, whose resource
job://imagery/search/&lt;id&gt; carries the result once it ends.

*read-only · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `pictures` | `array` | yes | — | The absolute paths of the pictures to go through, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 5000 pictures in all. |
| `words` | `string?` | — | `null` | What the picture shows, such as "a red car in front of a garage", up to 1000 characters, of which the first 30 to 50 words count. Any language, and English finds best. Give this or like, not both. |
| `like` | `string?` | — | `null` | The absolute path of a picture to find others like; it is left out of the answer itself. Give this or words, not both. |
| `most` | `integer` | — | `10` | How many of the nearest pictures to answer with, 1 to 100; 10 when not given. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose embedding; the server's usual one when not given. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "pictures": {
      "description": "The absolute paths of the pictures to go through, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 5000 pictures in all.",
      "type": "array",
      "items": {
        "type": "string"
      }
    },
    "words": {
      "description": "What the picture shows, such as \u0022a red car in front of a garage\u0022, up to 1000 characters, of which the first 30 to 50 words count. Any language, and English finds best. Give this or like, not both.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "like": {
      "description": "The absolute path of a picture to find others like; it is left out of the answer itself. Give this or words, not both.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "most": {
      "description": "How many of the nearest pictures to answer with, 1 to 100; 10 when not given.",
      "type": "integer",
      "default": 10
    },
    "model": {
      "description": "The name of a model imagery_models lists as installed with the purpose embedding; the server\u0027s usual one when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "pictures"
  ]
}
```

</details>

## <code>imagery_<wbr>embed</code>

Turn pictures of this machine and texts into vectors and save them in one JSON file, for a program that groups pictures or
searches among them; to find a picture now, imagery_search does it without a file. The file holds model, revision,
dimensions, pictures (file and vector each) and texts (text and vector each). The vectors have the length 1, so the
product of two is how alike they are; only those of one model and revision compare. Vectors made before are remembered, so only
new and changed pictures travel to the server. Answers with the path, the counts and
the pictures that could not be read. No file is written over. This is a job: past the wait it answers with the running
job, whose resource job://imagery/embed/&lt;id&gt; carries the result once it ends.

*only adds · every call adds · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `file` | `string` | yes | — | The absolute path of the .json file to save to, such as /Users/me/pictures/vectors.json; its folder is made when there is none. |
| `pictures` | `array?` | — | `null` | The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 5000 pictures in all; none when not given, and then there are texts. |
| `texts` | `array?` | — | `null` | Texts in any language, up to 64 of up to 1000 characters, each near the pictures it describes; none when not given, and then there are pictures. |
| `model` | `string?` | — | `null` | The name of a model imagery_models lists as installed with the purpose embedding; the server's usual one when not given. |
| `wait` | `integer` | — | `60` | Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "file": {
      "description": "The absolute path of the .json file to save to, such as /Users/me/pictures/vectors.json; its folder is made when there is none.",
      "type": "string"
    },
    "pictures": {
      "description": "The absolute paths of the pictures, or of folders: a folder gives every PNG, JPEG and WebP in it and below. Up to 5000 pictures in all; none when not given, and then there are texts.",
      "type": [
        "array",
        "null"
      ],
      "items": {
        "type": [
          "string",
          "null"
        ]
      },
      "default": null
    },
    "texts": {
      "description": "Texts in any language, up to 64 of up to 1000 characters, each near the pictures it describes; none when not given, and then there are pictures.",
      "type": [
        "array",
        "null"
      ],
      "items": {
        "type": [
          "string",
          "null"
        ]
      },
      "default": null
    },
    "model": {
      "description": "The name of a model imagery_models lists as installed with the purpose embedding; the server\u0027s usual one when not given.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    },
    "wait": {
      "description": "Seconds to wait for the result before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "file"
  ]
}
```

</details>

