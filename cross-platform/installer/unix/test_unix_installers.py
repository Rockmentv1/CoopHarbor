"""Windows Git-for-Windows POSIX-shell fixture, NOT native Linux/macOS test."""
import argparse, hashlib, os, pathlib, subprocess, tarfile
VERSION = "0.1"
RIDS = {"linux-x64":("Linux","x86_64","x64"), "linux-arm64":("Linux","aarch64","arm64"),
        "osx-x64":("Darwin","x86_64","x64"), "osx-arm64":("Darwin","arm64","arm64")}
SH = pathlib.Path(r"C:\Program Files\Git\bin\sh.exe")

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--archives", required=True, type=pathlib.Path)
    parser.add_argument("--fixture", required=True, type=pathlib.Path)
    args = parser.parse_args()
    args.fixture.mkdir()
    mock = args.fixture / "mock-bin"
    mock.mkdir()
    def write(path, text):
        path.write_text(text, encoding="utf-8", newline="\n")
    write(mock / "id", '#!/bin/sh\nprintf "%s\\n" "$QA_UID"\n')
    write(mock / "uname", '#!/bin/sh\ncase "$1" in -s) echo "$QA_OS";; -m) echo "$QA_CPU";; *) exit 2;; esac\n')
    write(mock / "dotnet", '''#!/bin/sh
case "$1" in
 --info) printf "Host:\\n  Architecture: %s\\n" "$QA_ARCH";;
 --list-runtimes)
  printf "%s\\n" "Microsoft.NETCore.App 10.0.2 [fixture]"
  if [ "$QA_ASP" = yes ]; then printf "%s\\n" "Microsoft.AspNetCore.App 10.0.2 [fixture]"; fi;;
 *) printf "MOCK_DOTNET %s\\n" "$@";;
esac
''')
    env = dict(os.environ, PATH=str(mock)+os.pathsep+str(SH.parent)+os.pathsep+str(SH.parent.parent/"usr"/"bin")+os.pathsep+os.environ.get("PATH",""))
    env.update(QA_UID="1000",QA_ASP="yes",QA_MOCK_BIN="/"+mock.drive[0].lower()+mock.as_posix()[2:])
    def run(script,*params, expected=0, contains=None, extra=None):
        p = subprocess.run([str(SH),"-c",'PATH="$QA_MOCK_BIN:$PATH"; export PATH; exec /usr/bin/sh "$@"',"fixture",str(script).replace("\\","/"),*map(str,params)], env=dict(env,**(extra or {})),
                           capture_output=True,text=True,timeout=20)
        combined=p.stdout+p.stderr
        if p.returncode!=expected or (contains and contains not in combined):
            raise AssertionError(f"{script.name}/{params} expected {expected}/{contains}, got {p.returncode}\n{combined}")
        return combined
    count=0
    for rid,(os_name,cpu,arch) in RIDS.items():
        name=f"CoopHarbor-{VERSION}-{rid.replace('osx-', 'macos-')}"
        folder=args.fixture/rid
        folder.mkdir()
        with tarfile.open(args.archives/(name+".tar.gz")) as archive:
            members=archive.getmembers()
            assert len(members)==13 and all(m.isfile() or m.isdir() for m in members)
            assert all(pathlib.PurePosixPath(m.name).parts[0]==name and ".." not in pathlib.PurePosixPath(m.name).parts for m in members)
            for m in members:
                if pathlib.PurePosixPath(m.name).name in ("install.sh","uninstall.sh","coopharbor-preview"):
                    assert m.mode & 0o111
            archive.extractall(folder, filter="data")
        package=folder/name
        parent=folder/"install folder"
        parent.mkdir()
        default_home=folder/"home"
        default_home.mkdir()
        env.update(QA_OS=os_name,QA_CPU=cpu,QA_ARCH=arch,HOME=str(default_home).replace("\\","/"))
        install=package/"install.sh"
        for n in ("install.sh","uninstall.sh","coopharbor-preview","common.sh"):
            p=subprocess.run([str(SH),"-n",str(package/n).replace("\\","/")],env=env,capture_output=True,timeout=20)
            assert p.returncode==0
        count+=4
        run(install,"--check",contains="PASS: files")
        count+=1
        run(install,"--check",expected=1,contains="Wrong package",extra={"QA_OS":"Other"})
        run(install,"--check",expected=1,contains="matching",extra={"QA_ARCH":"wrong"})
        run(install,"--check",expected=1,contains="Microsoft.AspNetCore.App",extra={"QA_ASP":"no"})
        run(install,"--check",expected=1,contains="without sudo/root",extra={"QA_UID":"0"})
        count+=4
        assert list(parent.iterdir())==[] and list(default_home.iterdir())==[]
        run(install,"--parent",str(parent).replace("\\","/"),contains="Installed read-only preview")
        installed=parent/"coopharbor-preview-0.1-cp"
        assert (installed/".coopharbor-preview-install").is_file()
        for f in package.iterdir():
            assert hashlib.sha256(f.read_bytes()).digest()==hashlib.sha256((installed/f.name).read_bytes()).digest()
        count+=1
        run(install,"--parent",str(parent).replace("\\","/"),expected=1,contains="already exists")
        run(installed/"coopharbor-preview","diagnose",contains="MOCK_DOTNET")
        count+=2
        keep=installed/"user-data.keep"
        keep.write_bytes(b"fixture user data")
        changed=installed/"README.md"
        original=changed.read_bytes()
        changed.write_bytes(original+b"\nuser change")
        run(installed/"uninstall.sh",expected=1,contains="SHA-256 mismatch")
        assert changed.read_bytes().endswith(b"user change") and keep.read_bytes()==b"fixture user data"
        changed.write_bytes(original)
        run(installed/"uninstall.sh",contains="user files preserved")
        assert list(installed.iterdir())==[keep] and keep.read_bytes()==b"fixture user data"
        count+=2
        run(install,contains="Installed read-only preview")
        default=default_home/".local"/"share"/"coopharbor-preview-0.1-cp"
        assert default.is_dir()
        run(default/"uninstall.sh",contains="Preview removed.")
        assert not default.exists()
        count+=2
        print(f"PASS {rid}: syntax, root/arch/runtime refusal, safe install/check/launcher/uninstall, changed file and unknown data preserved")
    print(f"TOTAL {count} PASS; Win32 Git-for-Windows shell fixture with mocked platform/runtime; native Linux/macOS execution NOT tested.")
if __name__=="__main__":
    main()
