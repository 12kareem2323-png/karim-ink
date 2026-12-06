#!/usr/bin/env python3
"""Render the public static pages from the verified docs/release.json record.

Run from any directory. This does not build or publish native releases.
"""
import json
from html import escape
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "docs"
RELEASE = json.loads((DOCS / "release.json").read_text())
SITE = RELEASE["websiteUrl"]
REPO = RELEASE["repositoryUrl"]


def release_url(platform, asset=None):
    release = RELEASE[platform]
    if asset:
        return f'{REPO}/releases/download/{release["tag"]}/{asset}'
    return f'{REPO}/releases/tag/{release["tag"]}'


def page(title, description, body, path="", base=""):
    return f'''<!doctype html>
<html lang="en"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>{escape(title)}</title><meta name="description" content="{escape(description, quote=True)}">
<meta name="color-scheme" content="light dark">
<meta http-equiv="Content-Security-Policy" content="default-src 'self'; img-src 'self'; style-src 'self'; script-src 'self'; base-uri 'self'; form-action 'none'">
<link rel="canonical" href="{SITE}{path}"><meta property="og:title" content="{escape(title, quote=True)}">
<meta property="og:description" content="{escape(description, quote=True)}"><meta property="og:type" content="website">
<meta property="og:url" content="{SITE}{path}"><meta property="og:image" content="{SITE}assets/velin-windows-test6.png">
<link rel="icon" type="image/png" href="{base}assets/velin-icon.png">
<link rel="stylesheet" href="{base}styles.css?v=20261206"><script src="{base}app.js?v=20261206" defer></script>
</head><body><a class="skip" href="#main">Skip to content</a>
<header class="wrap header"><a class="brand" href="{base}index.html"><img src="{base}assets/velin-icon.png" width="48" height="48" alt=""><span>Velin<small>Made by Karim Eldamaty</small></span></a>
<nav aria-label="Main navigation"><a href="{base}index.html#downloads">Downloads</a><a href="{base}index.html#offline-ai">Offline AI</a><a href="{base}support.html">Help</a><a href="{REPO}">GitHub</a><button id="appearance" type="button" hidden>Appearance</button></nav></header>
<main id="main" class="wrap">{body}</main>
<footer class="wrap footer"><p><strong>Velin</strong> · A personal project by Karim Eldamaty.</p><nav aria-label="Footer"><a href="{base}privacy.html">Privacy</a><a href="{base}support.html">Support</a><a href="{base}publishing.html">Download channels</a><a href="{REPO}/issues/new/choose">Feedback</a><a href="https://paypal.me/KEldamaty">Optional PayPal support</a></nav><p class="fine">Windows and Mac previews have separate versions and feature sets. Original code is MIT licensed; bundled models and dependencies retain their own licences.</p></footer>
</body></html>
'''


def download_card(platform, base):
    r = RELEASE[platform]
    windows = platform == "windows"
    title = "Windows" if windows else "Mac"
    requirements = "Windows 11 · Intel or AMD x64" if windows else "macOS 14 or later · Apple Silicon"
    entry = "Velin.exe" if windows else "Velin Offline Preview.app"
    signing = "Unsigned preview" if windows else "Ad hoc signed · Unnotarized preview"
    anchor = "windows-launch" if windows else "first-launch"
    return f'''<article class="card download-card"><p class="eyebrow">{requirements}</p><h3>{title}</h3><p class="version">{r['label']}</p><p>Includes the local assistant and its model. Extract the complete ZIP, then open <strong>{entry}</strong>.</p>
<a class="button" href="{release_url(platform, r['file'])}">Download for {title}<span aria-hidden="true">↓</span></a><p class="fine">{r['bytes']/1000000:.1f} MB · {signing}</p>
<p class="link-row"><a href="{release_url(platform)}">Release notes</a><a href="{base}support.html#{anchor}">First-launch help</a><a href="{release_url(platform, 'SHA256SUMS.txt')}">Checksums</a></p>
<details><summary>Check this download’s SHA-256</summary><code class="checksum">{r['sha256']}</code><a href="{base}support.html#checksums">How to verify the ZIP</a></details></article>'''


