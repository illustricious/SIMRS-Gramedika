# Installers

| GitHub Actions package | Architecture | .NET 10 |
| --- | --- | --- |
| Windows Setup EXE (Inno Setup) | x64 | [Install Windows x64 Runtime separately](https://dotnet.microsoft.com/en-us/download/dotnet/10.0#runtime-10.0) |
| Debian/Ubuntu .deb | amd64 | Included |
| macOS .dmg | Intel x64 and Apple Silicon arm64, one image each | Included |

## GitHub Actions

Use **Actions → Build installers → Run workflow** with a version such as `0.4.0-rc.1` to produce test artifacts. A matching tag such as `v0.4.0-alpha.202611301500` also publishes the packages and SHA-256 checksums as a GitHub Release.

## Installing

- **Windows**. Install the .NET 10 Runtime for Windows x64, then run the Setup EXE. Setup installs SIMRS Gramedika as a single framework-dependent application EXE.
- **Debian/Ubuntu**. Run `sudo apt install ./simrs-gramedika_<ver>_amd64.deb`.
- **macOS**. Choose the DMG for your processor and drag the app into Applications. The CI build is ad-hoc signed and has no Apple notarization.

Connection profiles and appearance preferences are stored per user under the SIMRS Gramedika configuration directory. Uninstalling keeps these settings.

## Local packaging

Use .NET SDK 10 and Inno Setup 6 for Windows. The script also supports the legacy local MSI and Linux tar.gz build options.

```powershell
./installer/build-installers.ps1 -Only win -Arch x64 -WindowsSetupOnly -WindowsFrameworkDependent -Version 0.4.0-rc.1
./installer/build-installers.ps1 -Only linux -Arch x64 -LinuxDebOnly -Version 0.4.0-rc.1
```

Output goes to `dist/`.

## Windows 0.4.5 alpha

The Windows x64 release provides a compressed Setup EXE. It is framework-dependent and requires the .NET 10 Runtime for Windows x64 installed separately. A single-file portable build was also produced locally but is not included in this release.
