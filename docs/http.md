# The HTTP API

For programs that ask the server themselves. One in C# has it easier with the client library,
[Snail.Toolkit.Imagery](https://github.com/orldev/Snail.Toolkit.Imagery).

Every address but `/health` needs `Authorization: Bearer <key>`. A client sees its own work and nobody else's.

| Address | What it does |
| --- | --- |
| `PUT /drawings/{id}` | asks for a drawing under an id (a GUID) the client picks; the same again finds the first one. JSON to draw from words; a form to draw from photos: `request` (JSON) and 1 to 3 files `photo`, each within the limits of a picture to cut |
| `GET /drawings/{id}?wait=50` | where it stands; holds the answer up to `wait` seconds until that changes |
| `GET /drawings/{id}/pictures/{n}` | a picture, PNG; with `/preview` a small JPEG |
| `DELETE /drawings/{id}` | removes it: out of the queue, off the engine or off the disk |
| `PUT /cutouts/{id}` | asks for a cutout: a form of two parts, `request` (JSON) and `picture` (PNG, JPEG or WebP, up to 50 MB and 50 megapixels) |
| `GET /cutouts/{id}?wait=50` | where it stands, the same way |
| `GET /cutouts/{id}/silhouettes/{n}` | a thing on transparency, PNG; `/mask` is its grey mask, `/preview` a small JPEG |
| `DELETE /cutouts/{id}` | removes it, the same way |
| `PUT /enlargements/{id}` | asks for a larger picture: a form of two parts, `request` (JSON, `scale` from 2 to 4) and `picture`, within the same limits; the result is at most 4096x4096 pixels |
| `GET /enlargements/{id}?wait=50` | where it stands, the same way |
| `GET /enlargements/{id}/picture` | the larger picture, PNG; with `/preview` a small JPEG |
| `DELETE /enlargements/{id}` | removes it, the same way |
| `POST /embeddings` | turns 1 to 64 pictures into vectors and answers with them: a form with a file `picture` for each, up to 50 MB together, and `request` (JSON, `model`) when the model is not the usual one |
| `POST /embeddings` | with JSON (`texts`, 1 to 64 of up to 1000 characters, `model`) does the same for words, so that a text finds the pictures it describes |
| `GET /models` | the models, installed or not: their size, how far an installation is, who uses them, since when nobody does |
| `GET /models/unlisted` | weights in the cache that are of no model on the list |
| `POST /models` | puts a model of Hugging Face on the list: JSON with `repository`, and `purpose` and `baseModel` when they are not plain from its page |
| `GET /models/{name}?wait=50` | one model; holds the answer up to `wait` seconds until its installation ends |
| `PUT /models/{name}` | downloads it; the same again finds the download under way |
| `DELETE /models/{name}` | deletes it or stops its download; one others use needs `?evenIfUsed=true` |
| `GET /status` | version with its commit, engine, how many wait, free disk space |
| `GET /health` | `ok` while the server runs |

## Examples

```bash
curl -X PUT "$address/drawings/$(uuidgen)" -H "Authorization: Bearer $key" -d '{"prompt": "a lemon on a blue plate"}'

curl -X PUT "$address/drawings/$(uuidgen)" -H "Authorization: Bearer $key" \
  -F 'request={"prompt": "The car of the first photo on the road of the second"};type=application/json' -F photo=@car.jpg -F photo=@road.jpg

curl -X PUT "$address/cutouts/$(uuidgen)" -H "Authorization: Bearer $key" \
  -F 'request={"boxes": [{"left": 0.3, "top": 0.2, "right": 0.5, "bottom": 0.4}]};type=application/json' -F picture=@car.jpg

curl -X PUT "$address/enlargements/$(uuidgen)" -H "Authorization: Bearer $key" \
  -F 'request={"scale": 4};type=application/json' -F picture=@car.jpg

curl -X POST "$address/embeddings" -H "Authorization: Bearer $key" -F picture=@car.jpg -F picture=@road.jpg

curl -X POST "$address/embeddings" -H "Authorization: Bearer $key" -d '{"texts": ["a red car", "дорога в горах"]}'
```

## Drawings

`width` and `height` may be left out: from words alone a side is then 1024, from photos the picture keeps the shape of the
first one. A photo of another shape than the picture is laid on a white sheet of that shape: mflux would stretch it.

## Cutouts

Without boxes the subject of the picture is cut out; with them each box gives a silhouette under its number, unless
there is nothing in it. `coverage` says how much of the box is filled and `sureness` how sure the model is. Every file is
as large as the picture, turned the right way up.

## Enlargements

An enlargement keeps the shape of the picture and draws sharper what is in it. What the small picture does not show is
made up: lettering too small to read becomes other letters. What was transparent comes back on white, and an odd side
loses its last row.

## Vectors

The vectors come as `embeddings`, in the order of the files: `number` from 1, and a `vector` of `dimensions` numbers and of
length 1, so the product of two says how alike the pictures are. A file that is no picture, a damaged one or one past the
limits has an empty `vector` and its own `failure`; the others are not held up by it. Compare only vectors of one `model`
and `revision`. Nothing of a batch is kept.

Words give such vectors too, near those of the pictures they describe: to find pictures by words, take the pictures whose product
with the words is the largest. It is far smaller than between two pictures, about 0.1 for the right picture where two pictures of
one set have 0.7, so a bound found for pictures does not fit words. Any language will do, and English finds best: among 136
drawings of dishes the name put the right one among the first five 130 times in English and 113 times in Russian. Capitals make
no difference, and the first 30 to 50 words are read. One empty or too long text refuses the whole batch.

A batch does not stand in the queue: it is answered at once while the server draws from words, cuts out or enlarges.
Batches go one at a time, and a drawing from photos takes all the memory, so a batch waits until it is done. After 50
seconds of that the answer is 503 with the type `busy`: ask again, as the C# client does by itself.

## The queue

One piece of work is done at a time, for every client together. The queue survives a restart: work that was in the middle is done
again, and given up after three interruptions.

Work of the urgency `high` goes before the rest. It does not wait for a drawing from photos or an enlargement of a lower urgency
either: that one is stopped, goes back into the queue and begins anew. It gives way twice at most and is then left to end.

Pictures are kept for `KeptFor` after the work is finished and then deleted with it, unless the client removes them
before. What a client sent is deleted as soon as its work is finished. The server looks every ten minutes.

## History

The server keeps no history: a finished drawing is forgotten with its pictures, its prompt too. A client that wants to know later what a
picture was made of keeps that itself, as `s3l-mcp-imagery` does and `IHistoryStore` of the C# client lets any program do. A picture carries the
id of its drawing in a text chunk of the PNG and nothing else, so one handed on gives away no words.

## Errors

An error is always `{"error": …, "hint": …, "type": …}`: what went wrong, what to do about it and a word to branch on.
