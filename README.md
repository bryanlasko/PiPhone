# πPhone

A little phone you can hold and use, made in Unity. It sits in your hand in a small room with a Christmas tree, and
everything on it works:

- **Texts** and **Phone**: chat with and call Holly, Noel and Ivy. They answer, and sometimes call you.
- **Camera** and **Photos**: a real camera on the back and front. Photos are saved, and you can set one as your wallpaper.
- **Maps** and **Find My**: a little town map with a compass, and where your friends are.
- **Discord** and **The Dig**: a #general channel and a message board, both inside the phone.
- **Media**: Christmas carols, music from your Music folder, or a link you paste in.
- **Field Guide**: winter animals to page through and tick off as you spot them.
- **Clock**, **Weather**, **Flashlight**, **Settings**, **Flappy Robin** and **Jolly Word** (a word a day).

## Trying it (Windows)

1. Go to **[Releases](../../releases)** and download `PiPhone-Windows.zip`.
2. Unzip it (right-click → Extract All). Keep everything in the folder together: `PiPhone.exe` doesn't run on its own.
3. Double-click `PiPhone.exe`. Windows may say "Windows protected your PC", because the app isn't signed. Click
   **More info → Run anyway**.

### Controls

| Key | What it does |
| --- | --- |
| ↑ | Unlock (Face ID) |
| Arrow keys | Move around the screen |
| Enter | Open / choose |
| Backspace | Back |
| Tab | Put the phone away / take it out (answers a call too) |
| Drag with the mouse | Turn the phone |
| Scroll | Bring it nearer |
| D | Change the phone's colour |
| R | Reset the view |

The bar at the bottom of the window always shows the keys for what you're doing.

## Opening the project

You need **Unity 6000.6.11f1** (install it with Unity Hub). In Unity Hub choose **Add → Add project from disk** and
pick this folder. The first time it opens, Unity takes a few minutes to set things up.

- Press **Play** to try it in the editor.
- **πPhone → Build for Windows** makes the app in `Builds/Windows`.
- `Tools/make_icons.ps1` redraws the app icons (the drawings are in `Tools/PiIcons.cs`).

## Credits

- Discord logo: "Discord logo icon, social media icon" (23741147) from [Vecteezy](https://www.vecteezy.com).
- The phone's typeface is Adwaita Sans, under the [SIL Open Font License 1.1](https://openfontlicense.org).
- Discord is a trademark of Discord Inc. This is a fan-made, non-commercial project, not connected to Discord or Apple.
