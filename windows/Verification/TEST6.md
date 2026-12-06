# Windows Test 6 local verification — 5 December 2026

Velin `1.0.0-test.6` was built and run locally after the recording safety, assistant usability and replay validation changes. This is a local preview, not a published release. Task #2 remains in testing for user review.

## Changes covered

- Stopping a recording freezes its editable board, frame timeline and audio metadata. An invalid destination retains the capture, with Retry and Save recording as available. Later canvas edits do not change the stopped lesson.
- A complete editable replay is saved before optional MP4 encoding. Encoder errors and timeouts preserve that checkpoint. Encoder exit, stderr and result handling are bounded. Capture cleanup follows successful persistence.
- A failed capture with no usable frames has an explicit discard confirmation, defaulting to No. Declining preserves it; confirming clears the temporary capture without changing the notebook or existing replay.
- Assistant task instructions are separate from the user excerpt allowance. Ask, Summarise, Explain and Show steps accept 1,800 offline input characters and reject 1,801 before execution. The selected route remains explicit. The compact panel includes a counter, wrapped actions, accessible names/status and keyboard controls.
- Replay loading rejects duplicate names, unexpected entries, missing assets and invalid sizes. Save-time source validation protects an existing destination from an unsupported capture.

## Fresh validation

| Check | Result |
| --- | --- |
| .NET 10.0.404 restore with locked dependencies and self-contained win-x64 publish | Passed; no reported compiler warnings/errors |
| Core verification | 37 passed, 0 failed |
| Service verification | 22 cases, 265 assertions passed |
| Workbench logic verification | 87 passed, 0 failed |
| Windows launch and close | Exit code 0 |
| Windows runtime verification | 32 passed, 0 failed; exit code 0 |
| Portable ZIP | All entries checked by packaging; 1,037 entries; packaged EXE/DLL match host publish and Windows-tested hashes |
| Staged source preservation | Original staged binary-diff SHA-256 unchanged |

Portable suites run production logic on macOS with their documented WPF/geometry substitutes. They do not replace Windows UI checks. The native run used Windows 11 build 26200 in the Parallels VM `Velin Windows 11 Test`: **ARM64 OS, X64 application under emulation**, four virtual CPUs, 4 GB RAM, rendering tier 2 and system DPI scale 2. It used the app's isolated test library/preferences and synthetic content.

The first native run passed 28/31 checks. Offline text, ONNX maths and OCR failed because the VM lacked the Microsoft Visual C++ runtime; the text runner exited with `0xC0000135` (required DLL missing). The official Microsoft x64 redistributable from `https://aka.ms/vs/17/release/vc_redist.x64.exe` was downloaded into the VM, its Authenticode signature was verified as Valid/Microsoft Corporation, and installation exited 0. Installed runtime: `v14.44.35211.00`. All three checks passed on the final run. The assistant now gives actionable guidance for this missing-DLL error.

The final offline summary returned “A resistor reduces the current flowing in a circuit.” in 43,115 ms. That measurement is from this constrained VM with x64 emulation; it is not a native Intel/AMD performance estimate or a broad answer-quality evaluation.

## Recording and layout evidence

The native retry test fails first against a missing parent folder and then a directory used as a file destination. It verifies retained frames, the original board and removed private notes/links, then saves successfully elsewhere and verifies temporary capture cleanup. A separate synthetic WAV test checks frozen audio metadata/bytes, immutable caller buffers, and a readable checkpoint before an injected encoder timeout. Another check times out and terminates a real child process. An injected asynchronous first-frame write failure verifies both declined and confirmed discard without changing the notebook.

The assistant inspector was opened at window widths 640, 760 and 1000 DIPs, in light and dark themes. Content layout transforms of 100%, 125% and 150% were exercised; **Windows system DPI was 200% throughout**, not changed by these tests. All six combinations had zero horizontal scroll extent and accessible control names. Keyboard access and 1,800/1,801 boundaries passed in all four modes. At 640 DIPs/100% content scaling, the full Send button fits before scrolling. The answer remains reachable through vertical scrolling and keyboard focus.

The final light/dark 640-DIP views, dark answer view and enlarged-content view were visually inspected. Text, wrapping, controls and blue/glass styling were readable. An earlier screenshot exposed a partially hidden Send button; spacing was reduced and a viewport assertion added before the final passing run. The runtime report retains `visualInspectionRequired: true` as the automated runner's generic reminder; this document records the subsequent inspection.

## Artifacts

Host artifact root:

`/Users/karim/Documents/Velin/Builds/Windows-2026-12-05-first-batch`

- `Package/Velin-1.0.0-test.6-Windows-x64.zip` — 527,938,918 bytes.
- `Package/SHA256SUMS.txt` — package SHA-256 `37e13a23a25abd7fba876a1acea60ec864e1f09635996083fd1eb19527cd1d59`.
- `Verification/windows-runtime-results.json` and `execution.json` — final checks, architecture, exit codes and tested file hashes.
- `Verification/assistant-*.png` and `assistant-layout-results.json` — compact appearance and layout measurements.
- `Verification/recording-retry-result.json`, `recording-failed-capture-discard.json`, replay/MP4/WAV fixtures — recording evidence.
- `Velin-Test6-Verification.zip` — all 56 files/directories exported from the final Windows evidence folder.
- `core-verification-results.json`, `logic-results.json`, `services.log`, `build.log`, `package.log`, `runtime-setup.log` and `initial-windows-runtime-results.json` — portable checks, build/package output and prerequisite diagnosis.

The same final application is extracted in Windows at `C:\Users\karee\Downloads\Velin Test 6 - Local Batch`. The existing Test 4 app and user library were preserved.

## Boundaries

This batch updates Windows. The older repository Mac tree was not used to replace the installed Mac builds. There was no commit, push or release publication. The 13 pre-existing staged files remain staged with original binary-diff SHA-256 `75376464e7a4c2ca7118b90292ceb5e71dc81e78b1ae4b18a6b8fb7cd6f1b170`; this batch's changes remain unstaged for review.

Physical tablet pressure/tilt and driver behavior still need hardware testing. The checks did not use live OpenAI or Craft accounts or a physical microphone; audio coverage used synthetic WAV data. Recording retry works while the app is open; the saved checkpoint protects encoding after stop. Recovery from a crash during live recording before the first successful save is not implemented. Editable replay still contains the final board only, rather than an editable multipage history.
