# Velin privacy

This page covers **Windows 1.0.0-test.6** and **Mac Offline Preview 0.3.2**, the published builds checked on **6 December 2026**. They have different interfaces, libraries and optional services. [Current downloads](README.md#download-velin) · [Help](SUPPORT.md)

Velin is a local drawing app with optional online services. It contains no advertising or analytics SDK. Ordinary drawing does not automatically upload your documents. Editable files are local documents, not encrypted vaults: anyone you share them with can read their contents.

## Local work and files

Drawing, saving, ink smoothing and single-symbol recognition run locally. Mac text recognition uses Apple Vision and spelling services. Windows uses local Tesseract English OCR and Windows spelling suggestions. Review suggestions before inserting or replacing text; changes can be undone. The Windows 3D sketchbook stores editable `.karim3d` scene files.

Windows retains historic storage identifiers for compatibility. Mac Offline Preview uses its own library at `~/Library/Application Support/Velin Offline Preview/Boards`; it does not replace an earlier app's library. Recovery, archive and export copies may remain after deleting a library item. Remove unwanted copies separately, including any copies you shared or backed up.

## Bundled offline assistant

Both downloads include **Qwen2.5 0.5B** and a local inference runner. Choosing the included offline model processes your text on your computer without an API key or a cloud request. This mode accepts text, not attached board images. The Mac assistant includes a short excerpt of recent conversation from the same route in its local prompt.

The local runner uses a temporary prompt file while answering. Both apps attempt to remove that temporary directory after the request ends; a crash, forced shutdown or cleanup failure can leave a local temporary file behind. Local processing does not mean that text never touches disk.

Assistant chat is not automatically saved into drawing files. Mac conversation history stays in memory for the current drawing; Windows panel prompt and answer text is not automatically persisted as a chat archive. Copying or inserting an answer into a drawing, note or export stores it as ordinary content. Review model output, especially numbers, units and sources.

## Optional AI services

On Windows, **Ollama** connects to a separately installed local model at `127.0.0.1:11434` for text-only requests. On Mac, **Apple Intelligence** can answer locally when Apple's model is available on compatible hardware with macOS 26 or later. These options are separate from the included Qwen model. Failure of a selected local model does not silently retry the request through a paid cloud service.

The **OpenAI** option sends your prompt when you click Send. Mac also includes recent in-memory conversation from the same route. A board image is sent only when you choose to attach it. Explicit cloud wording correction sends the text you choose for that action. Mac's **Auto** mode can select OpenAI for complex questions or image attachments; check the displayed route before sending. Choosing the included offline model keeps its request local.

OpenAI requires your own API key and separate API billing. A ChatGPT subscription does not provide API access. Requests use `store: false`; that setting does not guarantee zero provider retention. OpenAI's own terms and controls apply.

Mac API keys and Craft credentials use macOS Keychain; the offline preview's OpenAI key has its own service identifier. Windows credentials are encrypted for the current Windows user with DPAPI under `%LOCALAPPDATA%\KarimEldamaty\Credentials`. Credentials are separate from drawing files and exports.

## Other services and shared files

Craft exchange is optional. It sends supported objects to a configured connection after your action, or while Mac Live updates are explicitly enabled. It is not multiplayer or two-way native editing. Notion HTML and Excalidraw, image and PDF exports create copies you can share. The HTML companion uses a rendered board background and separate new browser ink; it does not automatically embed or synchronise the native app.

Mac's optional embedded service panels use persistent WebKit website storage. Signed-in cookies and cache can remain across launches and after a board is deleted. Use the service's sign-out controls or your external browser. Each service has its own privacy terms. These Mac panels are not a promise of matching Windows integrations.

Help, feedback and donation links open external services after your action. A visit shares normal browser request information with that service. PayPal handles payments; Velin does not collect card details. Public GitHub reports must not include keys, tokens or private drawings.

Ordinary drawing needs no Full Disk Access, microphone or camera permission. File import/export uses a file chooser. Tablet drivers can require their own permissions. Mac's optional direct Quick Keys bridge can require Input Monitoring and is disconnected by default.

## Website and hosting

The [Velin website](https://12kareem2323-png.github.io/karim-ink/) is hosted on GitHub Pages and remains available when Karim's Mac is off. GitHub, itch.io, SourceForge and any services you choose have their own policies. The website adds no donation tracking or advertising SDK. Historical hosted pages may remain online; use the canonical website and the current release links for up-to-date information.

[Project feedback](https://github.com/12kareem2323-png/karim-ink/issues) · [Security reporting](SECURITY.md)
