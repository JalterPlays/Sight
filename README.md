# Sight

Sight is a lightweight crosshair editor for Windows. Choose a cross, dot, ring, T, or diagonal, then adjust its color, dimensions, opacity, and outline. The click-through overlay stays centered on the primary display.

![Sight 2.1 with the sunset preview and crosshair controls](docs/preview.png)

[Watch the 15-second demo](docs/demo.mp4)

## Build and run

Use Windows 10 version 2004 (build 19041) or later, or Windows 11, with .NET Framework 4.8. Clone the repository or download and extract the source ZIP. From the project folder, run these commands in PowerShell or Command Prompt.

```bat
.\Build.cmd
.\Sight.exe
```

The script uses the .NET Framework C# compiler included with Windows. It embeds the artwork in `Sight.exe`, so you can move that file on its own. The build is unsigned and runs without administrator privileges.

## Check for updates

Click **Check for updates** in the title bar. Sight compares the installed version with the [latest stable GitHub release](https://github.com/JalterPlays/Sight/releases). Until the first stable release is published, Sight checks the assembly version on `main`. If a newer version is available, select **View release** or **Open repository** to review it in your browser.

**Private repository access** requires a GitHub account that can read `JalterPlays/Sight`. Install [GitHub CLI](https://cli.github.com/) using the standard Windows installer and run this once in a terminal.

```bat
gh auth login --hostname github.com
```

Choose the browser sign-in option, then click **Check for updates** again. Signing in to the GitHub website alone does not authenticate the app. The editor and crosshair work offline without GitHub CLI.

- Sight checks only when you ask. A check reads release metadata and, if needed, the version in `src/Assembly.cs`. It never installs or runs an update.
- As an alternative to the CLI, Sight can use a `SIGHT_GITHUB_TOKEN` environment variable supplied to its process. Limit a fine-grained token to this repository with read-only **Contents** access. Keep credentials out of the source, settings, and shared files. This variable takes precedence over GitHub CLI.
- To update from source, close Sight, get the new files, and run `.\Build.cmd` again. Your saved crosshair settings carry over.

## Customize your crosshair

- Choose a shape. A dash means that setting has no effect on the selected shape.
- Select a swatch, open the Windows color picker with the small colored square, or type a six-digit hex color.
- Drag a slider, scroll over it, or click the number and type a value. Press **Enter** to apply or **Esc** to cancel.
- Switch between **Sunset**, **Night**, and **Grid**. Zoom affects only the preview. Choose **1×** to check actual pixels.
- **Outline** adds a one-pixel black edge. **Animations** controls editor transitions and respects the Windows motion setting. The desktop crosshair stays still.

Minimize Sight to see the overlay. While editing, Sight hides the crosshair if it would cover the controls. Windowed and borderless modes work best. Exclusive fullscreen applications can cover the overlay.

| Shortcut | Action |
| --- | --- |
| **Ctrl + Alt + X** | Toggle the desktop overlay |
| **Tab** / **Shift + Tab** | Move between controls |
| **Enter** / **Space** | Activate a focused control |
| **Arrow keys** / **Shift + arrow keys** | Adjust a slider by one or five |
| **Home** / **End** | Set a slider to its minimum or maximum |

Closing the editor exits Sight and saves your preferences in `HKEY_CURRENT_USER\Software\SightCrosshair`. Sight reads colors, dimensions, opacity, and outline from the original version. **Reset** restores the default crosshair while keeping the scene, zoom, and motion preferences.

## Check screenshot behavior

Sight asks Windows to [exclude the overlay from capture](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) using `WDA_EXCLUDEFROMCAPTURE`. If Windows cannot confirm that setting, Sight keeps the overlay hidden. The editor and its preview remain visible in screenshots.

**Capture exclusion depends on the capture method.** The status indicator reports the Windows API result. To check Snipping Tool on your PC, choose a large bright crosshair, minimize the editor, and confirm the crosshair is visible. Press **Win + Shift + S** and snip across the center of the screen. Open the saved image and check that the background is intact and the crosshair is absent.

## Development

Run `.\Build.cmd test` to compile and run the checks in [tests/Checks.cs](tests/Checks.cs). The tests cover version comparisons, update errors, crosshair geometry, animation timing, and layout at several display scales. The automated checks use simulated GitHub responses. Additional interactive checks run under Mono on a Linux virtual display. Snipping Tool requires a separate Windows test.

When preparing a version, update both version attributes in [src/Assembly.cs](src/Assembly.cs). Use a matching numeric tag such as `v2.1.0` for a stable release. Once stable releases exist, the check follows GitHub’s latest stable release and ignores newer development commits.

The [C# source](src/) uses Windows Forms and System.Drawing. The [assets](assets/) directory includes the ready-to-build PNG and ICO files. To regenerate them, run `python assets/scenes.py` with Inkscape installed and `python assets/icon.py` with Inkscape and ImageMagick's `convert` command available.
