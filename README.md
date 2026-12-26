<div align="center">
<img src="assets/logo.png" width="96" alt="JustFPS logo">

# JustFPS

Your FPS as one big number. Not much else.

[![Latest release](https://img.shields.io/github/v/release/Xenyph/JustFPS?label=download&color=48E070)](https://github.com/Xenyph/JustFPS/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Xenyph/JustFPS/total?color=48E070)](https://github.com/Xenyph/JustFPS/releases)
[![License: MIT + No AI](https://img.shields.io/badge/license-MIT%20%2B%20No%20AI-orange)](LICENSE)

### [⬇ Download the latest version](https://github.com/Xenyph/JustFPS/releases/latest)

<img src="assets/screenshot.png" width="620" alt="The JustFPS settings window next to the overlay, with example numbers">
</div>

## What it does

- Shows the FPS of the app on top, or of one app you pick from a list.
- Colors the number from red to orange to green, based on your screen's refresh rate. You can also pick your own color.
- Can also show the average, 1% low, 1% high and a graph.
- Sits in one of six places on the screen, in the size and font you like.
- Shows or hides with a shortcut you choose.

It works on its own: no RivaTuner and nothing else to install.

## Get started

1. Download the portable ZIP from the [Releases page](../../releases/latest).
2. Extract it anywhere you like, then open `JustFPS.exe` and choose your settings.
3. Run your game in **borderless** or **windowed** mode. Exclusive fullscreen hides the overlay.

There is no installer. Your settings are saved next to the exe, so you can move the folder, or delete it to remove the app.

Closing the window keeps the overlay running. Use the icon next to the clock to open the settings or exit.

You need 64-bit Windows 10 or 11. Windows only lets administrators and members of the "Performance Log Users" group measure FPS this way, so the app may offer to restart as administrator. The exe is not signed, so Windows may warn about an unknown publisher.

## Good to know

- **How it measures:** it counts the frame events Windows reports. The number updates about twice a second and covers the last second. The average, 1% low and 1% high cover the last minute.
- **What has been tested:** DirectX 11 and OpenGL test windows, on Windows 11. DirectX 12 and Vulkan have not been tested yet.
- **Privacy:** it makes no internet connections and only saves `settings.ini` next to the exe.
- **Anti-cheat:** it loads nothing into games and never opens their process, but it has not been tested with anti-cheat systems. If you are unsure, close it before playing a protected game.
- **Safety:** keep the exe in a folder only you can change, above all if you run it as administrator.

## Build it yourself

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

This uses the C# compiler included in Windows, so there is no SDK to install. It writes `JustFPS.exe` in this folder, then runs the tests, which open small off-screen windows for a few seconds. Use `-Zip` to make the portable download.

## License

[MIT + No AI](LICENSE): you can use, change, share and even sell it like with MIT, but nobody can use it to train or improve AI models, or put it in AI datasets. Using it with your own tools (AI editors included) is fine.
