# Velin help

[Website](https://12kareem2323-png.github.io/karim-ink/) · [Current downloads](README.md#download-velin) · [Report a problem](https://github.com/12kareem2323-png/karim-ink/issues/new/choose)

The latest published builds checked on **6 December 2026** are **Windows 1.0.0-test.6** and **Mac Offline Preview 0.3.2**. Download the version for your platform, and keep your existing editable files backed up before trying it.

## Verify your download

Use these exact GitHub release files, or check that a mirror supplies the same version and SHA-256 value:

| Platform | Official file | SHA-256 |
| --- | --- | --- |
| Windows | [Velin-1.0.0-test.6-Windows-x64.zip](https://github.com/12kareem2323-png/karim-ink/releases/download/velin-windows-v1.0.0-test.6/Velin-1.0.0-test.6-Windows-x64.zip) | `37e13a23a25abd7fba876a1acea60ec864e1f09635996083fd1eb19527cd1d59` |
| Mac | [Velin-Offline-Preview-0.3.2-macOS-arm64.zip](https://github.com/12kareem2323-png/karim-ink/releases/download/velin-mac-v0.3.2-offline/Velin-Offline-Preview-0.3.2-macOS-arm64.zip) | `446f0eff863197bf3ea7eef3f368ca81b84cf16b2905bb1e04fcdbe73a21e353` |

In Windows PowerShell, from the folder containing the downloaded ZIP:

```powershell
Get-FileHash -Algorithm SHA256 .\Velin-1.0.0-test.6-Windows-x64.zip
```

In Mac Terminal, from the folder containing the downloaded ZIP:

```sh
shasum -a 256 Velin-Offline-Preview-0.3.2-macOS-arm64.zip
```

Compare the full value, ignoring letter case. If it differs, do not open the file; download it again from the linked release. [Windows release notes](https://github.com/12kareem2323-png/karim-ink/releases/tag/velin-windows-v1.0.0-test.6) · [Mac release notes](https://github.com/12kareem2323-png/karim-ink/releases/tag/velin-mac-v0.3.2-offline)

## Windows first launch

The Windows ZIP targets **Windows 11 Intel/AMD x64**. Choose **Extract All**, then open `Velin.exe` from the extracted folder. Keep its DLLs, resources and bundled model together; do not copy the executable out on its own. The .NET runtime is included.

This test build is **unsigned**, so Windows may show an unknown-publisher or SmartScreen warning. Verify the official file and keep Windows security enabled. If native OCR reports a missing runtime, use [Microsoft's official x64 Visual C++ runtime](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist).

Runtime QA used Windows 11 ARM64 in Parallels under x64 emulation. Physical Intel/AMD hardware and tablet pressure, tilt, eraser and side buttons still require device-specific testing. Do not apply setup helpers or Scoop manifests for an earlier SketchGlide release to this ZIP; use this release's own instructions.

## Mac first launch

The Mac offline preview is for **Apple Silicon, macOS 14 or later**. Extract the official ZIP and move `Velin Offline Preview.app` to Applications. Keep the app bundle intact so its bundled model and resources remain available.

This preview is **ad hoc signed and unnotarized**. macOS may block first launch. After verifying the download, follow [Apple's per-app first-launch guidance](https://support.apple.com/en-gb/102445), including **System Settings → Privacy & Security → Open Anyway** when offered. Keep system security protections enabled. The minimum target version is not a claim that every supported macOS version has been runtime-tested.

The Mac offline preview has its own library and a different feature set from Windows. Back up its editable files and use its own open/save commands; do not assume that every Windows document or tool is interchangeable.

## Bundled assistant and drawings

Both current downloads bundle **Qwen2.5 0.5B** for local assistant use without an API key. The bundled model is a small model and can make mistakes. Review generated text, calculations, decimal points, units and symbols before using them in your work. Ordinary drawing and local saving work without an account.

Windows also supports optional OpenAI and Ollama connections. OpenAI requires internet access, your own API key and separate API billing. Ollama requires its own local installation and model. These optional routes are separate from the bundled assistant.

Back up editable drawings before installing another preview. On Windows, keep the original `.engboard` and `.karim3d` files alongside any exported copies. PDF and image exports are not replacements for editable originals. Full handwriting-to-LaTeX, full CAD simulation, live native Notion embedding and universal tablet support are not promised. [Privacy](PRIVACY.md) describes local files and optional services.

## Report a problem

Include the app version, operating system and processor, the steps that caused the problem, and what you expected to happen. For pen issues, include the tablet model and driver version. Attach a made-up sample where useful. Do not post private notes, credentials or account screenshots. Use [GitHub issues](https://github.com/12kareem2323-png/karim-ink/issues/new/choose); see [SECURITY.md](SECURITY.md) for security reports.

[itch.io](https://12kareem2323-png.itch.io/karim-ink) and [SourceForge](https://sourceforge.net/projects/karim-ink/) also host the project. Check the version and hash against the official file table before using a mirror download. [Earlier releases, including SketchGlide](https://github.com/12kareem2323-png/karim-ink/releases), remain available as an archive and are not the current setup instructions.

[Optional PayPal support](https://paypal.me/KEldamaty) goes directly to Karim Eldamaty's public PayPal page. Donations do not unlock features or buy guaranteed support.
