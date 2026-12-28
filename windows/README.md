# Windows desktop source

Version 0.16 uses the .NET Framework 4.8 and Windows PowerShell. All source is in `v0.16/`; preserve this version folder when building because it is used for isolated smoke-test output and installer assets.

From the `windows` folder:

```powershell
.\v0.16\build.ps1
.\v0.16\build.ps1 -Test -UISmoke
```

The executable is created alongside the version directory. Synthetic smoke test output is created under `v0.16/tests`; it is not part of this source distribution. No Steam/game executables or commercial artwork are embedded. The application can read existing artwork from the user's local Steam library only; the public installer screenshots are generated with neutral artwork by the real `--ui-smoke-appearance` entry point.

The installer requires a matching executable SHA and fresh neutral appearance capture receipt. See `v0.16/installer/Build-Installer.ps1` for build arguments and the exact validation checks. Never include a user's installed server data, options, backups or diagnostics in a release.

Privacy and error reporting: [DIAGNOSTICS.md](v0.16/DIAGNOSTICS.md). License: [MIT](../LICENSE).
