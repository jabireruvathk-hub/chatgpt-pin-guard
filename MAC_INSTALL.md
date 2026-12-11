# Install Desktop Privacy on a Mac — free, experimental beta

Download from the [Mac release](https://github.com/jabireruvathk-hub/chatgpt-pin-guard/releases/tag/mac-v0.1.0-beta.1):
- [Apple Silicon (M-series)](https://github.com/jabireruvathk-hub/chatgpt-pin-guard/releases/download/mac-v0.1.0-beta.1/DesktopPrivacy-mac-osx-arm64-beta.zip)
- [Intel](https://github.com/jabireruvathk-hub/chatgpt-pin-guard/releases/download/mac-v0.1.0-beta.1/DesktopPrivacy-mac-osx-x64-beta.zip)

1. Check Apple menu > About This Mac for Apple M-series versus Intel.
2. Extract the ZIP and move Desktop Privacy.app to Applications.
3. Try opening it. If macOS says the developer cannot be verified, open System Settings > Privacy & Security, find Desktop Privacy, choose Open Anyway, authenticate, and confirm Open. Follow [Apple's per-app instructions](https://support.apple.com/en-us/102445); do not disable Gatekeeper globally. If macOS reports malware or a damaged app, stop and report the exact message.
4. In System Settings > Privacy & Security > Accessibility, add or enable Desktop Privacy. Restart the guard if needed.
5. Choose your installed ChatGPT app if required, then create a separate guard PIN. Use the menu-bar icon to reopen the guard.
6. First test unlock, minimize/hide ChatGPT, and reopen it. Check that unrelated apps remain usable. Exit through the guard's PIN-protected menu.

No paid Apple developer account or .NET runtime installation is needed to try these builds. They are self-contained, ad-hoc signed, and NOT Developer ID signed or notarized.

Build status: [GitHub run 48290066451](https://github.com/jabireruvathk-hub/chatgpt-pin-guard/actions/runs/48290066451) successfully compiled both architectures and ran shared-code checks on macOS. The source revision used for these assets is 2028fd4312a1c2571badbd31e151ff01bcab158c. Compilation and fixtures are not verification of live ChatGPT locking, permission behavior or Touch ID on your Mac.

This is a convenience privacy utility, not a security boundary for people sharing the same account. Force-quitting it ends protection; polling may briefly expose a reopened window. Device authentication is optional and accepts credentials enrolled for the Mac account, potentially including its login password. It defaults off.

The Windows release is separate. This publication does not replace it or change its button focus outline.
