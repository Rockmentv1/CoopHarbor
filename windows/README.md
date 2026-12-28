# Windows desktop

The Windows app uses .NET Framework 4.8 and Windows PowerShell. Source for the first release is in `v0.1/`.

Build from this directory:

```powershell
.\v0.1\build.ps1
.\v0.1\build.ps1 -Test -UISmoke
```

The executable is written alongside the version directory. The test command creates isolated test profiles. These are not real game installations.

The installer build script is in `v0.1/installer/Build-Installer.ps1`. It checks the executable hash and the neutral UI preview receipt before packaging. The app can read artwork from the local Steam library, but game binaries and commercial artwork are not distributed.

See [diagnostics](v0.1/DIAGNOSTICS.md) for report handling and [LICENSE](../LICENSE) for licensing.
