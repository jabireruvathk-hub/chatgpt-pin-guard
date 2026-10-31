# Desktop Privacy v10.0.0-beta.1

First public beta of the portable ChatGPT PIN Guard under the Desktop Privacy name.

- Lock when ChatGPT is minimized, hidden to its tray, or closed.
- PIN prompt when locked ChatGPT returns to the foreground, including usual tray reopening.
- Adjustable session/idle timeouts, PIN changes, Ctrl+Alt+K lock and tray countdown.
- Light, Dark and System themes; optional Windows startup.
- Optional Windows job-object close rule when the guard is forcibly ended or crashes.
- Source, build/test scripts, screenshots, and MIT license.

No service, supervisor, process-permission changes, or Task Manager restrictions are included. Private PIN files and personal settings are not shipped.

Download the ZIP, extract it, then run DesktopPrivacy.exe. Optional close-on-exit can lose unsaved work. Window polling can briefly expose content, packaged-app job attachment may fail, and same-account code can bypass the guard. Read the README before use. This beta still needs wider real-desktop testing.
