<p align="center"><img src="docs/icon.png" width="128" alt="PastTint icon"></p>

# PastTint

**Restores and colours old photos.** For Windows 10/11 (64-bit). Greek and English.

Everything runs on your own computer: no account, no uploads, no subscription. PastTint downloads its AI models once and then works without internet.

| | |
|---|---|
| ![Before and after](docs/screenshots/1-before-after.png) | ![A street in New York about 1900](docs/screenshots/2-street.png) |
| ![Found damage](docs/screenshots/3-repair.png) | ![Crop](docs/screenshots/4-crop.png) |

Photos: Library of Congress.

## What it does

- **Repairs** – finds scratches, creases, tears and dust and fills them in. Paint over what it misses, or rub out what is not damage.
- **Cleans and enlarges** – less grain, scratches and blur with SeedVR2, at the original size or 2× and 4×. Faces and small details are protected from being redrawn.
- **Faces** – makes faces clearer, with a strength slider.
- **Light and contrast** – brings back faded and yellowed prints.
- **Colours** – four styles, colour strength, cooler or warmer.
- **Colour brush** – paint a coat, a wall or the sky in the colour you know it had. The brush stays on the object you started on. Right click picks a colour from the photo.
- **Before and after** – drag the line, or hold Space to see the original.
- **Many photos** – restores the whole list and saves it to a folder.

Opens JPG, PNG, TIFF, BMP and GIF. Saves JPG, PNG and TIFF with the date, place and resolution of the original. The original file is never changed.

## Good to know

- The colours are a guess. The AI knows that grass is green, not which colour a dress had.
- The face step adds detail that is not in the photo. If someone no longer looks like themselves, lower its strength or switch it off.
- Crop away the black and white borders of a scan first (Crop → Remove borders). The colours get better.
- Colour prints from the 60s and 70s that turned magenta are coloured anew. To keep what is left of their own colours, switch Colour off.
- SeedVR2 needs a graphics card with 4 GB or more and a download of 4 to 9.5 GB. PastTint asks first and also works without it. If you have [LocalMind](https://github.com/polemarxos/LocalMind), its models and engine are used from there (CUDA 13 on RTX 50 cards).
- A graphics card with DirectX 12 (NVIDIA, AMD, Intel) makes it much faster. Without one, a photo of 1000 pixels takes one to two minutes.

| Key | |
|---|---|
| Ctrl+O / Ctrl+S | open / save |
| F5 | restore |
| Space (hold) | original |
| Ctrl+Z / Ctrl+Y | undo / redo |
| Wheel, Shift+drag | zoom, move |
| Ctrl+0 / Ctrl+1 | whole photo / 100 % |

## Portable

Everything is in the folder of `PastTint.exe`: `tools` (engines and models: about 1.2 GB, up to 12 GB with SeedVR2) and `settings.json`.

## Licences

PastTint is MIT. It downloads these from their own pages and checks each file's SHA-256:

- [ONNX Runtime](https://github.com/microsoft/onnxruntime) (MIT) and [DirectML](https://www.nuget.org/packages/Microsoft.AI.DirectML) (Microsoft licence)
- [DDColor](https://github.com/piddnad/DDColor) (Apache-2.0), colours
- [Bringing Old Photos Back to Life](https://github.com/microsoft/Bringing-Old-Photos-Back-to-Life) (MIT), scratch detection
- [LaMa](https://github.com/advimman/lama) (Apache-2.0), filling in
- [GFPGAN](https://github.com/TencentARC/GFPGAN) (Apache-2.0; its training photos, FFHQ, are for non-commercial use), faces
- [YuNet](https://huggingface.co/opencv/face_detection_yunet), face detection
- [Real-ESRGAN](https://github.com/xinntao/Real-ESRGAN) (BSD-3-Clause), light cleaning
- [SeedVR2](https://github.com/ByteDance-Seed/SeedVR) (Apache-2.0), cleaning and enlarging
- [stable-diffusion.cpp](https://github.com/leejet/stable-diffusion.cpp) (MIT), runs SeedVR2, with NVIDIA's CUDA files on NVIDIA cards
