# Velin publishing checklist

Made by Karim Eldamaty. Publication links checked **6 December 2026**. The published builds are **Windows 1.0.0-test.6** and **Mac Offline Preview 0.3.2**; later development work is not a published download.

## Official website and downloads

- **Website:** [Velin on GitHub Pages](https://12kareem2323-png.github.io/karim-ink/). This is the canonical website and is hosted remotely.
- **Windows:** [Test 6 release notes and checksums](https://github.com/12kareem2323-png/karim-ink/releases/tag/velin-windows-v1.0.0-test.6) · [Windows x64 ZIP](https://github.com/12kareem2323-png/karim-ink/releases/download/velin-windows-v1.0.0-test.6/Velin-1.0.0-test.6-Windows-x64.zip).
- **Mac:** [Offline Preview 0.3.2 release notes and checksums](https://github.com/12kareem2323-png/karim-ink/releases/tag/velin-mac-v0.3.2-offline) · [Apple Silicon ZIP](https://github.com/12kareem2323-png/karim-ink/releases/download/velin-mac-v0.3.2-offline/Velin-Offline-Preview-0.3.2-macOS-arm64.zip).
- **Project listings:** [itch.io](https://12kareem2323-png.itch.io/karim-ink/) and [SourceForge](https://sourceforge.net/projects/karim-ink/). A listing may retain an older title, screenshot or file. Check its exact version and checksum against the official GitHub release before treating it as current.

Both current downloads bundle **Qwen2.5 0.5B** for local assistant use. Windows and Mac have different feature sets and verification coverage. The Windows ZIP is unsigned; the Mac preview is ad hoc signed and unnotarized. [First-launch help and SHA-256 values](SUPPORT.md) · [Privacy](PRIVACY.md)

## Before publishing another build

1. Identify an immutable source commit and build each platform from that source. Preserve the existing published assets and tags.
2. Test the actual packaged app: launch, drawing, save/reopen, exports and the included offline model. Record the OS, processor, runtime environment and limits. Tablet checks require the physical device and driver.
3. Publish the correctly named ZIPs with checksums and release notes. Verify a fresh download against those checksums.
4. Update the README, website, help, privacy wording, screenshots and mirror listings to the versions actually published. Use the Velin name and current icon; keep each screenshot labelled with its platform/build.
5. Check the live pages and download buttons after deployment. Confirm that mirror downloads match the official files; an upload alone does not verify the listing's title or links.

Windows Test 6 reports runtime checks in Windows 11 ARM64 under Parallels x64 emulation. Mac 0.3.2 reports packaged network-denied launch and offline inference checks, plus PDF, image and editable-file tests. Neither establishes universal hardware or tablet support. See the linked release notes for exact coverage.

## Microsoft Store and Mac App Store

**Neither Store listing has been submitted or approved.** Direct GitHub or mirror publication does not create a Store listing. Check the providers' current account eligibility, fees and identity requirements rather than relying on older cost estimates.

For Microsoft Store, follow [Microsoft's account guidance](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account?tabs=individual), obtain the correct package identity, create a Store package and include runtime, model and licence resources. Test that package and run Windows App Certification Kit before submission. The portable ZIP is not a Store package. [Desktop packaging](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/dotnet/package-app) · [Distribution paths](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/choose-distribution-path) · [Signing guidance](https://learn.microsoft.com/en-us/windows/msix/package/sign-msix-package-guide)

For Mac App Store, follow [Apple's membership requirements](https://developer.apple.com/help/account/membership/program-enrollment/) and prepare an appropriately sandboxed, signed Store build with accurate privacy and support information. Review file access, tablet input, credentials, optional services and payment links against [Apple's review rules](https://developer.apple.com/app-store/review/guidelines/). A preview ZIP is not a Store submission. Trusted direct Mac distribution requires the appropriate Developer ID signing and notarization process; these published previews are not notarized. [Mac distribution guidance](https://developer.apple.com/macos/distribution/)

After either Store approves a submission, verify a fresh installation from the Store before describing that route as available.

## Historical material and other channels

[Release archive](https://github.com/12kareem2323-png/karim-ink/releases) includes earlier SketchGlide builds, setup helpers and creator material. Older promotional images, scripts and the SketchGlide Scoop bucket do not describe the current Velin downloads. Review and update any reused material before sharing it.

The [Store preparation kit](StoreSubmission/README.md) and [publishing route notes](Distribution/FREE-PUBLISHING-OPTIONS.md) are historical planning material, not proof of an approved listing, current fees or a validated installer. Product Hunt, AlternativeTo, MacUpdate, Show HN and WinGet are not advertised here as current distribution channels. Each would need its own verified account, submission requirements and package checks.

The [website download-channel guide](https://12kareem2323-png.github.io/karim-ink/publishing.html) identifies the current releases, mirror listings and historical routes. It does not submit an app, upload a release or obtain Store approval.
