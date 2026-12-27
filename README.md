# MacKeys

**Use your Windows laptop keyboard like a Mac.** MacKeys is a small tray app for people switching from macOS who keep reaching for Command in the wrong place.

| Key on your Windows keyboard | Works like this Mac key |
|---|---|
| **Alt** (next to Space) | **Command (Cmd)** |
| **Windows** key | **Option** |
| **Ctrl** | **Control** |

## Setup

You need a 64-bit Windows 11 PC. Windows 10 should work too, but has not been tested. There is nothing else to install.

### 1. Download

Click the green **Code** button at the top of this page, then **Download ZIP**.

### 2. Unzip

Right-click the downloaded file, choose **Extract All**, then **Extract**. Open the new folder.

### 3. Build

Double-click **`build.cmd`**. A black window opens and says **Done!** Press any key to close it.

> If Windows shows a warning, choose **Run** (or **More info**, then **Run anyway**). The file only builds the app from the code in this folder.

### 4. Start

Double-click **`MacKeys.exe`** and pick a layout:

![The window that asks which keyboard layout to use](chooser.png)

- **Mac**: the keys work as in the table above.
- **Windows**: your keyboard works as usual.

Leave **Ask me every time I start my laptop** ticked to get this question after each restart.

That's it. A **⌘** icon appears near the clock. If you don't see it, click the **^** arrow there.

## Everyday use

| To do this | Do this |
|---|---|
| Switch between Mac and Windows layout | Press **Ctrl + Alt + Esc** |
| See all shortcuts | Double-click the ⌘ icon |
| Stop asking at startup | Right-click the ⌘ icon, untick **Ask me when Windows starts** |
| Close MacKeys | Right-click the ⌘ icon, choose **Exit** |

The icon is **blue** in Mac layout and **grey** in Windows layout.

## Shortcuts (Mac layout)

**Cmd** is the Alt key next to Space. **Option** is the Windows key.

### Basics

| Press | What it does |
|---|---|
| Cmd + C / X / V | Copy / cut / paste |
| Cmd + Shift + C | Clipboard history (click **Turn on** the first time) |
| Cmd + Z | Undo |
| Cmd + Shift + Z | Redo |
| Cmd + A | Select all |
| Cmd + S | Save |
| Cmd + F | Find |
| Cmd + T | New tab |
| Cmd + W | Close tab |
| Cmd + N | New window |
| Cmd + R | Reload |
| Cmd + L | Go to the address bar |
| Cmd + click | Same as Ctrl + click |

### Apps and windows

| Press | What it does |
|---|---|
| Cmd + Tab | Switch apps |
| Cmd + ` | Next window of the same app |
| Cmd + Q | Quit the app |
| Cmd + M or Cmd + H | Minimize |
| Cmd + Space | Search (like Spotlight) |
| Ctrl + Up | See all windows (like Mission Control) |
| Ctrl + Left / Right | Previous / next virtual desktop |
| Cmd + Option + Esc | Task Manager |
| Ctrl + Cmd + Q | Lock the screen |
| Ctrl + Cmd + F | Full screen |
| Ctrl + Cmd + Space | Emoji picker |

### Typing (add Shift to select text)

| Press | What it does |
|---|---|
| Cmd + Left / Right | Start / end of line |
| Cmd + Up / Down | Top / bottom of document |
| Option + Left / Right | Jump one word |
| Option + Backspace | Delete a word |
| Cmd + Backspace | Delete to the start of the line |

### Screenshots

| Press | What it does |
|---|---|
| Cmd + Shift + 3 | Capture the whole screen (saved in Pictures\Screenshots) |
| Cmd + Shift + 4 or 5 | Capture part of the screen |

### File Explorer

| Press | What it does |
|---|---|
| Cmd + Backspace | Move to Recycle Bin |
| Cmd + Up | Go to the parent folder |
| Cmd + Down | Open |
| Cmd + [ / ] | Back / forward |

### Web browsers

| Press | What it does |
|---|---|
| Cmd + [ / ] | Back / forward |
| Cmd + Shift + [ / ] | Previous / next tab |
| Cmd + Option + Left / Right | Previous / next tab |
| Cmd + Option + I | Developer tools |

### Terminal

| Press | What it does |
|---|---|
| Cmd + C / V | Copy / paste |
| Ctrl + C | Stop the running command |

## Good to know

- **Windows key shortcuts** such as Win + L do not work in Mac layout. Use the shortcuts above, or switch to Windows layout.
- **Apps run as administrator** ignore MacKeys.
- **The terminal inside VS Code** is treated like a text editor, so Cmd + C stops the running command if no text is selected.
- **Sleep** keeps your choice. You are asked again after a restart or shutdown.
- **Privacy:** MacKeys has to watch key presses to change them. It does not record them or connect to the internet.

## Uninstall

1. Right-click the ⌘ icon and untick **Ask me when Windows starts**.
2. Right-click it again and choose **Exit**.
3. Delete the folder you unzipped.
4. Press **Win + R**, type `%LOCALAPPDATA%`, press Enter, and delete the **MacKeys** folder if it is there.

## Problems?

| Problem | Fix |
|---|---|
| `build.cmd` says the build failed | Close MacKeys (right-click the ⌘ icon, **Exit**) and run it again. |
| It says MacKeys is already running | Look for the ⌘ icon near the clock. |
| A key seems stuck | Press and release that key once. |
| A shortcut does nothing | Check the icon is blue. If it is grey, press Ctrl + Alt + Esc. |

## For developers

| File | What is in it |
|---|---|
| `Engine.cs` | The shortcut rules. Change these to add or edit shortcuts. |
| `Program.cs` | Keyboard hook and tray icon. |
| `Chooser.cs` | The startup question. |
| `Tests.cs` | Tests for the shortcut rules, using simulated key presses. |

Build from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Run the tests (two commands):

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /out:tests.exe Engine.cs Tests.cs
```

```powershell
.\tests.exe
```

## License

[MIT](LICENSE): free to use, change and share.
