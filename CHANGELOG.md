# Changelog

## 2.0.3

- The settings show every file of the chosen model: where it is used from (PastTint, LocalMind or ZoomClear), or how much has to be downloaded.

## 2.0.2

- The settings have a choice of AI model: the default for the graphics card (Qwen-Image Edit 2511 from 12 GB), or the lighter Qwen-Image 2.1.

## 2.0.1

- At the start PastTint shows the files that earlier versions downloaded and that are no longer needed (about 1.2 GB), and deletes them when you agree.

## 2.0.0

- New way to restore: Qwen-Image Edit 2511 (Qwen-Image 2.1 on cards with less than 12 GB) looks at the whole photo and draws it again. No smudges, half-filled tears or patchy colours. The old step-by-step repair is gone.
- A brush brings back the original wherever the AI changed something it should not have.
- "Another version" draws the same photo once more, a little differently.
- Models and engine of LocalMind and ZoomClear are used from their folders, with CUDA 13 on RTX 50 cards.
- The Lightning LoRA (few steps) can be switched off in the settings: slower, with the full number of steps.
- Shows how much graphics memory and RAM is in use, and the most that a restoration needed.
- Needs a graphics card with 6 GB of memory or more.

## 1.2.1

- Photos covered with cracks no longer lose the people in them. The repair marked so much around every crack that it filled in most of the picture; now each crack is repaired by itself, at double size for small photos.

## 1.2.0

- Cleaning and enlarging with SeedVR2 instead of Real-ESRGAN: scratches, grain and blur go away much better in clothes, walls and sky. Faces, and every place where it would change what the photo shows, keep the careful cleaning.
- PastTint picks the model for your graphics card: SeedVR2 7B from 11 GB of memory, 3B from 4 GB. Smaller cards and PCs without one keep the light cleaning. You can also go on without the large download.
- If you have LocalMind, its models and its AI engine are used from its folder and not downloaded again. RTX 50 cards run its CUDA 13 engine. The folder can be chosen in the settings.

## 1.1.0

- Much faster on a graphics card: the part that fills tears now runs there too, and the models stay loaded for the next photo.
- Better repair of folded and torn photos: finds wide tears and holes, covers the shadow next to a fold, and repairs in two passes. Careful around eyes, nose and mouth.
- Notices colour prints that turned magenta or yellow and colours them anew.
- The line below the photo says how long it took and on which device.

## 1.0.0

- First version: restores and colours old photos on your own computer.
- Finds and repairs scratches, creases and tears; a brush for what it misses and one for what must stay.
- Cleaner faces with adjustable strength, less grain, better light and contrast, 2× and 4× enlarging.
- Automatic colours in four styles, and a colour brush to change the colour of a coat, a wall or the sky.
- Before and after view, crop with automatic removal of scan borders, undo and redo.
- Restores a whole list of photos at once. The originals are never changed.
