<img src="docs/logo.svg" width="96" alt="">

# Orchard

A wallpaper gallery and a Mac-style desktop for Windows, as a rustyfiles add-on. Made by Zeebro.

![The wallpaper gallery, with the Glow wallpaper in the middle](docs/gallery.png)

![Widgets](docs/widgets.png)

Hold the mouse button on the empty desktop: it shrinks into a card among your other wallpapers. Swipe, click one to use it, or press Customize.

- **Clock** in liquid glass or solid: tall or short (drag the dot at its corner), six faces, any weight, Latin or Arabic numerals, a colour and its strength
- **Depth effect**: the subject of a photo is found by itself and stands in front of the clock; paint over it if you want another one
- **Widgets**: prayer times and the Hijri date (worked out here, for a city you choose), a second clock, the battery.
- **Wallpapers**: photos, a shuffle that changes every hour, silk, glow, emoji, colour. Filters with the left and right arrow; drag and scroll to place a photo

| | |
|---|---|
| Open | long press on the desktop, Ctrl+Alt+W, or the tray icon |
| Delete a wallpaper | drag its card up, or Delete |
| Touchpad, in the gallery | two fingers sideways: next; up: delete; pinch open: use it |
| Touchpad, while customizing | sideways: filter; pinch: zoom the photo, then two fingers move it |
| Touchpad, on the desktop | two fingers sideways: next wallpaper |
| Lock view | Ctrl+Alt+L, or after some minutes (tray icon, Lock view) |
| Leave | Esc |

## Mac desktop

Tray icon, Mac desktop: a menu bar with the name of the program in front, menus that press that program's own shortcuts, Control Center (Wi-Fi, Bluetooth, music, brightness, sound, dark mode), the day's panel, Spotlight (the magnifier, or Alt+Space where it is free), a Dock and widgets. The Dock takes the place of Windows' taskbar, which is put back when Orchard ends; it comes only while rustyfiles' own Dock is off. The Screen Time widget counts the time each program is in front, today only, in `mac.json` on this computer. Widgets come in up to three sizes; right-click one for its size, city and settings, drag it to move it. A photo widget shows pictures you choose, or a folder, as a slideshow; the pictures are read where they are and not copied. The Dock hides some seconds after it was used and comes back at the foot of the screen (right-click it to turn that off). Pictures of your own for the Dock go to `%APPDATA%\orchard\icons`. Its icons are drawn for this or come from Windows' icon font; nothing of Apple's is in it, and Orchard is not connected with Apple. Reminders, notes and the places of the widgets are in `%APPDATA%\orchard\mac.json`.

### Prayer times

The widget shows the last prayer, the time since its adhan, and the next one. Times are worked out on this computer, from the sun's place at each prayer, for where Windows says you are or for a city you pick. In the Emirates it uses 18.2 degrees and the margins of the Batoul Apps "Dubai" method. `tests/Times.cs` compares them with a public list: 144 times in six cities, none more than a minute off. Mosques may differ by some minutes; right-click, Match My Mosque, to add yours.

## Good to know

- Colours: light or dark and the accent come from rustyfiles' `look.json`, also while Orchard runs. Tray icon, Use rustyfiles' colors, turns that off. Text size and font are Orchard's own.
- Your location is asked of Windows only for a prayer, Qibla or sun widget set to My Location. It is kept to about a kilometre in `mac.json` and sent nowhere.
- Start with Windows is off until you turn it on in the tray menu.

- Your Windows wallpaper setting is never changed. Quit Orchard and it is back.
- In rustyfiles, live wallpaper support has to be on (Settings, desktop).
- Orchard uses the network for two widgets only. Weather asks api.open-meteo.com for the forecast every half hour, and sends the position of the city chosen in the widget. Currency asks open.er-api.com for the day's rates, twice a day. Without them it never goes online. Scenes and copies of your photos are in `%APPDATA%\orchard`, and stay there after removal.
- Clock fonts you put in `%APPDATA%\orchard\fonts` are used before the built-in ones, which are cut from Inter, Source Serif and Vazirmatn (SIL OFL 1.1). Do not pass Apple's fonts on with the add-on.
- The subject is found with ISNet (`isnet-general-use.onnx` from the rembg project) on Microsoft's ONNX Runtime (MIT), in a process of its own that ends after a few seconds.

- The lock view is a screen saver of Windows, set to ask for a sign-in when it ends. Windows does the locking, a few seconds after it starts (five, unless changed in Windows); its own lock screen comes after it and cannot be drawn on by programs. Your former screen saver settings are put back when you turn it off or remove Orchard.

## Build and install

Run `parts.ps1` once: it fetches ONNX Runtime and the model and checks their hashes. After that `build.ps1` needs nothing but Windows. `package.ps1` makes the ZIP for the store; releases are built by GitHub from a tag. `install.ps1` puts the add-on beside rustyfiles' others and starts it; `install.ps1 -Remove` takes it away again. `tests\Check.cs` runs the gallery off the screen and saves pictures of it.
