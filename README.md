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

- **Restores** – Qwen-Image Edit 2511 looks at the whole photo and draws it again without scratches, tears, folds and stains.
- **Colours** – gives black and white and faded photos natural colours, or keeps them black and white. Strength and warmth can be changed afterwards.
- **Brings back the original** – paint over anything the AI changed and that part of the photo returns, in the new tones.
- **Another version** – one more click draws the photo again a little differently.
- **Enlarges** – 2× and 4×, with real detail from SeedVR2.
- **Colour brush** – paint a coat, a wall or the sky in the colour you know it had. Right click picks a colour from the photo.
- **Before and after** – drag the line, or hold Space to see the original.
- **Many photos** – restores the whole list and saves it to a folder.

Opens JPG, PNG, TIFF, BMP and GIF. Saves JPG, PNG and TIFF with the date, place and resolution of the original. The original file is never changed.

## Good to know

- The whole photo is drawn again. Faces can look a little different and small things can change, so compare with the original before you share it.
- The colours are a guess. The AI knows that grass is green, not which colour a dress had.
- It needs a graphics card with 8 GB or more, best NVIDIA with 12 GB or more and 32 GB of RAM.
- The models are a download of 20 to 28 GB, plus 4 to 9 GB for large results. If you have [LocalMind](https://github.com/polemarxos/LocalMind), its models and its engine are used from there (CUDA 13 on RTX 50 cards).
- Crop away the black and white borders of a scan first (Crop → Remove borders).

| Key | |
|---|---|
| Ctrl+O / Ctrl+S | open / save |
| F5 | restore |
| Space (hold) | original |
| Ctrl+Z / Ctrl+Y | undo / redo |
| Wheel, Shift+drag | zoom, move |
| Ctrl+0 / Ctrl+1 | whole photo / 100 % |

## Portable

Everything is in the folder of `PastTint.exe`: `tools` (engine and models) and `settings.json`.

## Licences

PastTint is MIT. It downloads these from their own pages and checks each file's SHA-256:

- [Qwen-Image Edit 2511](https://huggingface.co/Qwen/Qwen-Image-Edit-2511) and [Qwen2.5-VL](https://huggingface.co/Qwen/Qwen2.5-VL-7B-Instruct) (Apache-2.0), with the [Lightning LoRA](https://huggingface.co/lightx2v/Qwen-Image-Edit-2511-Lightning) (Apache-2.0)
- [SeedVR2](https://github.com/ByteDance-Seed/SeedVR) (Apache-2.0), detail in large results
- [stable-diffusion.cpp](https://github.com/leejet/stable-diffusion.cpp) (MIT), runs the models, with NVIDIA's CUDA files on NVIDIA cards
