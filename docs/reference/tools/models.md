# Models

## <code>imagery_<wbr>models</code>

List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures
from words, editing photos, cutting out the subject, cutting out things in boxes, enlarging pictures, or embedding,
which is what a search goes by), its license, what it takes on the server's disk,
how far an installation is, when it last worked, for which projects (usedBy) and which programs run the same files
past the server (sharedWith). unusedSince marks a model nobody needed for a month, and unusedBytes says what deleting
all of those frees: tell the person when it is much, and delete one only when they say so. unlisted names weights on the
server's disk that are of no model here: imagery_model_add can put one on the list. Changes nothing.

*read-only · repeat-safe · may reach outside services.*

Takes no parameters.

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {}
}
```

</details>

## <code>imagery_<wbr>model_<wbr>add</code>

Put a model of Hugging Face on the list of the Imagery server, so imagery_model_install can download it and calls can name it.
For models that draw from words or edit photos and that mflux runs: those it knows itself and whole models made from them, not
adapters (LoRA). The server looks the model up and answers with the name it got, its size and its license; nothing is downloaded
yet. Refused with type license when products may not use it, and with arguments when the server cannot run it: the hint then names
the models it can. A model already there is answered as it is. imagery_model_remove takes an added one off the list again.

*only adds · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `repository` | `string` | yes | — | The model's repository at huggingface.co, as owner/name, such as Tongyi-MAI/Z-Image. |
| `purpose` | `drawing` \| `editing` \| `` | — | `null` | What to use it for, drawing or editing; what the model does when not given, and drawing for one that does both. |
| `baseModel` | `string?` | — | `null` | The model it was made from, such as z-image-turbo, when its page does not say so itself; a refusal names those there are. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "repository": {
      "description": "The model\u0027s repository at huggingface.co, as owner/name, such as Tongyi-MAI/Z-Image.",
      "type": "string"
    },
    "purpose": {
      "description": "What to use it for, drawing or editing; what the model does when not given, and drawing for one that does both.",
      "type": [
        "string",
        "null"
      ],
      "enum": [
        "drawing",
        "editing",
        null
      ],
      "default": null
    },
    "baseModel": {
      "description": "The model it was made from, such as z-image-turbo, when its page does not say so itself; a refusal names those there are.",
      "type": [
        "string",
        "null"
      ],
      "default": null
    }
  },
  "required": [
    "repository"
  ]
}
```

</details>

## <code>imagery_<wbr>model_<wbr>install</code>

Download a model to the Imagery server, so calls can name it. Up to gigabytes that take minutes, so this is a
job: past the wait it answers with the running job, whose resource job://imagery/install/&lt;id&gt; carries the result once
it ends. The download goes on at the server whatever happens to this call, and asking for the same model again
joins it. imagery_model_remove stops it.

*only adds · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `name` | `string` | yes | — | The name of a model imagery_models lists; its bytes say what it will take on the server's disk. |
| `wait` | `integer` | — | `60` | Seconds to wait for the download before answering with the running job; 60 when not given, 0 answers at once. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "name": {
      "description": "The name of a model imagery_models lists; its bytes say what it will take on the server\u0027s disk.",
      "type": "string"
    },
    "wait": {
      "description": "Seconds to wait for the download before answering with the running job; 60 when not given, 0 answers at once.",
      "type": "integer",
      "default": 60
    }
  },
  "required": [
    "name"
  ]
}
```

</details>

## <code>imagery_<wbr>model_<wbr>remove</code>

Delete a model from the Imagery server's disk, or stop its download. A model others use is refused with type
inUse and their names: show them to the person and ask before anything else. A removed model has to be downloaded
again before anybody works with it.

*may overwrite or delete · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `name` | `string` | yes | — | The name of the model to delete, as imagery_models lists it. |
| `evenIfUsed` | `boolean` | — | `false` | Delete it although others use it, which breaks them until it is installed again; true only after a person has seen who they are and said so, false when not given. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "name": {
      "description": "The name of the model to delete, as imagery_models lists it.",
      "type": "string"
    },
    "evenIfUsed": {
      "description": "Delete it although others use it, which breaks them until it is installed again; true only after a person has seen who they are and said so, false when not given.",
      "type": "boolean",
      "default": false
    }
  },
  "required": [
    "name"
  ]
}
```

</details>