def home(base=""):
    return f'''<section class="hero"><div><p class="eyebrow">Your ideas, in your own space</p><h1>Velin</h1><p class="hero-title">A place to think<br>with a pen.</p><p class="lead">A native whiteboard and notebook for sketches, diagrams and lessons. Draw, keep editable work locally, and ask the bundled assistant for a little help.</p><div class="actions"><a class="button" href="#downloads">Get Velin<span aria-hidden="true">↓</span></a><a class="text-link" href="#workspace">Explore the workspace →</a></div><p class="fine">Windows Test 6 · Mac Offline Preview 0.3.2</p></div>
<figure class="preview"><img src="{base}assets/velin-windows-test6.png" width="1254" height="1209" alt="Velin Windows Test 6 with drawing tools and the offline Qwen2.5 assistant panel"><figcaption>Windows Test 6 · Published build, synthetic verification drawing.</figcaption></figure></section>
<section id="downloads" class="section"><div class="section-heading"><p class="eyebrow">The current published builds</p><h2>Choose your workspace.</h2><p>Checked on 6 December 2026. Each download has its own release notes, checksums and setup instructions.</p></div><div class="download-grid">{download_card('windows',base)}{download_card('mac',base)}</div><p class="fine">These are preview releases. Keep backups of editable work. The Mac offline preview uses its own library; import a copy of an existing drawing to try it.</p></section>
<section id="workspace" class="section"><div class="section-heading"><p class="eyebrow">Room to work things out</p><h2>From a first mark to a clearer idea.</h2></div><div class="feature-grid"><article class="card"><span class="feature-number">01</span><h3>Draw naturally</h3><p>Choose pens, colours and paper. Use tablet pressure when your device and driver supply it, or work with a mouse.</p></article><article class="card"><span class="feature-number">02</span><h3>Make it understandable</h3><p>Bring together notes, shapes and diagrams. Windows includes guides, dimensions and maths and engineering symbols.</p></article><article class="card"><span class="feature-number">03</span><h3>Keep your work</h3><p>Save editable drawings locally, bring in images and export to share. Read each platform’s notes for its current tools and file support.</p></article></div></section>
<section id="offline-ai" class="section assistant"><div><p class="eyebrow">Included in both downloads</p><h2>A small assistant.<br>Right on your computer.</h2><p class="lead">Qwen2.5 0.5B Instruct is bundled with the current Windows and Mac downloads for local text assistance.</p></div><div><p>Ask for an explanation, summarise notes or check wording. The bundled route needs no account, API key, model download or internet connection after installation.</p><p>This is a small model: check its answers, calculations and units. It does not replace engineering judgement or a calculation tool.</p><p>Windows also offers optional OpenAI and Ollama connections. These have separate setup and requirements; they are not needed for the bundled assistant.</p><a class="text-link" href="{base}support.html#offline-ai">Assistant setup and troubleshooting →</a></div></section>
<section class="section"><div class="section-heading"><p class="eyebrow">Evidence, with its limits</p><h2>What has been checked.</h2></div><div class="download-grid"><article class="card"><h3>Windows Test 6</h3><p>The release reports 37 core checks, 22 service scenarios with 265 assertions, 87 workbench checks and 32 runtime checks.</p><p>Runtime checks used Windows 11 ARM64 in Parallels with x64 emulation. Physical PC, tablet, microphone and live cloud-service coverage remains limited.</p><a href="{REPO}/blob/{RELEASE['windows']['source']}/windows/Verification/TEST6.md">Read the Windows verification record →</a></article><article class="card"><h3>Mac Offline Preview 0.3.2</h3><p>The release reports a packaged launch with network access denied, offline inference, PDF and image checks, and editable-file save and reopen checks on Apple Silicon.</p><p>These checks do not certify every device or every document. The Mac preview’s interface and feature set differ from Windows.</p><a href="{release_url('mac')}">Read the Mac release record →</a></article></div></section>
<section class="section closing"><h2>Put an idea on the page.</h2><p>Start with the build for your computer. Ordinary drawing and local saving need no account.</p><a class="button" href="#downloads">Choose a download<span aria-hidden="true">↑</span></a></section>'''


