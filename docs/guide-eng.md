# Light Dark Mode Toggle: quick guide

_Written by Claude (Claude Sonnet 5.6) on 29 Dec, 2026, for Alex Larkin._
_Copyright © 2026 SIL Global. SPDX-License-Identifier: MIT_

## What it does

Press your shortcut keys (**Ctrl + Alt + D** unless you changed them) to switch Windows between light mode and dark mode. The **Light Dark Mode Toggle** icon on your desktop and in the Start menu does the same.

## Changing its settings

Open **Light Dark Mode Toggle Settings** from the Start menu. Choose a color, tick the modes where the taskbar and title bars should show it, or choose new shortcut keys. Then click **Save**. **Try it** switches the mode once, so that you can see your choices.

## What it changes on your PC

It changes Windows' light or dark setting and, as you choose, the accent color. It adds a desktop icon, two Start menu entries, an entry under Installed apps and a few files, for your account only. In the settings window, **See exactly what changes** gives the full list.

## Troubleshooting

**An app does not switch.** In that app's own settings, set its theme to follow Windows (often called "System"). Close and reopen older apps.

**The shortcut keys do nothing.** Another program may use them. Open **Light Dark Mode Toggle Settings**, click the box with the keys, press other keys and click **Save**.

**The color does not show on the taskbar.** Open **Light Dark Mode Toggle Settings**, tick **Dark mode**, **Light mode** or both, and click **Save**. Windows can color the taskbar in light mode too.

**The settings file has a mistake.** The shortcut still switches the mode, but leaves the color alone. Open **Light Dark Mode Toggle Settings**: it names the line that is wrong. Saving there replaces the file.

**Something else is wrong.** Errors are written to a log file. Press the **Windows key + R**, paste the line below and press **Enter**:

`%LocalAppData%\LightDarkModeToggle\log.txt`

If there is no such file, no error has been recorded.

## Uninstalling

Open Windows **Settings > Apps > Installed apps**, find **Light Dark Mode Toggle** and choose **Uninstall**. Or click **Uninstall...** in the settings window. Your original accent color comes back, unless you have changed the color in Windows since. Windows stays in light or dark mode, as it is.

## More help

The full instructions are at <https://github.com/alex-larkin/light-dark-mode-toggle>
