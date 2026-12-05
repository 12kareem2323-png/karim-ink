"""Stage the pinned offline model and CPU runtime during Windows packaging."""

import argparse
import hashlib
import os
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
from urllib.request import urlopen
from zipfile import ZipFile

MODEL_REVISION = "9217f5db79a29953eb74d5343926648285ec7e67"
MODEL_NAME = "qwen2.5-0.5b-instruct-q4_0.gguf"
MODEL_SHA256 = "7671c0c304e6ce5a7fc577bcb12aba01e2c155cc2efd29b2213c95b18edaf6ed"
MODEL_BYTES = 428_730_208
MODEL_SOURCE = f"https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/{MODEL_REVISION}/"
RUNTIME_TAG = "b11669"
RUNTIME_NAME = f"llama-{RUNTIME_TAG}-bin-win-cpu-x64.zip"
RUNTIME_SHA256 = "37b3efcf962847ca869745fd4ccf7f5e7e8dacfeff9fa3523b4ca8cdc66d632b"
RUNTIME_SOURCE = f"https://github.com/ggml-org/llama.cpp/releases/download/{RUNTIME_TAG}/{RUNTIME_NAME}"
RUNTIME_CORE = {
    "llama-completion.exe", "llama-completion-impl.dll", "llama-common.dll",
    "llama.dll", "ggml.dll", "ggml-base.dll", "ggml-cpu-x64.dll", "libomp.dll",
}
LICENSES = ("llama.cpp-LICENSE.txt", "Qwen-LICENSE.txt", "LICENSE-LLVM-OpenMP")


def digest(path):
    with path.open("rb") as content:
        return hashlib.file_digest(content, "sha256").hexdigest()


def fetch(cache, name, url, checksum, maximum_size):
    path = cache / name
    if path.exists():
        if not path.is_file() or path.stat().st_size > maximum_size or digest(path) != checksum:
            raise ValueError(f"Cached {name} does not match its pinned SHA-256.")
        return path

    with TemporaryDirectory(prefix=".download-", dir=cache) as scratch:
        temporary = Path(scratch) / name
        size = 0
        checksum_so_far = hashlib.sha256()
        with urlopen(url, timeout=90) as source, temporary.open("wb") as target:
            if not source.geturl().startswith("https://"):
                raise ValueError("Bundled model download must use HTTPS.")
            while chunk := source.read(1024 * 1024):
                size += len(chunk)
                if size > maximum_size:
                    raise ValueError(f"Download for {name} exceeded its expected size.")
                target.write(chunk)
                checksum_so_far.update(chunk)
        if checksum_so_far.hexdigest() != checksum:
            raise ValueError(f"Download for {name} does not match its pinned SHA-256.")
        temporary.replace(path)
    return path


def verify_bundle(payload):
    folder = payload / "Resources" / "BundledAI"
    weights = folder / MODEL_NAME
    if not weights.is_file() or weights.stat().st_size != MODEL_BYTES or digest(weights) != MODEL_SHA256:
        raise ValueError("The portable Windows build is missing the bundled model or its weights failed verification.")
    for name in RUNTIME_CORE:
        path = folder / "runtime" / name
        if not path.is_file() or path.stat().st_size == 0:
            raise ValueError(f"The bundled assistant is missing {name}.")
    for name in LICENSES:
        path = folder / "licenses" / name
        if not path.is_file() or path.stat().st_size == 0:
            raise ValueError(f"The bundled assistant is missing {name}.")


def stage(payload, cache):
    destination = payload / "Resources" / "BundledAI"
    if destination.exists():
        verify_bundle(payload)
        return

    cache.mkdir(parents=True, exist_ok=True)
    model = fetch(cache, MODEL_NAME, MODEL_SOURCE + MODEL_NAME, MODEL_SHA256, MODEL_BYTES)
    runtime = fetch(cache, RUNTIME_NAME, RUNTIME_SOURCE, RUNTIME_SHA256, 24 * 1024 * 1024)
    model_license = fetch(
        cache, "Qwen-LICENSE.txt", MODEL_SOURCE + "LICENSE",
        "832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e", 20_000,
    )
    runtime_license = fetch(
        cache, "llama.cpp-LICENSE.txt",
        f"https://raw.githubusercontent.com/ggml-org/llama.cpp/{RUNTIME_TAG}/LICENSE",
        "94f29bbed6a22c35b992c5c6ebf0e7c92f13b836b90f36f461c9cf2f0f1d010d", 5_000,
    )

    destination.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix=".assistant-", dir=destination.parent) as scratch:
        incoming = Path(scratch) / "BundledAI"
        bin_dir = incoming / "runtime"
        licenses = incoming / "licenses"
        bin_dir.mkdir(parents=True)
        licenses.mkdir()
        shutil.copyfile(model, incoming / MODEL_NAME)
        shutil.copyfile(model_license, licenses / model_license.name)
        shutil.copyfile(runtime_license, licenses / runtime_license.name)

        with ZipFile(runtime) as archive:
            names = set(archive.namelist())
            if not RUNTIME_CORE <= names or "LICENSE-LLVM-OpenMP" not in names:
                raise ValueError("The pinned CPU archive does not contain the expected components.")
            components = RUNTIME_CORE | {
                name for name in names if name.startswith("ggml-cpu-") and name.endswith(".dll")
                and name == Path(name).name and "\\" not in name
            }
            for name in sorted(components):
                with archive.open(name) as source, (bin_dir / name).open("wb") as output:
                    shutil.copyfileobj(source, output)
            with archive.open("LICENSE-LLVM-OpenMP") as source, (licenses / "LICENSE-LLVM-OpenMP").open("wb") as output:
                shutil.copyfileobj(source, output)
        incoming.rename(destination)

    verify_bundle(payload)
    print(f"Included {MODEL_NAME} and llama.cpp {RUNTIME_TAG} CPU runtime.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("payload", type=Path)
    args = parser.parse_args()
    configured = os.environ.get("VELIN_AI_ASSETS")
    cache = Path(configured) if configured else Path.home() / ".cache" / "velin-ai"
    stage(args.payload.resolve(), cache)


if __name__ == "__main__":
    main()
