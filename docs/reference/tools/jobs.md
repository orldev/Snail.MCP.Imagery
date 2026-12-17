# Jobs

## <code>imagery_<wbr>cancel</code>

Stop a running job of this server, a drawing, an edit, a cutout, an enlargement, a search or an embedding, by the job
resource its tool answered with: its work leaves the queue of the Imagery server or stops there, and others get their turn.
Answers with the state the job ended in: cancelled, or succeeded or failed when it ended before. What it saved already
stays. A download of a model is stopped with imagery_model_remove instead.

*may overwrite or delete · repeat-safe · may reach outside services.*

| Parameter | Type | Required | Default | Description |
| --- | --- | --- | --- | --- |
| `job` | `string` | yes | — | The job's resource, job://imagery/&lt;kind&gt;/&lt;id&gt;, the uri its tool answered with. |

<details><summary>JSON Schema</summary>

```json
{
  "type": "object",
  "properties": {
    "job": {
      "description": "The job\u0027s resource, job://imagery/\u003Ckind\u003E/\u003Cid\u003E, the uri its tool answered with.",
      "type": "string"
    }
  },
  "required": [
    "job"
  ]
}
```

</details>

