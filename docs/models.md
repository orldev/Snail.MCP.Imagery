# The models

| Name | Model | For | License | On the disk |
| --- | --- | --- | --- | --- |
| `flux2-klein-4b` | FLUX.2 klein 4B | drawing | Apache-2.0 | 16 GB |
| `z-image-turbo` | Z-Image Turbo | drawing | Apache-2.0 | 33 GB |
| `qwen-image-edit-2511` | Qwen-Image-Edit 2511 with the 8-step Lightning adapter | drawing from photos | Apache-2.0 | 59 GB |
| `birefnet` | BiRefNet | the subject | MIT | 1 GB |
| `birefnet-lite` | BiRefNet lite, faster and rougher | the subject | MIT | 0.2 GB |
| `sam-vit-b` | Segment Anything ViT-B | boxes | Apache-2.0 | 0.4 GB |
| `seedvr2-3b` | SeedVR2 3B | larger pictures | Apache-2.0 | 7 GB |
| `siglip2-base-224` | SigLIP 2 base, 224 pixels, with the half that reads words | vectors | Apache-2.0 | 0.9 GB |

A model has to be installed before it is used, the default ones too: `imagery_model_install` with its name, or
`PUT /models/birefnet`. Either needs a key with `CanManageModels` ([Keys](server.md#keys)).

## Adding more

More models that draw from words or photos can be added while the server runs, with `imagery_model_add` or `POST /models`, and are then
installed like the others. The server asks Hugging Face and takes a model when

- its license is open to products, and so is that of the model it was made from;
- it is of a family mflux 0.24 knows, itself or made from one: FLUX.2 klein 4B and its base, Z-Image and Turbo, Qwen-Image, Qwen-Image-Edit,
  ERNIE-Image and Turbo, MOSS-Image, Boogu-Image Turbo, Ming-Image Design;
- it is whole, with every folder of its family, and not packed for another program. Adapters (LoRA) cannot be added.

It stays at the revision it was added at. A family mflux learns later is a line in `ModelFamilies`; models that cut out, enlarge or make
vectors need code of their own. An added model leaves the list when it is removed.

## Removing

The weights lie in the Hugging Face cache of the Mac, which other programs use too. The server sees who draws through
it; the programs that take the files past it have to be named in `Neighbours`. A model is not removed while work
waits for it. It takes `evenIfUsed` when a neighbour runs it, when another client used it within 30 days, or when it is
a default one. Nothing is ever removed by itself: `unusedSince` marks an installed model nobody needed for 30 days, never a default
one or one a neighbour runs, and a person decides.

## Time and memory

Measured on an M5 Pro with 64 GB.

Drawing from photos is slow and large: one picture of a megapixel from one photo took 5 minutes and 16 seconds and 63 GB at
its peak. Nothing else of the queue is done meanwhile, and more photos and more pixels take longer.

Making pictures larger, by the size of the result: 1.7 megapixels took 22 seconds and 10 GB, 7
megapixels 86 seconds and 12 GB, 16.8 megapixels, which is the most, 209 seconds and 18 GB.

Turning pictures into vectors: 64 small pictures took 2 seconds, one 0.2 seconds, and 12 photos of 37
megapixels 3.3 seconds, with 0.7 GB for the small ones. One text took 0.4 seconds and 64 took 0.8, with 2 GB.