def support():
    w, m = RELEASE['windows'], RELEASE['mac']
    return f'''<article class="prose"><p class="eyebrow">Help with Velin</p><h1>Get set up.</h1><p class="lead">Start with the <a href="index.html#downloads">current Windows or Mac download</a>. Keep the entire extracted app folder together.</p>
<section id="windows-launch"><h2>Windows Test 6</h2><ol><li>Download <a href="{release_url('windows',w['file'])}">{w['file']}</a> for Windows 11 Intel/AMD x64.</li><li>Extract the complete ZIP to a writable folder. Open <strong>Velin.exe</strong> from the extracted folder.</li><li>The .NET runtime and local model are included. Some native offline tools may also need Microsoft’s <a href="https://aka.ms/vs/17/release/vc_redist.x64.exe">Visual C++ x64 runtime</a>.</li></ol><p>This preview is unsigned. Check the source and checksum if Windows shows a warning; keep system protections enabled. “Check for updates” opens release information; install a new build by extracting its ZIP.</p></section>
<section id="first-launch"><h2>Mac Offline Preview 0.3.2</h2><ol><li>Download <a href="{release_url('mac',m['file'])}">{m['file']}</a> for Apple Silicon and macOS 14 or later.</li><li>Extract the ZIP and open <strong>Velin Offline Preview.app</strong>. The runtime and model are inside the app.</li><li>This preview is ad hoc signed and unnotarized. If macOS blocks it, review <a href="https://support.apple.com/en-us/102445">Apple’s guidance for safely opening apps</a> after verifying the download.</li></ol><p>The offline preview uses its own library. Import a copy of editable work and retain your original files. Do not move internal app resources out of the bundle.</p></section>
<section id="offline-ai"><h2>The bundled assistant</h2><p>Both current downloads include <strong>{RELEASE['offlineModel']}</strong>. The bundled mode runs locally without an API key or separate model download. First responses can take time on slower hardware.</p><p>If the model is missing, re-extract the complete verified ZIP and check that security software has not quarantined a resource. Include the exact version and error when reporting a problem. Do not share API keys or private documents.</p><p>Optional OpenAI in Windows requires your own key, internet access and separate API billing. Optional Ollama requires its own local service and model. Neither is required for bundled offline mode. Review generated answers, especially calculations and technical advice.</p></section>
<section id="checksums"><h2>Verify a download</h2><p>Compare the complete SHA-256 value with the platform’s release checksum file.</p><h3>Windows PowerShell</h3><pre><code>Get-FileHash .\\{w['file']} -Algorithm SHA256</code></pre><code class="checksum">{w['sha256']}</code><h3>Mac Terminal</h3><pre><code>shasum -a 256 {m['file']}</code></pre><code class="checksum">{m['sha256']}</code><p><a href="{release_url('windows','SHA256SUMS.txt')}">Windows checksums</a> · <a href="{release_url('mac','SHA256SUMS.txt')}">Mac checksums</a></p></section>
<section id="tablet"><h2>Pen tablets</h2><p>Pressure, tilt, eraser and side buttons depend on the device and driver. Report your operating system, tablet model, driver version and the exact behaviour. The published checks do not establish universal physical-tablet compatibility.</p></section>
<section id="windows-scoop"><h2>Older installation routes</h2><p>Earlier SketchGlide releases and the old Scoop route are historical. Use the direct Velin ZIP links for these current previews. Existing repository and mirror addresses retain <code>karim-ink</code> so saved links keep working.</p></section>
<section id="feedback"><h2>Report a problem</h2><p><a class="button" href="{REPO}/issues/new/choose">Open a GitHub issue</a></p><p>Include your platform, app version, steps to reproduce and expected result. Remove personal data from logs and example files. For security reports, follow the repository’s <a href="{REPO}/blob/main/SECURITY.md">security policy</a>.</p></section></article>'''


