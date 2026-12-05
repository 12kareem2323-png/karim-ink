#!/usr/bin/env python3
"""Verify and stage the released Apple silicon runtime and model without network access."""

import argparse
import hashlib
import shutil
import subprocess
import tarfile
import tempfile
from pathlib import Path, PurePosixPath

MODEL = "qwen2.5-0.5b-instruct-q4_0.gguf"
MODEL_SHA256 = "7671c0c304e6ce5a7fc577bcb12aba01e2c155cc2efd29b2213c95b18edaf6ed"
RUNTIME_ARCHIVE = "llama-b11669-bin-macos-arm64.tar.gz"
RUNTIME_SHA256 = "dbed55493d72bc1ba2babc8770d669c2289b5bc4ee9fb2a4dfc158d45b7d13fd"
LICENCES = {
    "Qwen-LICENSE.txt": "832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e",
    "llama.cpp-LICENSE.txt": "94f29bbed6a22c35b992c5c6ebf0e7c92f13b836b90f36f461c9cf2f0f1d010d",
}
NOTICES = """Velin Offline Preview bundles the following unchanged model weights and third-party runtime.

Qwen2.5-0.5B-Instruct GGUF, Q4_0, by the Qwen team (Apache License 2.0).
Weights: https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/tree/9217f5db79a29953eb74d5343926648285ec7e67
Licence: Qwen-LICENSE.txt

llama.cpp b11669 by the llama.cpp contributors (MIT License).
Runtime: https://github.com/ggml-org/llama.cpp/releases/tag/b11669
Licence: llama.cpp-LICENSE.txt
The runtime is signed locally inside this preview package.
"""


def verify_hash(path: Path, expected: str) -> None:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    if digest.hexdigest() != expected:
        raise ValueError(f"Checksum mismatch: {path.name}")


def runtime_file(name: str) -> bool:
    if name in {"llama-completion", "libllama-completion-impl.dylib"}:
        return True
    return (
        name.endswith(".dylib")
        and name.startswith(("libggml", "libllama.", "libllama-common.", "libmtmd."))
    )


def install_runtime(archive_path: Path, directory: Path) -> None:
    directory.mkdir()
    with tarfile.open(archive_path, "r:gz") as archive:
        members = {}
        for member in archive:
            path = PurePosixPath(member.name)
            if len(path.parts) == 2 and path.parts[0] == "llama-b11669" and runtime_file(path.name):
                if path.name in members:
                    raise ValueError(f"Duplicate runtime entry: {path.name}")
                members[path.name] = member

        if not {"llama-completion", "libllama-completion-impl.dylib"} <= members.keys():
            raise ValueError("Missing llama-completion runtime files")

        for name, member in members.items():
            if member.isreg():
                with archive.extractfile(member) as source, (directory / name).open("xb") as destination:
                    shutil.copyfileobj(source, destination)
                (directory / name).chmod(0o755)
                continue
            target = member.linkname
            if not member.issym() or PurePosixPath(target).name != target or target not in members:
                raise ValueError(f"Unexpected runtime entry: {name}")
            (directory / name).symlink_to(target)

    for file in directory.iterdir():
        if not file.resolve(strict=True).is_file():
            raise ValueError(f"Invalid runtime file: {file.name}")
        if not file.is_symlink():
            architecture = subprocess.check_output(["/usr/bin/lipo", "-archs", str(file)], text=True).strip()
            if architecture != "arm64":
                raise ValueError(f"Unexpected runtime architecture: {file.name} ({architecture})")
            subprocess.run(["/usr/bin/codesign", "--force", "--sign", "-", file], check=True)

    result = subprocess.run([directory / "llama-completion", "--version"], capture_output=True, check=True, text=True)
    if "11669" not in result.stdout + result.stderr:
        raise ValueError("The bundled inference runtime did not report build b11669")


def install(assets: Path, resources: Path) -> None:
    source_hashes = {MODEL: MODEL_SHA256, RUNTIME_ARCHIVE: RUNTIME_SHA256, **LICENCES}
    for name, digest in source_hashes.items():
        verify_hash(assets / name, digest)

    model = assets / MODEL
    with model.open("rb") as stream:
        if stream.read(4) != b"GGUF":
            raise ValueError("Expected GGUF weights")
    if model.stat().st_size != 428730208:
        raise ValueError("Unexpected model size")

    output = resources / "LocalAssistant"
    if output.is_symlink() or (output.exists() and not output.is_dir()):
        raise ValueError(f"Unexpected bundle resource: {output}")
    with tempfile.TemporaryDirectory(prefix=".velin-offline-", dir=resources) as staging:
        parent = Path(staging)
        staged = parent / "LocalAssistant"
        staged.mkdir()
        shutil.copyfile(model, staged / MODEL)
        verify_hash(staged / MODEL, MODEL_SHA256)
        install_runtime(assets / RUNTIME_ARCHIVE, staged / "runtime")
        for name in LICENCES:
            shutil.copyfile(assets / name, staged / name)
        (staged / "NOTICES.txt").write_text(NOTICES, encoding="utf-8")

        backup = parent / "previous"
        if output.exists():
            output.rename(backup)
        try:
            staged.rename(output)
        except OSError:
            if backup.exists():
                backup.rename(output)
            raise


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path, help="directory of pinned release files")
    parser.add_argument("resources", type=Path, help="preview app Contents/Resources directory")
    args = parser.parse_args()
    try:
        install(args.assets.resolve(), args.resources.resolve())
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        parser.exit(1, f"Local assistant packaging failed: {error}\n")


if __name__ == "__main__":
    main()
