#!/bin/bash
# Build a local preview app. This is not distribution signing or notarization.
set -euo pipefail
karim_source="$(cd "$(dirname "$0")" && pwd)"
# A compatible installed 26.5 SDK is used when the default SDK and Swift compiler are out of step.
karim_sdk="${KARIM_SDK:-$(xcrun --show-sdk-path)}"
if [ -z "${KARIM_SDK:-}" ] && [ -d /Library/Developer/CommandLineTools/SDKs/MacOSX26.5.sdk ]; then
  karim_sdk=/Library/Developer/CommandLineTools/SDKs/MacOSX26.5.sdk
fi
karim_build="${KARIM_BUILD_DIR:-$karim_source/.build}"
karim_app="${KARIM_APP_PATH:-$karim_source/dist/Velin Offline Preview.app}"
karim_arch="${KARIM_ARCH:-arm64}"
karim_model_assets="${KARIM_LOCAL_ASSISTANT_ASSETS:-}"
case "$karim_arch" in arm64|x86_64) ;; *) printf 'Unsupported architecture.\n' >&2; exit 1 ;; esac
if [ -n "$karim_model_assets" ] && [ "$karim_arch" != arm64 ]; then
  printf 'The optional bundled inference runtime is for Apple silicon.\n' >&2; exit 1
fi
if [ "${KARIM_REQUIRE_LOCAL_ASSISTANT:-0}" = 1 ] && [ -z "$karim_model_assets" ]; then
  printf 'Set KARIM_LOCAL_ASSISTANT_ASSETS to the pinned model and runtime directory.\n' >&2; exit 1
fi
karim_app="$(python3 - "$karim_app" "$karim_source/Info.plist" <<'PYGUARD'
import plistlib, sys
from pathlib import Path

app = Path(sys.argv[1]).resolve()
preview = plistlib.loads(Path(sys.argv[2]).read_bytes())["CFBundleIdentifier"]
if app.suffix != ".app":
    raise SystemExit("Choose an output ending in .app.")
if app.exists():
    try:
        installed = plistlib.loads((app / "Contents/Info.plist").read_bytes())["CFBundleIdentifier"]
    except (OSError, plistlib.InvalidFileException, KeyError):
        raise SystemExit("The output exists and is not a recognised preview app. Choose a new path.")
    if installed != preview:
        raise SystemExit("The output belongs to another app. Choose a new path for the preview.")
print(app)
PYGUARD
)"
cd "$karim_source"
karim_overlay="$(python3 "$karim_source/BuildSupport/prepare_sdk.py" "$karim_sdk" "$karim_build/sdk-overlay")"
swift build --jobs 2 --configuration release --build-system native --arch "$karim_arch" --sdk "$karim_sdk" --scratch-path "$karim_build" -Xswiftc -vfsoverlay -Xswiftc "$karim_overlay" -Xcc -ivfsoverlay -Xcc "$karim_overlay"
karim_binary="$(swift build --jobs 2 --configuration release --build-system native --arch "$karim_arch" --sdk "$karim_sdk" --scratch-path "$karim_build" --show-bin-path)/EngineeringBoard"

mkdir -p "$(dirname "$karim_app")"
karim_stage="$(mktemp -d "$(dirname "$karim_app")/.velin-preview.XXXXXXXX")"
trap 'rm -rf "$karim_stage"' EXIT
karim_preview="$karim_stage/Velin Offline Preview.app"
karim_resources="$karim_preview/Contents/Resources"
mkdir -p "$karim_preview/Contents/MacOS" "$karim_resources"
cp "$karim_binary" "$karim_preview/Contents/MacOS/EngineeringBoard"
cp "$karim_source/LICENSE" "$karim_resources/LICENSE.txt"
cp "$karim_source/Info.plist" "$karim_preview/Contents/Info.plist"
cp "$karim_source/AppIcon.icns" "$karim_resources/AppIcon.icns"
for karim_resource in MathSymbols QuickKeys; do
  cp -R "$karim_source/Resources/$karim_resource" "$karim_resources/"
done
if [ -d "$karim_source/third-party-licenses" ]; then cp -R "$karim_source/third-party-licenses" "$karim_resources/"; fi
if [ -f "$karim_source/THIRD_PARTY_NOTICES.md" ]; then cp "$karim_source/THIRD_PARTY_NOTICES.md" "$karim_resources/"; fi
if [ -n "$karim_model_assets" ]; then
  python3 "$karim_source/BuildSupport/bundle_local_assistant.py" "$karim_model_assets" "$karim_resources"
fi
codesign --force --sign - "$karim_preview"
codesign --verify --strict "$karim_preview"

python3 - "$karim_app" "$karim_preview" <<'PYINSTALL'
import plistlib, subprocess, sys
from pathlib import Path

app = Path(sys.argv[1])
preview = Path(sys.argv[2])
exe = str(app / 'Contents/MacOS/EngineeringBoard')
commands = subprocess.run(['/bin/ps', '-axo', 'command'], capture_output=True, text=True, check=True).stdout.splitlines()
if any(command == exe or command.startswith(exe + ' ') for command in commands):
    raise SystemExit('The destination preview is running. Choose a new KARIM_APP_PATH.')
backup = preview.parent / 'PreviousPreview.app'
if app.exists():
    def bundle_id(path):
        return plistlib.loads((path / "Contents/Info.plist").read_bytes())["CFBundleIdentifier"]

    if bundle_id(app) != bundle_id(preview):
        raise SystemExit("The output belongs to another app. Choose a new path for the preview.")
    app.rename(backup)
try:
    preview.rename(app)
except OSError:
    if backup.exists():
        backup.rename(app)
    raise
PYINSTALL
printf 'Local preview ready: %s\nAd hoc signed. Not notarized.\n' "$karim_app"
