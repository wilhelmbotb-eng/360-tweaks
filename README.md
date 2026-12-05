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
- Catalogue entries clearly marked unavailable until apply, verification and rollback are implemented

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
dotnet restore ./src/360Tweaks/360Tweaks.csproj
dotnet build ./src/360Tweaks/360Tweaks.csproj --configuration Release
dotnet run --project ./src/360Tweaks/360Tweaks.csproj
```

## Development
See [docs/ROADMAP.md](docs/ROADMAP.md). The project is developed in small verifiable milestones. A feature is not marked complete until it builds and its behaviour and rollback path have been tested on supported Windows versions.

## Safety
This software can change Windows configuration as features are added. Review each operation before applying it. Create a restore point and keep backups before making system-level changes. Some operations may require administrator privileges.
