# 360 Tweaks

A Windows 10/11 optimisation and diagnostics utility built independently for the 360 brand.

## Technology
- C# / .NET 8
- WPF (Windows Desktop)
- Windows APIs and documented configuration interfaces
- Inno Setup installer

## Current implementation
- Silver / graphite WPF application shell
- Overview and tweak catalogue navigation
- Live local system information: processor name, logical processors, physical memory, system-drive capacity, Windows version and device name
- Local JSON Lines activity log under the user's LocalAppData 360Tweaks/Logs directory
- Reversible registry transaction service with preview, backup, verification and rollback
- Windows registry smoke tests in CI for preview, apply and revert scenarios
- Power plan inventory and explicit switching using powercfg.exe
- Previous power plan is persisted to a backup and can be restored
- Self-contained Windows x64 application publishing
- Inno Setup installer generation: 360-Tweaks-Setup.exe
- Catalogue entries remain unavailable until each tweak is independently implemented and verified

## Download and install

After a successful GitHub Actions build:
1. Open the repository's Actions tab.
2. Open the latest successful **Build and Package 360 Tweaks** run.
3. Download the **360-Tweaks-Setup** artifact.
4. Extract the downloaded artifact ZIP.
5. Run `360-Tweaks-Setup.exe` and follow the installation wizard.

The installer includes the .NET runtime, so users do not need to install .NET separately. The current development installer is an unsigned build; Windows SmartScreen may show a warning until the application has an established reputation or is signed with a trusted code-signing certificate.

Versioned releases can also attach the installer automatically when a `v*` tag is published.

## Build locally

Requires Windows, the .NET 8 SDK with the Windows Desktop workload, and Inno Setup.

```powershell
dotnet restore ./tests/RegistryEngine.Smoke/RegistryEngine.Smoke.csproj
dotnet build ./src/360Tweaks/360Tweaks.csproj --configuration Release
dotnet run --project ./tests/RegistryEngine.Smoke/RegistryEngine.Smoke.csproj --configuration Release
dotnet publish ./src/360Tweaks/360Tweaks.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output ./artifacts/360Tweaks-win-x64
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" ./installer/360Tweaks.iss
```

## Development

See [docs/ROADMAP.md](docs/ROADMAP.md), [docs/REGISTRY-ENGINE.md](docs/REGISTRY-ENGINE.md) and [docs/POWER-PLANS.md](docs/POWER-PLANS.md).

## Design and safety principles
- Every actionable tweak explains its purpose and risk
- Reversible changes with captured original values wherever possible
- No fake performance claims or placeholder actions
- Hardware and Windows-version awareness
- Safe defaults: preview before applying
- No automatic bulk changes or forced service disabling

## Safety

This software can change Windows configuration. Review each operation before applying it. The application asks for confirmation before switching power plans and saves the previous scheme for rollback. Some operations may require administrator privileges.
