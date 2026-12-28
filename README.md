# Sight

Sight is a lightweight crosshair editor for Windows. Choose a cross, dot, ring, T, or diagonal, then adjust its color, dimensions, opacity, and outline. The click-through overlay stays centered on your chosen screen.

**[Download Sight 2.3.0](https://github.com/JalterPlays/Sight/raw/refs/tags/v2.3.0/dist/Sight.exe)** · [Release notes](https://github.com/JalterPlays/Sight/releases/tag/v2.3.0) · [SHA-256](https://raw.githubusercontent.com/JalterPlays/Sight/refs/tags/v2.3.0/dist/SHA256.txt)

![Sight 2.3 with the crosshair screen menu open on a simulated three-screen desktop](docs/preview.png)

[Watch the 15-second demo](docs/demo.mp4)

## Choose the crosshair screen

In Sight 2.3.0, open **Screen 1** (or the current screen number) in the title bar, beside **Update Sight**. Choose a monitor by number, resolution and position. The crosshair moves immediately. You can keep the editor open on a different monitor.

- **Follow primary** is the default. Sight follows changes to the primary display in Windows. The button shows **Auto**.
- Choose a numbered screen to keep using that display even when another one becomes primary. Sight remembers the selection when you close the editor.
- **Temporary** means the saved monitor is disconnected. Sight uses the primary display until the saved one returns. Choose **Follow primary** to clear that preference.

Sight uses the full screen area, including the space occupied by the taskbar. It remembers the Windows monitor interface when available and falls back to the display device name for virtual or remote screens. If Windows assigns a different identity after a port or driver change, select the screen again. To choose between mirrored screens, first switch Windows to **Extend** with **Win + P**.

## Download and update

Use Windows 10 version 2004 (build 19041) or later, or Windows 11, with .NET Framework 4.8. Save the executable to a folder that you can write to and open it. Sight runs without administrator privileges. The executable is unsigned.

**Upgrading from 2.1 or earlier?** Close the old copy and replace it with the new download once. Your saved preferences carry over.

Starting with 2.2, click **Update Sight** in the title bar. If GitHub has a newer stable release, Sight downloads it, verifies the package, saves your settings, replaces the executable and restarts automatically. It keeps the original filename and folder. No GitHub account, CLI or token is needed for public releases. The arrow beside **Update Sight** opens the release history.

- Updates run only when you click the button. Use **Cancel** or **Esc** during a download to stop it.
- Sight accepts a single verified `Sight.exe` from the latest stable release of `JalterPlays/Sight`. It checks the file size, SHA-256 digest, assembly name and version. It ignores drafts, prereleases and unbuilt changes on `main`.
- A temporary copy of the current app waits for Sight to exit and replaces the original file with a backup. If the new version fails to launch or exits before the editor opens, the helper attempts to restore and reopen the previous version. If startup stalls, the backup stays in the adjacent `Sight-update-…` folder as `previous.bin`.
- If the folder is read-only, move the executable to a writable folder. If verification fails, keep the installed copy and check the [release page](https://github.com/JalterPlays/Sight/releases).

The update source is GitHub over HTTPS. The digest checks that the file matches the release metadata. The binary has no separate publisher signature.

### Optional private access

If the repository becomes private, choose **Connect** when prompted. Create a fine-grained GitHub token restricted to this repository with read-only **Contents** access. Enter it only in the masked local dialog. **Remember for my Windows account** saves an encrypted copy using Windows DPAPI. Leave the box unchecked for this session only. Use the key icon to change or forget the token.

An optional `SIGHT_GITHUB_TOKEN` process environment variable can also supply access. Sight tries anonymous access first. It never forwards a token to a redirected asset host. Do not share a token in issues, chat or source files.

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
| **F4** or **↓** on the screen selector | Open the menu. Use the arrow keys, then **Enter** to select or **Esc** to dismiss |
| **Arrow keys** / **Shift + arrow keys** | Adjust a slider by one or five |
| **Home** / **End** | Set a slider to its minimum or maximum |

Closing the editor exits Sight and saves your preferences in `HKEY_CURRENT_USER\Software\SightCrosshair`. Sight reads colors, dimensions, opacity, and outline from the original version. **Reset** restores the default crosshair while keeping the screen, scene, zoom, and motion preferences.

## Check screenshot behavior

Sight asks Windows to [exclude the overlay from capture](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) using `WDA_EXCLUDEFROMCAPTURE`. If Windows cannot confirm that setting, Sight keeps the overlay hidden. The editor and its preview remain visible in screenshots.

**Capture exclusion depends on the capture method.** The status indicator reports the Windows API result. To check Snipping Tool on your PC, choose a large bright crosshair, minimize the editor, and confirm the crosshair is visible. Press **Win + Shift + S** and snip across the center of the screen. Open the saved image and check that the background is intact and the crosshair is absent.

## Development

Clone the repository or extract a source ZIP. In the project folder, run these commands in PowerShell or Command Prompt.

```bat
.\Build.cmd
.\Build.cmd test
.\Sight.exe
```

The build uses the Windows .NET Framework C# compiler and embeds the artwork. The [automated checks](tests/Checks.cs) use simulated displays and GitHub responses, temporary files and local graphics. They cover screen selection and reconnection, release selection, anonymous access, redirect handling, package integrity, backup and restore, crosshair geometry, animation and layout. Additional interactive checks run on a Linux virtual display under Mono.

For a Windows display test, put two monitors in extended mode with different scaling. Position the second to the left or above the first. Select it in Sight and check the center while the editor is on the other display. Disconnect and reconnect it, then restart Sight and check the saved choice. Repeat the Snipping Tool check on the selected screen.

### Publish an update

1. Increase both version attributes in [src/Assembly.cs](src/Assembly.cs). Build and test the program with the commands above.
2. Generate `SHA256.txt` from the exact executable to be published. In PowerShell, run the following command.

   ```powershell
   ((Get-FileHash -Algorithm SHA256 .\Sight.exe).Hash.ToLowerInvariant() + '  Sight.exe') | Set-Content -Encoding ascii .\SHA256.txt
   ```

3. For a standard release, tag the corresponding commit with the matching version, for example `v2.2.0`. Attach `Sight.exe` and `SHA256.txt` to a GitHub release and publish it as the latest stable version. Keep the app under 32 MiB. The updater uses GitHub's asset digest when available and the release checksum file as a fallback.
4. A release can also link to static files on its tag, as in 2.2.0. Put `dist/Sight.exe` and `dist/SHA256.txt` on the release commit only. Include a separate line in the release description with `<!-- sight-dist-v1 SIZE SHA256 -->`, replacing `SIZE` with the decimal byte count and `SHA256` with 64 lowercase hex digits. Sight only fetches the fixed path on the matching tag. It ignores download URLs in the notes.
5. Keep the restart handshake in [src/Installer.cs](src/Installer.cs) compatible with older versions. Test installation from the previous release, including a path containing spaces.

The [C# source](src/) uses Windows Forms and System.Drawing. The [assets](assets/) directory includes the ready-to-build PNG and ICO files. To regenerate them, run `python assets/scenes.py` with Inkscape installed and `python assets/icon.py` with Inkscape and ImageMagick's `convert` command available.
