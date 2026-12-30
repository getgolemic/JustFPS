<div align="center">
<img src="assets/logo.png" width="96" alt="JustFPS logo">

# JustFPS

A simple FPS counter for Windows. It's just a big number on your screen.

[![Latest release](https://img.shields.io/github/v/release/getgolemic/JustFPS?label=download&color=48E070)](https://github.com/getgolemic/JustFPS/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/getgolemic/JustFPS/total?color=48E070)](https://github.com/getgolemic/JustFPS/releases)
[![License: MIT + No AI](https://img.shields.io/badge/license-MIT%20%2B%20No%20AI-orange)](LICENSE)

### [Download the latest version](https://github.com/getgolemic/JustFPS/releases/latest)

<img src="assets/screenshot.png" width="620" alt="The JustFPS settings window next to the overlay, with example numbers">
</div>

I wanted an FPS counter with a number I can actually read and almost nothing to set up, so that's all this is. You don't need RivaTuner or anything else running with it.

The number goes from red to orange to green depending on your FPS and your screen's refresh rate, or you can pick your own color. You choose the size, the font and where it sits on the screen, and you can set a shortcut to hide it. If you want a bit more, you can turn on the average, 1% low, 1% high and a small graph.

By default it follows whatever app is on top. You can also pick one app from a list, kinda like window capture in OBS.

## How to use it

Download the ZIP, extract it wherever you want and open `JustFPS.exe`. There's no installer. To remove it, exit the app and delete the folder.

**Play in borderless or windowed.** The number won't show in exclusive fullscreen.

If you close the window, the overlay keeps running. Click the icon next to the clock to open it again or to exit.

Windows might say the publisher is unknown, that's because the app isn't signed. It can also ask to restart as administrator, since Windows doesn't let every account read FPS. If you run it as admin, keep the folder somewhere other people on your PC can't change it.

It needs 64-bit Windows 10 or 11.

## Does it work with my game?

So far it's been tested on Windows 11 with DirectX 11 and OpenGL. I haven't tested DirectX 12 or Vulkan yet, so if you try one, [tell me how it goes](https://github.com/getgolemic/JustFPS/issues).

It doesn't inject anything into your game, it only reads the frame info Windows already gives. But I haven't tested it with anti-cheats, so if you're not sure, close it before you play.

It never goes online. Your settings stay in `settings.ini`, next to the exe.

## Building it

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

You don't need to install an SDK, it uses the C# compiler that comes with Windows. `-Test` runs the tests after the build and `-Zip` makes the portable ZIP.

## License

[MIT + No AI](LICENSE). You can use it, change it, share it and even sell it, but you can't use it to train AI or put it in AI datasets. Using it with your own tools, AI editors included, is fine.
