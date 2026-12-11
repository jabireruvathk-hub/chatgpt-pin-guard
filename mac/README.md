# Desktop Privacy for Mac — experimental 0.1.0

This is a Mac-specific host reusing the Windows guard's PIN, settings and window-lock policy source. It targets macOS 14+, with separate Apple Silicon and Intel builds. ChatGPT itself must support your Mac.

Move Desktop Privacy.app to Applications, open it, choose the installed ChatGPT app if needed, grant Desktop Privacy **Accessibility** access in System Settings > Privacy & Security, then create your guard PIN. The app shows a warning until monitoring is available. A real Mac test is required before relying on it.

Features: menu-bar access; PIN unlock and authorized exit; hold-to-show PIN; Compact/Comfortable; Light/Dark/System; PIN changes; access and idle timeouts; lock on observed standard-window minimizing, hiding and closing; restore/launch selected ChatGPT on unlock; optional account-device authentication and next-login launch. Settings require the current guard PIN. The target is matched to the exact selected app bundle path and its bundle identifier, not all OpenAI apps. Only standard windows are monitored to avoid ordinary file dialogs.

The native authentication prompt may accept Touch ID **or this Mac account's password**. Anyone enrolled for that account can authenticate. Device authentication defaults off; your separate guard PIN remains available. No biometric data or account password is stored.

Limitations: window polling can expose a reopened window briefly; Accessibility may fail or be revoked; app versions may expose different window roles; failed monitoring is displayed as protection needing attention. Sleep/resume is inferred from a monitoring gap; instant screen-lock notifications and a global lock shortcut are not implemented in this beta. A force-quit stops protection and does not close ChatGPT. No service, system-wide overlay, process hiding or Activity Monitor restrictions are used. Someone sharing your account can bypass the guard. It is a convenience privacy utility, not a security boundary.

Builds are self-contained .NET applications; no .NET installation is needed to run. They are ad-hoc signed for integrity, **not Developer ID signed or notarized**. macOS may block downloaded builds. Use Apple's normal per-app Open Anyway flow only after reviewing the source and trusting the build; this project does not disable Gatekeeper globally. No signing credentials are configured.

Local state is kept under the user application-data directory in DesktopPrivacy. Do not publish its pin.config or settings. Start-at-login creates only the guard's own user LaunchAgent; it takes effect on the next login and can be switched off in Settings.

Build on Mac with .NET 10 SDK and Xcode command-line tools: `bash build-mac.sh osx-arm64` or `bash build-mac.sh osx-x64`. `dotnet run --project tests/CoreTests.csproj` tests shared logic. Passing these tests or producing an app bundle does not validate live ChatGPT, Accessibility, menu-bar or device-authentication behavior.
