# Clothesline

**English** · [简体中文](README.zh-CN.md)

Hang windows along the top of your Windows desktop. Pull one down when you need it, then drag it back up to make room.

Clothesline gives you four workspaces with up to four windows each. Widen your editor and the windows beside it shrink to fit. Drag the border back and they spring back into place.

**[Download v2.44 for Windows x64](https://github.com/logeek404/Clothesline/releases/download/v2.44/Clothesline-v2.44-win-x64-portable.zip)** · [Releases](https://github.com/logeek404/Clothesline/releases/tag/v2.44) · [MITNC-1.0](LICENSE)

[![Resize windows on either side, then stretch the middle window in a three-column layout. Watch the demo on YouTube.](docs/media/demo.gif)](https://youtu.be/wX-yyH2Lev0)

<table>
  <tr>
    <td><a href="https://youtu.be/wX-yyH2Lev0"><img src="docs/media/youtube.jpg" width="192" alt="Hang Your Windows · Clothesline"></a></td>
    <td><a href="https://youtu.be/wX-yyH2Lev0"><strong>▶ Watch the 36-second demo on YouTube</strong></a><br><br>
    See how to rearrange a workspace, open a temporary fourth window, and get your layout back.</td>
  </tr>
</table>

## Getting started

**Before you launch**

Version 2.44 requires administrator privileges. On startup, Clothesline minimizes the windows it can manage on your primary monitor and puts them on the line. The app interface is in Chinese.

1. Download the portable ZIP above, extract it to a writable folder, and run `Clothesline.exe`. The ZIP includes the .NET desktop runtime. Windows may ask for confirmation or administrator credentials.
2. Look for app icons on the left and window cards on the right. Drag a card down and release it over a highlighted area. Hover over an app icon to pick a specific window.
3. To park a window, drag its title bar up to the line. If all four slots are occupied, opening another window lets you choose which one to replace. Press Esc to cancel.
4. To quit, open **···** on the center hanger and choose **退出并恢复原窗口** (Exit and restore windows). Clothesline will try to restore the windows to their original states.

Workspace names and colors are saved in `workspaces.json` beside the executable. Window groups and layout history last for the current session. To upgrade, quit the old version and copy that file to the new folder.

## Controls

| Action | Result |
| --- | --- |
| Hover over an app icon | Preview windows waiting on the line. Click **×** to close one entire window, including its tabs. |
| Right-click an app icon | Open the app menu with available recent items and shortcuts. |
| Drag a window or resize it | Nearby windows move or shrink to make room, subject to their minimum sizes. |
| Hold Ctrl and drag onto another window | Swap the two windows, including their positions and sizes. |
| Hold Ctrl and drag into a gap or onto an edge | Insert a row or column, or split the target area. Release the mouse button before Ctrl. |
| Double-click the top border | Expand into the available space between neighbors. Double-click again to restore. |
| Ctrl + Shift + J or K | Cycle windows through the current layout in either direction. |
| Ctrl + Shift + H or L | Switch to the previous or next workspace. |

### Try a three-column layout

Start with one window on the left and two stacked on the right. Hold Ctrl and drag the upper-right window to the right edge of the lower one. When the full-height preview appears, release the mouse button. Now drag a border of the middle window to resize it from the center.

## What's new

### v2.44

- New Edge and Chrome windows opened from the app menu join the current workspace even if they don't immediately receive focus.
- Clothesline requests elevation to manage elevated windows. It asks Windows Explorer to open apps and documents with the desktop shell's usual privileges.

### v2.42

- Recognized companion windows, such as a WeChat image viewer, can float over a full workspace without taking up a slot.
- App menus can show recently played items in Spotify, selected Edge and Chrome tasks, and recent files provided by Windows.
- Each preview has its own close button. Apps can prompt you to save changes or cancel closing.

## Compatibility and limitations

- Clothesline manages ordinary windows on the primary monitor of the current Windows desktop. Custom title bars, minimum window sizes, and process permissions can affect placement. Restart Clothesline after changing displays or scaling.
- The portable build is unsigned and includes .NET Desktop Runtime 8.0.34. [Microsoft support for .NET 8 has ended](https://dotnet.microsoft.com/en-us/download/dotnet/8.0).
- The demo uses v2.44 with sample windows and fictional browser and chat content. The cursor and timing were edited for clarity.

## Build from source

On Windows, install the .NET 8 SDK and run these commands in PowerShell from the repository root.

```powershell
dotnet build Clothesline.csproj -c Release
dotnet .\bin\Release\net8.0-windows\Clothesline.dll --geometry
```

The geometry checks write their results to `geometry.log`. Run `.\Publish-Portable.ps1` to create the Windows x64 portable ZIP and SHA-256 checksum in `dist`.

Some interactive tests in `qa` control the mouse, keyboard, and windows. Run them only on a dedicated test desktop.

## License

Copyright © 2026 logeek404. Source available under the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE), based on [the-shop/mitnc](https://github.com/the-shop/mitnc). The license excludes Anthropic and other parties defined in Section 2. See the full terms before redistributing. Third-party runtime components retain their own licenses in `Runtime-Notices.txt`.

