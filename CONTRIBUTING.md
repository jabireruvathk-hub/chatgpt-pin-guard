# Contributing

Keep changes small and explain the behavior and relevant limitations. Build with build.ps1 and run test.ps1. Test only disposable processes/windows unless the PC owner explicitly authorizes live interaction.

For UI changes, include Light/Dark screenshots without real PINs or chat content. For window-state changes, check minimize, close, tray restore, Alt+Tab and unrelated app interactions. Do not add system services, critical-process flags, process hiding, Task Manager restrictions or aggressive foreground loops.

Never commit local PIN/configuration files. Open an issue before large architectural changes. Do not market the guard as tamper-proof, unbreakable or a replacement for separate Windows accounts.
