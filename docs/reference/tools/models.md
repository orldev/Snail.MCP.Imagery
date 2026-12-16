# Models

## <code>imagery_<wbr>models</code>

List the models the Imagery server can run, installed or not: what each is for (purpose: drawing pictures
from words, editing photos, cutting out the subject, cutting out things in boxes, enlarging pictures, or embedding,
which is what a search goes by), its license, what it takes on the server's disk,
how far an installation is, when it last worked, for which projects (usedBy) and which programs run the same files
past the server (sharedWith). Changes nothing.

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

