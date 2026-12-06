# Velin for Windows

A native Windows whiteboard by **Karim Eldamaty**. This is the portable **Windows 11 x64 test build** for Intel and AMD processors. The ZIP includes the .NET Desktop Runtime. WPF uses Windows graphics acceleration where the driver supports it, with software rendering available on lower-tier graphics.

## Open Velin

1. Download the Windows x64 ZIP and SHA-256 checksum from the release page.
2. Choose **Extract All**, then open **Velin.exe** from the extracted folder. Keep the whole folder together.
3. Keep your editable drawings backed up. This Test build is unsigned, so Windows can show an unknown-publisher or SmartScreen prompt. Download from the official GitHub release.

If an offline recognition tool reports a missing native runtime DLL, use Microsoft's [Visual C++ x64 Redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist).

## Draw and annotate

- Ten pen types with colour and pressure settings, Windows Ink tablet input, undo/redo, editable copy and paste, sixteen paper patterns, and drawing tools for shapes and millimetre dimensions. The **Guides** menu includes rulers, triangles and a protractor.
- Light, dark and system appearance, floating glass toolbars, and a solid fallback for Windows high contrast, disabled transparency and software rendering.
- The Mac build 116 ink model runs locally. Use **Ink assist** to pick **Hold to snap**, **Snap on release**, or **Shape snapping off**. Ctrl+Z after a snap restores the freehand ink. Lines stay unselected after drawing.
- Open a PDF using **PDF** or Ctrl+O. Use **PDF** for page thumbnails, page navigation, source text search and current/range/all export. Ctrl+F opens PDF text search. Search and copy need selectable source text. PDF export preserves the original page contents and adds a high-resolution raster annotation layer. Keep the editable page in Velin to revise your notes.
- Browse maths and engineering symbols, open the formula and 3D sketch workbenches, and use the local handwriting and single-symbol recognition tools. The built-in offline assistant can summarise short text, explain a topic or show steps. It processes text on your PC. Choose a separate Ollama model or your own OpenAI API key in AI settings if you prefer.
- **PDF → Place PDF pages on a whiteboard** stacks selected pages with room to write around them. On a notebook, use **Paper** to extend the page down or right.
- **Ink assist → Line angle increments** sets 15°, 30°, 45° or 90° snapping. The bundled ink, text and single-symbol tools work offline on the CPU.
- **Record** captures the canvas. Choose microphone audio when you want narration. Stop to save an editable Velin replay, an MP4 where Windows media encoding is available, and a separate WAV when you recorded a microphone. Open the replay to watch or make an editable copy of its last page.
- Windows Ink uses the pressure, tilt and buttons exposed by tablet drivers. XP-Pen, Huion, Wacom, Xencelabs and other brands use that same input route. Pen-specific behaviour depends on the installed driver.

For a black canvas or graphics-driver launch issue, close Velin and start the extracted app with `Velin.exe --safe-graphics`.

## Built-in offline assistant

Open the assistant, paste a short excerpt, choose **Summarise**, **Explain** or **Show steps**, then click **Send**. The ZIP includes Qwen2.5 0.5B Instruct (Q4_0), and its CPU runner loads only for a request. Review generated answers before using them, especially calculations and units. The model weights add about 409 MiB to the extracted app. Actual RAM during generation depends on the machine. A Windows PC without the Microsoft Visual C++ x64 runtime may need the [official redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist).

The built-in assistant accepts up to **1,800 characters of your question or excerpt** in every task mode. Its counter explains excess text before sending. Use **Ctrl+Enter** to send, **Escape** to cancel a running request, and Tab to reach the controls. Actions wrap in compact windows; scroll down to read or copy the answer. Your selected route stays selected, including when a request fails.

## Recording save recovery

If the chosen destination cannot be written, recording stops and the button shows **Unsaved · Retry**. The original stopped frames, board and audio remain available while Velin is open. Click the button to retry, or use **Recording options → Save recording as…** to choose another destination. Later drawing edits do not change the stopped lesson. Keep Velin open until saving succeeds.

If no teaching frame could be captured, the button shows **Recording failed**. Choose **Discard unsaved recording…**, confirm only when you want to remove that temporary capture, and start again after resolving the capture problem. The same confirmed discard option is available for other stopped, unsaved recordings. It leaves your notebook drawing and any previously saved replay intact.

Velin writes the editable replay before attempting optional MP4 export. If the video encoder fails or times out, the saved `.velinreplay` still contains the lesson frames, optional microphone audio and final editable board. This protects a stopped lesson during encoding; it does not recover an interrupted recording after an app or computer crash before the first successful save. Recordings continue to exclude the notebook library and private board notes/links.

Replay files with duplicate, unexpected, missing or oversized items are rejected. Save-time bounds also prevent replacing a valid recording with an unsupported capture.


## Files and updates

Drawings and imported PDF originals live under **%LOCALAPPDATA%\Karim Eldamaty\Boards**. Preferences and protected credentials live under **%LOCALAPPDATA%\KarimEldamaty**. These folders are shared with the earlier Windows project to preserve drawings and settings. Keep both the drawing files and their **PDF Originals** subfolder when moving annotated PDFs to another PC.

On the Library screen, select **Check for updates…**. The editor has the same link under **More**. Velin checks GitHub for a newer Windows x64 release and opens its download page. Extract each new version into its own folder. The new executable opens the same drawing library.

[GitHub releases](https://github.com/12kareem2323-png/karim-ink/releases) · [Editable Windows source](https://github.com/12kareem2323-png/karim-ink/tree/velin/windows-x64) · [Feedback](https://github.com/12kareem2323-png/karim-ink/issues/new/choose)

## Build from source

Use the .NET 10 SDK and Python 3.11 or later. Publishing downloads and verifies the pinned offline assets on the first run. Set `VELIN_AI_ASSETS` to reuse a cache containing the exact source files. To build the Windows x64 app, run these commands from the repository root.

```powershell
dotnet restore windows/KarimEldamatyWindows.csproj --runtime win-x64 --locked-mode
dotnet publish windows/KarimEldamatyWindows.csproj -c Release -r win-x64 --no-restore --self-contained true -o out/velin-windows
python windows/BuildSupport/package_windows.py out/velin-windows out/velin-release
```

The original code is MIT-licensed. See [dependency notices](THIRD-PARTY-NOTICES.md). Maintainer release steps are in [Releasing Velin](RELEASING.md) in the source branch.
