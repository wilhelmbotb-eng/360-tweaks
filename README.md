# 360 Tweaks

A Windows 10/11 optimisation and diagnostics utility built independently for the 360 brand.

## Technology
- C# / .NET 8
- WPF (Windows Desktop)
- Windows APIs and documented configuration interfaces

## Current implementation
- Silver / graphite WPF application shell
- Overview and tweak catalogue navigation
- Live local system information: processor name, logical processors, physical memory, system-drive capacity, Windows version and device name
- Local JSON Lines activity log under the user's LocalAppData 360Tweaks/Logs directory
- Reversible registry transaction service with preview, backup, verification and rollback
- Windows registry smoke tests in CI for preview, apply and revert scenarios
- Power plan inventory and explicit switching using powercfg.exe
- Previous power plan is persisted to a backup and can be restored
- GitHub Actions publishes a self-contained Windows x64 development build artifact after CI checks pass (14-day retention)
- Catalogue entries remain unavailable until each tweak is independently implemented and verified

## Design and safety principles
- Every actionable tweak explains its purpose and risk
- Reversible changes with captured original values wherever possible
- No fake performance claims or placeholder actions
- Hardware and Windows-version awareness
- Safe defaults: preview before applying
- No automatic bulk changes or forced service disabling

## Build
Requires Windows and the .NET 8 SDK with the Windows Desktop workload.

```powershell
dotnet restore ./tests/RegistryEngine.Smoke/RegistryEngine.Smoke.csproj
dotnet build ./src/360Tweaks/360Tweaks.csproj --configuration Release
dotnet run --project ./tests/RegistryEngine.Smoke/RegistryEngine.Smoke.csproj --configuration Release
dotnet run --project ./src/360Tweaks/360Tweaks.csproj
```

## Development
See [docs/ROADMAP.md](docs/ROADMAP.md) and [docs/REGISTRY-ENGINE.md](docs/REGISTRY-ENGINE.md). Power-plan behaviour is described in [docs/POWER-PLANS.md](docs/POWER-PLANS.md).

## Safety
This software can change Windows configuration. Review each operation before applying it. The application asks for confirmation before switching power plans and saves the previous scheme for rollback. Some operations may require administrator privileges.
