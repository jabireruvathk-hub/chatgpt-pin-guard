# Desktop Privacy · ChatGPT PIN Guard for Windows

## Mac version — experimental beta

[Download for Mac](https://github.com/jabireruvathk-hub/chatgpt-pin-guard/releases/tag/mac-v0.1.0-beta.1) · [Free installation instructions](MAC_INSTALL.md) · [Mac source](mac/)

Separate Apple Silicon and Intel builds are available. Mac compilation and shared-code checks passed; live ChatGPT locking, Accessibility and device authentication still need testing on your Mac. These builds are not notarized. The Windows version is documented below.


**Keep your ChatGPT desktop session private without closing the app.**

![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-174E40) ![C%23](https://img.shields.io/badge/C%23-WinForms-174E40) ![License: MIT](https://img.shields.io/badge/License-MIT-174E40) ![Status](https://img.shields.io/badge/status-beta-8A5A20)

A lightweight, local PIN guard for the ChatGPT Windows app. Minimize ChatGPT to lock it, unlock with your PIN, and keep the guard quietly in the system tray. Includes automatic timeouts, Light/Dark/System themes, and an optional close-on-forced-exit feature.

**[Download the beta](https://github.com/jabireruvathk-hub/chatgpt-pin-guard/releases/tag/v10.0.0-beta.1)** · [Quick start](#quick-start) · [Build from source](#build-from-source) · [Known limits](#known-limits)

> A casual-access privacy tool, not a security boundary against someone sharing your Windows account. Separate Windows accounts provide stronger isolation. This independent project is not affiliated with OpenAI.

## Why use it?

Handing someone your unlocked PC should not require closing your ChatGPT workspace every time. Desktop Privacy hides ChatGPT's windows and asks for a PIN when you return. It runs locally, with **no API key, network requests, subscription, or ongoing AI credits required by the guard**.

## Features

- **Lock on minimize:** detects minimizing, hiding to the tray, or closing a previously visible ChatGPT main window.
- **Return through ChatGPT's own tray icon:** when locked ChatGPT becomes the foreground app again, the guard shows PIN entry and hides the app window.
- **Unlock and continue:** enter the PIN to restore/maximize ChatGPT, or activate its installed app entry.
- **Automatic locking:** configurable unlocked sessions of 1-480 minutes and PC-idle timeouts of 1-120 minutes.
- **Lock on sleep / Windows lock:** session notifications keep the guard locked after returning.
- **Instant lock shortcut:** **Ctrl + Alt + K**, when available.
- **Tray countdown:** check the remaining session time from the tray tooltip/menu.
- **PIN changes:** require the current PIN; PINs contain 6-32 digits.
- **Light, Dark, or System:** saved themes, native Windows text rendering, DPI awareness, and a matching lock icon.
- **Optional Windows startup:** off until enabled by the user.
- **Optional close-on-forced-exit:** Windows job objects can close successfully attached ChatGPT processes if the guard is forcibly terminated or crashes. Task Manager remains usable.

The current edition is portable: **no service, no restart watchdog, and no process-permission changes**. Its process name is `DesktopPrivacy.exe`; that cosmetic name does not hide it from Task Manager.

## Preview

| Dark | Light |
| --- | --- |
| ![Dark theme](docs/dark.png) | ![Light theme](docs/light.png) |

<details>
<summary>Settings and PIN changes</summary>

![Settings](docs/settings.png)

</details>

## Quick start

1. Download and extract the release ZIP into a folder you control. Keep the executable in that folder if you enable Windows startup.
2. Exit any older guard through its PIN-authorized tray menu first. Avoid force-ending a guard if its optional close-on-exit feature is armed.
3. Run **DesktopPrivacy.exe** and create a PIN. Existing portable users can place the executable beside their existing `pin.config`, `theme.config`, and `settings.config` to reuse them; never share those files.
4. Enter the PIN to return to ChatGPT. Minimize ChatGPT to lock it again.
5. Reopen ChatGPT from its own tray icon. If its window becomes foreground while locked, Desktop Privacy opens PIN entry. You can also open the guard directly from its own tray icon.
6. Use **Settings** to adjust timeouts or change your PIN. Saving settings immediately locks the app.

The executable is unsigned. If your Windows policy blocks it, review and build the source rather than weakening Windows security settings.

### Optional: close ChatGPT when the guard is ended

Enable **Settings → Close ChatGPT if the guard is ended or crashes**, then check the tray menu:

- **Armed:** all currently detected target processes were successfully attached.
- **Waiting:** ChatGPT is not currently detected.
- **Incomplete / Unavailable:** Windows refused some or all attachment; do not assume the close rule is fully active.

Ending the guard forcibly, or a guard crash, can **lose unsaved work** in attached ChatGPT processes. A normal PIN-authorized **Exit** disarms the rule and leaves ChatGPT running. The job allows newly spawned unrelated child apps to escape; no UI, CPU, memory, affinity, or priority limits are configured. This feature does not prevent reopening ChatGPT after the guard has stopped.

## Known limits

- Window checks run every **250 ms**. Content can briefly appear before it is hidden. A very fast minimize/reopen transition may be missed.
- The tray icon's native click handler is not replaced. The guard reacts when ChatGPT's window returns to the foreground. Some tray behaviors may restore without activation; open the guard's own tray icon in that case.
- The process target is `ChatGPT.exe` in the current Windows session. Browser sessions, other executable names, administrators, arbitrary same-account code, and physical/offline access remain outside its guarantees.
- Optional job attachment is checked approximately once per second. Windows packaged-app or existing-job restrictions can refuse attachment, and newly created processes leave a race interval.
- Portable PIN/settings files can be modified by someone with access to the same account. This is intentionally not marketed as tamper-proof or unkillable.
- Installed-app tray compatibility, multi-monitor/DPI setups, sleep/wake behavior, and everyday app switching still need broader interactive testing. This is an early beta, not a security audit.

## Privacy and PIN storage

The guard itself makes no network requests. PIN storage uses a random salt and **PBKDF2-SHA256, 200,000 iterations**, with atomic replacement on PIN changes. It stores a hash rather than the PIN. Five incorrect attempts cause a one-minute delay inside the running portable guard; restarting it resets that delay. Use a longer randomly chosen PIN.

Local files: `pin.config` (PIN hash/salt), `settings.config` (timeouts and optional close rule), and `theme.config` (appearance). These files are excluded by `.gitignore` and are never included in release packages.

## Build from source

Requirements: Windows 10/11, Windows PowerShell, and .NET Framework 4.7.2 or later. No NuGet packages are required.

```powershell
powershell.exe -NoProfile -File .\build.ps1
```

Output: `build\DesktopPrivacy.exe`.

Run isolated checks:

```powershell
powershell.exe -NoProfile -File .\test.ps1
```

Tests cover PIN/settings persistence and validation, atomic PIN rotation, old-PIN rejection, timeout/countdown boundaries, minimize/hide/close state transitions, native disposable-window checks, and Windows job behavior with disposable processes. They do not install services or attach to real ChatGPT processes.

## Development status

This release continues the portable guard under the name Desktop Privacy. An experimental service-based approach was withdrawn after a reported desktop-interaction regression. **No service code, installer, or affected service binaries are included in this repository or release.**

Please try this beta cautiously and report reproducible issues. Do not rely on it for high-stakes security or use it to lock another person's session without their permission.

## Contributing

Useful contributions include ChatGPT tray compatibility testing, accessibility and keyboard navigation, multi-monitor/high-DPI testing, and independent code review. See [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md). If the project helps you, a star makes it easier for other Windows users to find it.

## License

MIT. See [LICENSE](LICENSE).


