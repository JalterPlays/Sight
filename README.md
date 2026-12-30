# Sight

Sight is a lightweight crosshair editor for Windows. Choose a cross, dot, ring, T, or diagonal, then adjust its color, dimensions, opacity, and outline. The click-through overlay starts in the center of your chosen screen. Move it anywhere that fits on that display.

**Sight 2.4.1 is a test build with update notifications only.** It checks for newer releases at launch or when you click **Check for updates**. Sight never downloads or installs an update, opens a browser or restarts as part of a check.

Run [Build.cmd](Build.cmd) on Windows to try this branch. [Sight 2.4.0](https://github.com/JalterPlays/Sight/releases/tag/v2.4.0) remains the published stable release and still uses the previous installer.

![Example notification in the 2.4.1 test build using a simulated newer release](docs/update-example.png)

[Watch the profile walkthrough](docs/demo.mp4) · [See the preset gallery](docs/presets.png) · [Watch Drag HUD](docs/hud.mp4)

## Profiles and presets

Open **Profiles** above the preview or press **Ctrl + P**. Sight keeps up to 32 profiles on this Windows account. Your previous design becomes **My crosshair**, with **Ice dot** and **Orbit** as two more starting points.

- Select a card to edit its design. Each shape remembers its own color, dimensions, opacity and outline. Changes save automatically. Switching shapes and returning to the first one restores the original settings.
- Use **+** to create a new profile. **Duplicate** copies every saved shape and position. **Rename** changes only the name. **Delete** asks for confirmation and always leaves at least one profile.
- In **Preset gallery**, select one of 12 designs to add a new editable copy. Use the page buttons, the mouse wheel or **Page Up** and **Page Down**.
- **Copy code** puts a short, case-sensitive `SIGHT1-` code on the clipboard. **Import code** previews it before adding a new profile. Only the active shape’s design travels with the code. The name, other shapes, screen, position and keyboard preferences stay local.

## Position, hotkeys and tray

- Open **Position → Drag HUD**, or right-click the Sight tray icon and choose **Drag HUD**. Drag the crosshair on the selected screen and release to save it for the active profile. Normal clicks pass through again immediately. If the overlay was off, it stays off.
- During placement, press the **arrow keys** to move one pixel, **Shift + arrow** to move ten pixels, **Home** to center and **Enter** to save. **Esc** or a right-click cancels. Switching apps or disconnecting a screen also cancels an unfinished drag.
- **Position** also accepts signed X and Y offsets in physical pixels. Positive X moves right and positive Y moves down. Use the plus and minus buttons, scroll over a control or choose **Reset to center**. The 128 × 128 overlay stays within the display. Switching to a smaller screen temporarily limits the visible offset and keeps the saved coordinates.
- To move the editor itself, drag the title bar or the preview background.
- Choose **Hotkeys** to rebind any shortcut. Click an action and press a combination with **Ctrl** or **Alt**. **Backspace** clears it and **Esc** cancels. Windows registers only the selected combinations. If the new shortcut is in use, the previous working combination remains registered.
- **To tray** hides the editor. Click the Sight icon in the Windows notification area to restore the editor, or right-click to change profiles, toggle the overlay or exit. **Hotkeys → Minimize to system tray** makes the minimize button do the same. The close button exits Sight.
- The overlay remembers when you turn it off, including across an update. Older versions didn’t save this setting, so the initial upgrade uses the previous default of on.

## Choose the crosshair screen

Open **Screen 1** (or the current screen number) in the title bar, beside **Check for updates**. Use **Identify screens** to briefly show a numbered label on each display. Choose a monitor by number, resolution and position. The crosshair moves immediately. You can keep the editor open on a different monitor.

- **Follow primary** is the default. Sight follows changes to the primary display in Windows. The button shows **Auto**.
- Choose a numbered screen to keep using that display even when another one becomes primary. Sight remembers the selection when you close the editor.
- **Temporary** means the saved monitor is disconnected. Sight uses the primary display until the saved one returns. Choose **Follow primary** to clear that preference.

Sight uses the full screen area, including the space occupied by the taskbar. It remembers the Windows monitor interface when available and falls back to the display device name for virtual or remote screens. If Windows assigns a different identity after a port or driver change, select the screen again. To choose between mirrored screens, first switch Windows to **Extend** with **Win + P**.

## Update notifications

- On a normal launch, Sight checks the [latest stable release](https://github.com/JalterPlays/Sight/releases/latest) once. If there is a newer version, a notice shows both versions. If you are already editing a profile or moving the HUD, an orange badge lets you finish without interruption. If Sight is in the tray, it requests a Windows notification and shows the new version in the tray menu.
- Choose **View release** to open that release on GitHub, or **Dismiss** to leave the badge in the title bar. **Esc** also dismisses the notice. Opening GitHub is optional.
- Choose **Check for updates** to check again. Manual checks also tell you when you are current or offline. Startup stays quiet in either case. Neither check fetches executables or runs an installer.
- Sight compares version numbers, ignores drafts and prereleases, and opens only release pages for JalterPlays/Sight. No GitHub account, token or CLI is needed for public releases.

## Running this build

Use Windows 10 version 2004 (build 19041) or later, or Windows 11, with .NET Framework 4.8. Close any earlier copy of Sight and open the new executable. Your saved settings carry over. Check the title bar for **v2.4.1**. Switching from 2.1 requires a one-time manual replacement because that version only links to GitHub releases.

Local project packages may use a self-signed certificate. It does not establish a publicly trusted Windows publisher or guarantee Defender acceptance. Keep Windows security protections enabled and leave flagged files quarantined pending review. See the [signing guide](docs/signing.md) for package verification and compatibility with older clients.

### Optional private access

If the repository becomes private, choose **Connect** when prompted. Create a fine-grained GitHub token restricted to this repository with read-only **Contents** access. Enter it only in the masked local dialog. **Remember for my Windows account** saves an encrypted copy using Windows DPAPI. Leave the box unchecked for this session only. Use the key icon to change or forget the token.

An optional `SIGHT_GITHUB_TOKEN` process environment variable can also supply access. Sight tries anonymous access first. The release check does not follow redirects. Do not share a token in issues, chat or source files.

## Customize your crosshair

- Choose a shape. A dash means that setting has no effect on the selected shape.
- Select a swatch, open the Windows color picker with the small colored square, or type a six-digit hex color.
- Drag a slider, scroll over it, or click the number and type a value. Press **Enter** to apply or **Esc** to cancel.
- Switch between **Sunset**, **Night**, and **Grid**. Zoom affects only the preview. Choose **1×** to check actual pixels.
- **Outline** adds a one-pixel black edge. **Animations** controls editor transitions and respects the Windows motion setting. The desktop crosshair stays still.

Minimize Sight to see the overlay. While editing, Sight hides the crosshair if it would cover the controls. Windowed and borderless modes work best. Exclusive fullscreen applications can cover the overlay.

| Shortcut | Action |
| --- | --- |
| **Ctrl + P** | Open or close Profiles in the editor |
| **Ctrl + Alt + X** | Toggle the desktop overlay |
| **Ctrl + Alt + C** | Next profile |
| **Ctrl + Alt + Z** | Previous profile |
| **Page Up** / **Page Down** | Change library pages |
| **Tab** / **Shift + Tab** | Move between controls |
| **Enter** / **Space** | Activate a focused control |
| **F4** or **↓** on the screen selector | Open the menu. Use the arrow keys, then **Enter** to select or **Esc** to dismiss |
| **Arrow keys** / **Shift + arrow keys** | Adjust a slider by one or five |
| **Home** / **End** | Set a slider to its minimum or maximum |

Closing the editor exits Sight and saves your preferences in `HKEY_CURRENT_USER\Software\SightCrosshair`. Sight reads colors, dimensions, opacity, and outline from the original version. **Reset** restores the current profile’s default crosshair and clears its saved shape variants. Other profiles, position, screen, scene, zoom, and motion preferences stay unchanged.

## Check screenshot behavior

Sight asks Windows to [exclude the overlay and its temporary placement window from capture](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) using `WDA_EXCLUDEFROMCAPTURE`. If Windows cannot confirm that setting, Sight keeps the overlay hidden and leaves the manual position fields available. The editor and its preview remain visible in screenshots.

**Capture exclusion depends on the capture method.** The status indicator reports the Windows API result. To check Snipping Tool on your PC, choose a large bright crosshair, minimize the editor, and confirm the crosshair is visible. Press **Win + Shift + S** and snip across the center of the screen. Open the saved image and check that the background is intact and the crosshair is absent.

## Development

Clone the repository or extract a source ZIP. In the project folder, run these commands in PowerShell or Command Prompt.

```bat
.\Build.cmd
.\Build.cmd test
.\Sight.exe
```

The build uses the Windows .NET Framework C# compiler and embeds the artwork. The [automated checks](tests/) use simulated displays and GitHub responses, temporary files and local graphics. They cover HUD dragging and cancellation, screen selection and reconnection, launch and manual notifications, tray notices, release selection, anonymous access, redirect rejection, signature compatibility, crosshair geometry, animation and layout. Additional interactive checks run on a Linux virtual display under Mono.

For a physical Windows display test, put two monitors in extended mode with different scaling. Position the second to the left or above the first. Select it in Sight and check the center while the editor is on the other display. Try **Drag HUD** from both the editor and the tray. Confirm that clicks pass through to the underlying app after a drop. Disconnect and reconnect the screen, then restart Sight and check the saved choice and offsets. Repeat the Snipping Tool check on the selected screen.

### Package a release

Follow [the signing guide](docs/signing.md) after tests pass. Manual builds are unsigned unless a maintainer signs them separately. The Windows test job compiles and tests source with read-only repository access. It has no signing credentials and cannot publish a release.

The [C# source](src/) uses Windows Forms and System.Drawing. The [assets](assets/) directory includes the ready-to-build PNG and ICO files. To regenerate them, run `python assets/scenes.py` with Inkscape installed and `python assets/icon.py` with Inkscape and ImageMagick's `convert` command available.