privacy = f'''<article class="prose"><p class="eyebrow">Velin privacy</p><h1>Your work, and where it goes.</h1><p class="lead">Ordinary drawing and local saving need no account. Choose deliberately when using an optional connected service.</p><h2>Local work and the bundled assistant</h2><p>Drawings and notebook work are saved locally. The bundled Qwen2.5 model runs on your computer; its local inference route does not need a cloud account. Keep backups of important editable files. The local assistant writes a temporary prompt file and attempts to remove it afterwards; a crash or cleanup failure can leave that file on disk.</p><h2>Optional connections</h2><p>If you choose an optional cloud service, content included in that request is sent to that provider under its terms. Windows OpenAI requires your own API key and separate billing. On Windows, optional Ollama connects to a separately installed local service at <code>127.0.0.1:11434</code>. Mac also offers optional Apple Intelligence and OpenAI routes; Mac Auto can select a cloud route. Review the displayed provider and content before sending.</p><p>Do not put API keys or private documents in public feedback. See the <a href="{REPO}/blob/main/PRIVACY.md">repository privacy document</a> for source-level context and feature details.</p><h2>This website</h2><p>The appearance button stores only your light or dark preference in this browser. This static site loads no third-party analytics or embedded tracking scripts. GitHub Pages and linked services may process connection information under their own policies.</p><p>Downloads open GitHub release assets. Feedback opens GitHub, and optional donations open PayPal; their privacy policies apply when you visit them.</p><h2>Questions</h2><p>Use the <a href="support.html#feedback">support route</a> for general questions and the repository’s <a href="{REPO}/blob/main/SECURITY.md">security policy</a> for sensitive reports.</p></article>'''

publishing = f'''<article class="prose"><p class="eyebrow">Find the right Velin build</p><h1>Download channels.</h1><p class="lead">The GitHub release pages identify the current published files and checksums. Windows and Mac have separate releases.</p><h2>Current official releases</h2><ul><li><a href="{release_url('windows')}">Windows Test 6 · 1.0.0-test.6</a></li><li><a href="{release_url('mac')}">Mac Offline Preview 0.3.2</a></li></ul><p>Both contain the bundled Qwen2.5 0.5B Instruct model. Use <a href="index.html#downloads">the download cards</a> for direct ZIPs and <a href="support.html#checksums">verify their checksums</a>.</p><h2>Other project pages</h2><p><a href="https://12kareem2323-png.itch.io/karim-ink">itch.io</a> and <a href="https://sourceforge.net/projects/karim-ink/">SourceForge</a> are existing project listings. A listing can lag behind GitHub; check its version and platform before downloading. The GitHub links on this site are the current reference.</p><h2>Archives and stores</h2><p>Earlier SketchGlide downloads remain in the <a href="{REPO}/releases">release archive</a>. The old Scoop manifest is an earlier distribution route, not the recommended route for these previews. Microsoft Store and Mac App Store listings have not been submitted or approved.</p><p>The app is named <strong>Velin</strong>. Existing <code>karim-ink</code> addresses remain valid for compatibility. The canonical website is <a href="{SITE}">{SITE}</a>.</p></article>'''

description = "Velin by Karim Eldamaty: a native whiteboard and notebook. Download Windows Test 6 or Mac Offline Preview 0.3.2 with a bundled local assistant."
(DOCS / "index.html").write_text(page("Velin — a place to think with a pen", description, home()))
(DOCS / "karim-eldamaty/index.html").write_text(page("Velin — a place to think with a pen", description, home("../"), base="../"))
for name, title, body in [("support", "Velin — setup and support", support()), ("privacy", "Velin — privacy", privacy), ("publishing", "Velin — download channels", publishing)]:
    (DOCS / f"{name}.html").write_text(page(title, title, body, f"{name}.html"))
(DOCS / "robots.txt").write_text(f"User-agent: *\nAllow: /\nSitemap: {SITE}sitemap.xml\n")
urls = "\n".join(f"  <url><loc>{SITE}{path}</loc><lastmod>{RELEASE['checkedOn']}</lastmod></url>" for path in ["", "support.html", "privacy.html", "publishing.html"])
(DOCS / "sitemap.xml").write_text(f'<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n{urls}\n</urlset>\n')
print("Rendered Velin home, compatible subpage, support, privacy and download channels.")
