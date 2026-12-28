"""Build explicit non-root Unix installer archives from verified release ZIPs.
No machine changes beyond a new output directory; no downloads.
"""
import argparse, gzip, hashlib, io, pathlib, re, tarfile, zipfile

VERSION = "0.1"
RIDS = ("linux-x64", "linux-arm64", "osx-x64", "osx-arm64")
APP_FILES = (
    "CoopHarbor.CrossPlatform.dll",
    "CoopHarbor.CrossPlatform.deps.json",
    "CoopHarbor.CrossPlatform.runtimeconfig.json",
    "CoopHarbor.CrossPlatform.staticwebassets.endpoints.json",
    "README.md", "LICENSE",
)
SCRIPT_FILES = ("install.sh", "uninstall.sh", "coopharbor-preview", "common.sh")
EXEC_FILES = frozenset(SCRIPT_FILES[:3])
MAX_TOTAL = 5 * 1024 * 1024

def sha(data):
    return hashlib.sha256(data).hexdigest()

def verified_zip(zip_path, expected):
    if zip_path.is_symlink() or not zip_path.is_file():
        raise ValueError(f"Not an ordinary package: {zip_path}")
    raw = zip_path.read_bytes()
    if sha(raw) != expected.lower():
        raise ValueError(f"Upstream package SHA mismatch: {zip_path}")
    if len(raw) > MAX_TOTAL:
        raise ValueError("Unexpected upstream archive size")
    with zipfile.ZipFile(io.BytesIO(raw)) as archive:
        members = archive.infolist()
        names = [m.filename for m in members]
        if len(set(names)) != len(names):
            raise ValueError("Duplicate upstream ZIP path")
        if not set(APP_FILES).issubset(names):
            raise ValueError("Incomplete upstream package")
        result = {}
        for name in APP_FILES:
            entry = archive.getinfo(name)
            if entry.is_dir() or entry.file_size > MAX_TOTAL or (entry.external_attr >> 16) & 0xF000 == 0xA000:
                raise ValueError(f"Unsafe upstream file: {name}")
            result[name] = archive.read(entry)
        if sum(map(len, result.values())) > MAX_TOTAL:
            raise ValueError("Unexpected upstream payload size")
        return result

def archive_bytes(payload, root):
    compressed = io.BytesIO()
    with gzip.GzipFile(filename="", mode="wb", fileobj=compressed, mtime=0) as zipped:
        with tarfile.open(fileobj=zipped, mode="w", format=tarfile.PAX_FORMAT) as tar:
            directory = tarfile.TarInfo(root)
            directory.type = tarfile.DIRTYPE
            directory.mode = 0o755
            tar.addfile(directory)
            for name in sorted(payload):
                data = payload[name]
                info = tarfile.TarInfo(f"{root}/{name}")
                info.size = len(data)
                info.mode = 0o755 if name in EXEC_FILES else 0o644
                info.mtime = 0
                tar.addfile(info, io.BytesIO(data))
    return compressed.getvalue()

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--packages", required=True, type=pathlib.Path)
    parser.add_argument("--out", required=True, type=pathlib.Path)
    args = parser.parse_args()
    scripts = pathlib.Path(__file__).resolve().parent
    sums = {}
    manifest = args.packages / "SHA256SUMS.txt"
    if manifest.is_symlink() or not manifest.is_file():
        raise ValueError("Upstream SHA256SUMS.txt missing")
    for line in manifest.read_text(encoding="utf-8-sig").splitlines():
        match = re.fullmatch(r"([0-9A-Fa-f]{64})\s+([A-Za-z0-9_.-]+)", line.strip())
        if not match or match[2] in sums:
            raise ValueError("Bad upstream SHA manifest")
        sums[match[2]] = match[1]
    result = {}
    for rid in RIDS:
        zip_name = f"CoopHarbor-CrossPlatform-{VERSION}-{rid}.zip"
        payload = verified_zip(args.packages / zip_name, sums[zip_name])
        for name in SCRIPT_FILES:
            script = scripts / name
            if script.is_symlink() or not script.is_file():
                raise ValueError("Missing or unsafe installer source")
            payload[name] = script.read_bytes()
            if b"\r" in payload[name]:
                raise ValueError("Shell scripts require LF line endings")
        payload["platform.txt"] = (rid + "\n").encode()
        payload["SHA256SUMS"] = "".join(f"{sha(data)}  {name}\n" for name, data in sorted(payload.items())).encode()
        release_root = f"CoopHarbor-{VERSION}-{rid.replace('osx-', 'macos-')}"
        result[release_root + ".tar.gz"] = archive_bytes(payload, release_root)
    args.out.mkdir(parents=False, exist_ok=False)
    for name, data in result.items():
        (args.out / name).write_bytes(data)
        print(f"{sha(data).upper()}  {name}")
    (args.out / "SHA256SUMS-Unix.txt").write_text("".join(f"{sha(data).upper()}  {name}\n" for name, data in sorted(result.items())), encoding="utf-8")
    print("PASS: verified upstream ZIPs, allowlisted managed payload, deterministic executable tar archives.")

if __name__ == "__main__":
    main()
