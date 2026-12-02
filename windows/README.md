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
- Browse maths and engineering symbols, open the formula and 3D sketch workbenches, and use the local handwriting and single-symbol recognition tools. The optional local assistant uses Ollama. The optional cloud assistant uses your OpenAI API key.
- **PDF → Place PDF pages on a whiteboard** stacks selected pages with room to write around them. On a notebook, use **Paper** to extend the page down or right.
- **Ink assist → Line angle increments** sets 15°, 30°, 45° or 90° snapping. The bundled ink, text and single-symbol tools work offline on the CPU.
- The pointer hides during a drawing stroke and returns on release. **Drawing inspector → Test your tablet…** offers a temporary pressure test and a driver report.
- Windows Ink uses the pressure, tilt and buttons exposed by tablet drivers. XP-Pen, Huion, Wacom, Xencelabs and other brands use that same input route. Pen-specific behaviour depends on the installed driver.

For a black canvas or graphics-driver launch issue, close Velin and start the extracted app with `Velin.exe --safe-graphics`.

## Record a lesson

- Choose **Record lesson** in the top bar or press **Ctrl+Shift+R**. Start from a Library folder or the editor and choose whether to use the microphone. The red timer stays visible while you switch tabs, browse folders, or turn PDF pages.
- Use **+** to open a file in a tab. A PowerPoint `.pptx` opens as static, annotatable slides when Microsoft PowerPoint desktop is installed. You can also [export slides as PDF](https://support.microsoft.com/en-us/powerpoint/training/save-powerpoint-presentations-as-pdf-files) and open the PDF in Velin. PDFs opened from a lesson folder use that folder for their new pages.
- Built-in recording captures the visible board or slide. While in the Library, it holds the last teaching frame and keeps the clock and microphone going. Select **Stop & save** for the lesson replay and a 720p MP4 where Windows encoding is available. Velin saves a WAV when it captured microphone audio. The replay includes a copy of the final editable board. Find saved sessions in **Lesson recordings** in the Library or the folder where you started.
- For OBS, enable **Tools → WebSocket Server Settings** in OBS Studio. In your OBS scene, add [Window Capture](https://obsproject.com/kb/window-capture-sources) for Velin and your microphone source. Choose **Record lesson → Control OBS Studio** in Velin, enter the local OBS server details, and start or stop OBS recording. OBS uses its current scene, so you can use an OBS scene for a live PowerPoint slide show. Velin keeps the OBS password in memory only.

## Files and updates

Drawings and imported PDF originals live under **%LOCALAPPDATA%\Karim Eldamaty\Boards**. Preferences and protected credentials live under **%LOCALAPPDATA%\KarimEldamaty**. These folders are shared with the earlier Windows project to preserve drawings and settings. Keep both the drawing files and their **PDF Originals** subfolder when moving annotated PDFs to another PC.

On the Library screen, select **Check for updates…**. The editor has the same link under **More**. Velin checks GitHub for a newer Windows x64 release and opens its download page. Extract each new version into its own folder. The new executable opens the same drawing library.

[GitHub releases](https://github.com/12kareem2323-png/karim-ink/releases) · [Editable Windows source](https://github.com/12kareem2323-png/karim-ink/tree/velin/windows-x64) · [Feedback](https://github.com/12kareem2323-png/karim-ink/issues/new/choose)

## Build from source

Use the .NET 10 SDK and Python 3.11 or later. To build the Windows x64 app, run these commands from the repository root.

```powershell
dotnet restore windows/KarimEldamatyWindows.csproj --runtime win-x64 --locked-mode
dotnet publish windows/KarimEldamatyWindows.csproj -c Release -r win-x64 --no-restore --self-contained true -o out/velin-windows
python windows/BuildSupport/package_windows.py out/velin-windows out/velin-release
```

The original code is MIT-licensed. See [dependency notices](THIRD-PARTY-NOTICES.md). Maintainer release steps are in [Releasing Velin](RELEASING.md) in the source branch.
