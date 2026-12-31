# Light Dark Mode Toggle

_README written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin. Code written by Claude (Claude Sonnet 5.6) on 28 and 29 Dec, 2026._
_Copyright © 2026 SIL Global. SPDX-License-Identifier: MIT_

**English** | [Español](README.es.md)

Switch Windows 11 between light mode and dark mode with one shortcut key. You can also choose a color for the taskbar and title bars.

<img src="docs/images/compact-light-eng-200.png" width="486" alt="The Light Dark Mode Toggle setup window. It shows a light mode preview and a dark mode preview, the color, the desktop icon and the shortcut Ctrl + Alt + D. Below are the buttons Customize, Try it, Install, and Troubleshooting and README.">

- Press **Ctrl + Alt + D** (or keys you choose) to switch.
- Pick a color, or keep the color Windows already uses.
- Available in English and Spanish. It follows the language of Windows.
- No administrator password needed. It installs for your account only.

It is made for Windows 11. It has not been tested on Windows 10.

## Download and install

1. Open the [releases page](https://github.com/alex-larkin/light-dark-mode-toggle/releases). Under **Assets**, download **LightDarkModeToggle.exe**. Your browser may hold the file back, saying it "isn't commonly downloaded", because the app is new and not signed. In Microsoft Edge, click the three dots (**...**) beside the download, then **Keep**, **Show more** and **Keep anyway**. Do this only if you trust the source. Other browsers have something similar.
2. Double-click the downloaded file.
3. Windows will probably warn you. See [the warning below](#the-windows-warning).
4. A window opens. Press **Try it** to see the change, or **Customize...** to choose a color and shortcut keys.
5. Press **Install**.

After installing, you can delete the downloaded file. The app keeps its own copy.

**Try it** and **Install** change your Windows settings right away. If you press **Try it** and then close the window without installing, your mode and colors go back to how they were. A color you picked in Windows Settings in the meantime is kept.

The **Troubleshooting and README** button opens a one-page guide as a PDF.

### The Windows warning

This app is **not signed**. Signing is how a publisher proves who made a program. So Windows does not know it, and may show a blue box titled **Windows protected your PC**. To continue, click **More info**, then **Run anyway**. Only do this if you trust the source. [Is it safe?](#is-it-safe) explains how to check.

Some Windows 11 PCs have **Smart App Control** turned on. On those PCs, Windows will probably block this app completely. There is no way to allow just this one app.

### Updating

Download the new version and double-click it. The button says **Update**. Your choices are kept.

## Using it

- Press your shortcut keys, or double-click the **Light Dark Mode Toggle** icon, to switch.
- To change the color or keys, open **Light Dark Mode Toggle Settings** from the Start menu. Make your choices and click **Save**.
- A shortcut needs at least two of Ctrl, Alt and Shift, with a letter, a number or F1 to F11.
- If another shortcut or program already uses your keys, the window asks you to choose others. It cannot always find this.
- If your shortcut keys do nothing, sign out of Windows and sign in again. That can make them work.

The settings window after installing, here with Ctrl + Alt + E chosen as the shortcut:

<img src="docs/images/settings-eng.png" width="487" alt="The settings window, titled Light Dark Mode Toggle v2.0.0. It has light and dark mode previews, the accent color choices, check boxes for showing the color in each mode, the shortcut Ctrl + Alt + E, links to open the settings file and to uninstall, and the buttons Troubleshooting and README, Try it, and Save.">

## What it changes on your PC

Everything is for your account only. In the window, **See exactly what changes** shows this list too.

### Windows settings

Windows keeps its settings in the **registry**. These are the values the app changes, all under `HKEY_CURRENT_USER`:

| What | Key | Value |
|---|---|---|
| Light or dark mode for apps and Windows | `SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize` | `AppsUseLightTheme`, `SystemUsesLightTheme` |
| Color on Start and the taskbar (on or off) | the same key | `ColorPrevalence` |
| Color on title bars (on or off) | `SOFTWARE\Microsoft\Windows\DWM` | `ColorPrevalence` |
| The color of title bars | `SOFTWARE\Microsoft\Windows\DWM` | `AccentColor`, `AccentColorInactive` |
| The color and its shades | `SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Accent` | `AccentPalette`, `AccentColorMenu`, `StartColorMenu` |
| Whether Windows picks the color from your wallpaper | `Control Panel\Desktop` | `AutoColorization` |

Good to know:

- The color values and `AutoColorization` change only if you **choose a color**. Then the color becomes your Windows accent color. That also changes **buttons, links and highlights** in Windows and some apps, in both modes.
- The taskbar and title bars show the color only in the modes you tick. This works in light mode too.

The app also adds two keys of its own:

- `Software\LightDarkModeToggle`: a copy of your original settings, made before the first change.
- `Software\Microsoft\Windows\CurrentVersion\Uninstall\LightDarkModeToggle`: the entry in **Installed apps**.

### Files and shortcuts

| What | Where |
|---|---|
| The app | `%LocalAppData%\Programs\LightDarkModeToggle\LightDarkModeToggle.exe` |
| Your choices | `%AppData%\LightDarkModeToggle\settings.yaml` |
| The error log (`log.txt`) and the guide, if you open it | `%LocalAppData%\LightDarkModeToggle\` |
| **Light Dark Mode Toggle** (with the shortcut keys) and **Light Dark Mode Toggle Settings** | Start menu |
| **Light Dark Mode Toggle** icon | Desktop |

**Installing replaces a desktop shortcut that is already named "Light Dark Mode Toggle".** The desktop icon is added only when you install. If you delete it, saving or updating does not bring it back.

A guide opened before installing is saved in `%TEMP%\LightDarkModeToggle\`.

## How to uninstall

Open Windows **Settings > Apps > Installed apps**, find **Light Dark Mode Toggle** and choose **Uninstall**. Or click **Uninstall...** in the app's settings window. If the guide is open in a PDF app, close it first.

Uninstalling removes the app, its shortcuts, your choices, the log and the guide. It also:

- puts the color on the taskbar and title bars back on or off, as it was before;
- puts your original color back, **unless the color was changed in Windows Settings after the app last set it**. Then that color is left alone;
- leaves Windows in the light or dark mode it is in now.

Some files stay in your temporary folder (`%TEMP%`): a guide opened before installing, and the copy of the app that did the uninstalling. That copy always stays. Its name is `LightDarkModeToggle-uninstall-` followed by letters and numbers, then `.exe`. You can delete these files.

If the app is gone but **Installed apps** still lists it, run the downloaded file again, click **Install**, and then uninstall it.

## Editing the settings file

You do not need to do this. The window does the same. But if you like, click **Open settings file** in the settings window. It opens in Notepad:

```yaml
accent_color: "#E81123"        # or "windows" to keep the current Windows accent
dark_mode_use_accent: true
light_mode_use_accent: false
```

- `accent_color`: a color such as `"#E81123"`, or `windows`.
- `dark_mode_use_accent` and `light_mode_use_accent`: `true` or `false`.
- All three lines must be there.
- Changing the color to `windows` in this file leaves the current color in place. To get your original color back, choose **Use my Windows color** in the window and click **Save**.

Save the file. The change applies the next time you switch.

**Saving from the window rewrites this file, so any comments you added are lost.**

If the file has a mistake, the shortcut still switches the mode but leaves the color alone. Open the settings window to see which line is wrong.

## Is it safe?

The source code is public, so anyone can check it. You can also check that your download is the file that was published.

### Check the checksum

A checksum is a long code made from a file. If the file changes, the code changes. Open **PowerShell** from the Start menu and paste these two lines:

```powershell
Get-FileHash -LiteralPath "$HOME\Downloads\LightDarkModeToggle.exe" -Algorithm SHA256
Get-Content -LiteralPath "$HOME\Downloads\LightDarkModeToggle.exe.sha256"
```

For the second line, also download **LightDarkModeToggle.exe.sha256** from the same release. The two long codes must match. Capital and small letters do not matter.

A file you downloaded more than once may have a number in its name, such as `LightDarkModeToggle (1).exe`. In these commands, and in the one in the next section, use the name of the file you downloaded.

### Check where it was built

Each release has an **attestation**: GitHub's signed record that it built the file from this project's code. To check it, you need the [GitHub CLI](https://cli.github.com/). Sign in with `gh auth login` if asked. Then run:

```powershell
gh attestation verify "$HOME\Downloads\LightDarkModeToggle.exe" --repo alex-larkin/light-dark-mode-toggle
```

These checks show where the file came from. They do not show that the code is harmless.

### Ask an AI to review the code

Paste this into an AI assistant that can read web pages:

```text
Please review the source code at https://github.com/alex-larkin/light-dark-mode-toggle
before I run its program on my Windows PC. It is a small app that switches light
and dark mode. Check what it changes in the registry and in my files, whether it
uses the network, whether it starts other programs, how it uninstalls, and
whether the build workflows publish exactly what the source code builds. Tell me
about anything risky or surprising, and say what you could not check.
```

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## Command line (for scripts)

| Command | What it does |
|---|---|
| `LightDarkModeToggle.exe` or `--settings` | Opens the window. |
| `--toggle` | Switches the mode once. |
| `--install --quiet` | Installs, or updates, without any window. |
| `--uninstall --quiet` | Uninstalls without asking. |

Without `--quiet`, `--uninstall` asks first. It is what **Installed apps** uses.

**Exit codes:** `0` success, `1` failure, `2` arguments not recognized. The app is a window program, so a script must wait for it to get the code:

```powershell
$run = Start-Process -FilePath ".\LightDarkModeToggle.exe" -ArgumentList "--install", "--quiet" -Wait -PassThru
$run.ExitCode
```

**A quiet install changes nothing and returns `1`** when:

- a newer version is already installed;
- the settings file has a mistake;
- the app is busy or still open;
- there are no shortcut keys from before to keep, and another shortcut already uses Ctrl + Alt + D. (It does not check for keys held by a running program.)

A first quiet install uses your Windows color and Ctrl + Alt + D. If a settings file or the app's Start menu shortcut is left from before, it keeps those settings or keys instead. An update keeps your settings and keys.

**`--uninstall --quiet` returns `0` as soon as its temporary copy has started.** A script cannot see a failure after that; look in `%LocalAppData%\LightDarkModeToggle\log.txt`. The temporary copy (`LightDarkModeToggle-uninstall-*.exe`) always stays in `%TEMP%`. You can delete it.

## Adding a language

All text in the app is in `src/LightDarkToggle/LightDarkToggle_String_ID_Translations.yaml`.

1. Under `meta:` > `fallbacks:`, add the three-letter (ISO 639-3) language code and the language to use when text is missing, such as `fra: eng`.
2. Under each string, add a line with that code and the translation.
3. Keep the layout: two-space indentation and one-line values. Put a value in double quotes if it contains `: ` or starts with a symbol. Use `\n` for a line break.
4. Run the tests, then build.

The PDF guide is separate. It exists in English and Spanish, and other languages get the English one. Adding a guide needs a code change in `UI/GuideOpener.cs`.

## Building from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The app targets .NET Framework 4.8, which is part of Windows 11.

```powershell
dotnet build --configuration Release
dotnet test --configuration Release
```

The app is the single file `src\LightDarkToggle\bin\Release\net48\LightDarkModeToggle.exe`. The tests use stand-ins and temporary folders, so they do not change your theme.

The guides in `src/LightDarkToggle/Assets/` are PDF copies of `docs/guide-eng.md` and `docs/guide-spa.md` (A4, one page each). Make them again after editing those files.

## License

[MIT](LICENSE). Copyright © 2026 SIL Global.
