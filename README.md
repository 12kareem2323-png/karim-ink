<img src="docs/assets/velin-icon.png" width="72" height="72" alt="Velin app icon">

# Velin by Kareem

A personal whiteboard and notebook **made by Karim Eldamaty**. Draw, write, make diagrams and keep editable notes in native Windows and Mac apps.

[Website](https://12kareem2323-png.github.io/karim-ink/kareem/) · [Try the browser drawing pad](https://12kareem2323-png.github.io/karim-ink/mini/) · [Downloads](#download-velin) · [First-launch help](SUPPORT.md) · [Report a problem](https://github.com/12kareem2323-png/karim-ink/issues/new/choose)

## See Velin

| Mac Offline Preview 0.3.2 | Windows Test 6 |
| --- | --- |
| [![Velin Mac PDF notebook with an annotated drawing](docs/assets/velin-mac-notebook.webp)](docs/assets/velin-mac-notebook.webp) | [![Velin Windows drawing tools and local assistant](docs/assets/velin-windows-test6.png)](docs/assets/velin-windows-test6.png) |

## Download Velin

These are the latest published builds checked on **6 December 2026**. Windows and Mac have separate version numbers and release notes.

| Platform | Published build | Download | Release notes and checksums |
| --- | --- | --- | --- |
| Windows 11, Intel/AMD x64 | **1.0.0-test.6** | [Windows ZIP](https://github.com/12kareem2323-png/karim-ink/releases/download/velin-windows-v1.0.0-test.6/Velin-1.0.0-test.6-Windows-x64.zip) | [Windows Test 6](https://github.com/12kareem2323-png/karim-ink/releases/tag/velin-windows-v1.0.0-test.6) |
| macOS 14 or later, Apple Silicon | **Offline Preview 0.3.2** | [Mac ZIP](https://github.com/12kareem2323-png/karim-ink/releases/download/velin-mac-v0.3.2-offline/Velin-Offline-Preview-0.3.2-macOS-arm64.zip) | [Mac 0.3.2](https://github.com/12kareem2323-png/karim-ink/releases/tag/velin-mac-v0.3.2-offline) |

Extract the complete ZIP before opening `Velin.exe` on Windows or `Velin Offline Preview.app` on Mac. Windows builds are unsigned; the Mac preview is ad hoc signed and unnotarized. See [setup and download verification](SUPPORT.md) for first-launch instructions and SHA-256 values. Keep editable drawings backed up when testing a new build.

Both downloads include **Qwen2.5 0.5B** for the bundled local assistant. It can run without an API key; review its answers, especially calculations, units and engineering advice. Windows also offers optional OpenAI and Ollama connections. OpenAI needs your own key, internet access and separate API billing; Ollama requires a separately installed local service/model. The Mac offline preview uses its own library; the two apps do not promise identical features.

## Drawing and notes

The Windows build includes these tools. The Mac release notes describe the separate offline preview's feature set.

- Draw with adjustable pens, colours and paper backgrounds, with tablet pressure when the device and driver supply it.
- Make diagrams with selection, shapes, rulers, dimensions and maths/engineering symbols.
- Keep editable drawings locally, import images and export work to share. The Windows app uses `.engboard` drawings and supports PNG/JPEG/PDF export; Windows PDF output embeds a raster drawing.
- Use the Windows notebook, formula tools, calculator and 3D concept workspace alongside the whiteboard. See each platform's release notes for the tools included in that build.

Ordinary drawing and local saving need no account. Physical pressure, tilt, eraser and side-button behaviour still need checking with each tablet and driver. Full CAD constraints, circuit simulation, multiplayer and universal tablet compatibility are not claimed.

## What has been checked

The **Windows Test 6 release** reports 37 core checks, 22 service scenarios with 265 assertions, 87 workbench checks and 32 runtime checks. Runtime verification used Windows 11 ARM64 in Parallels with x64 emulation. This does not establish operation on every Intel/AMD PC or physical pen tablet.

The **Mac 0.3.2 release** reports launching the packaged app with network access denied, running offline inference, and PDF, image and editable-file save/reopen checks. Read the linked release notes for the exact scope and remaining limits.

## Source and support

The repository contains [Swift/SwiftUI/AppKit/Metal source](macos/) and [C#/WPF source](windows/). Use the source tag matching your download when reproducing a release, and consult [BUILDING.md](BUILDING.md) for build guidance. See [CONTRIBUTING.md](CONTRIBUTING.md) for focused fixes and pull requests.

Original code and assets are **MIT licensed**; bundled models and dependencies keep their own [third-party notices](THIRD_PARTY_NOTICES.md). [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Help and feedback](SUPPORT.md)

[itch.io listing](https://12kareem2323-png.itch.io/karim-ink) · [SourceForge listing](https://sourceforge.net/projects/karim-ink/) · [Release archive, including earlier SketchGlide builds](https://github.com/12kareem2323-png/karim-ink/releases). Use the GitHub release pages in the download table for current ZIPs. The itch.io page shows older branding, and SourceForge's automatic download may select a Windows ZIP on Mac.

The repository address remains `karim-ink` so existing links continue to work. The app is called **Velin** and the website is branded **Velin by Kareem**. Microsoft Store and Mac App Store listings have not been submitted or approved. [Publishing guidance](PUBLISHING.md) · [Publishing checklist](https://12kareem2323-png.github.io/karim-ink/publishing.html)

[Optional PayPal support](https://paypal.me/KEldamaty) goes directly to Karim Eldamaty's public PayPal page. Donations do not unlock features or buy a guaranteed support response; the app does not collect payment details.
