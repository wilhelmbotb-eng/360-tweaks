# 360 Tweaks

A Windows 11 optimisation utility built independently for the 360 brand.

## Technology
- C# / .NET 8
- WPF
- Windows APIs and documented configuration interfaces

## Design principles
- Silver, graphite and black visual identity
- Every actionable tweak explains its purpose and risk
- Reversible changes with captured original values wherever possible
- No fake performance claims or placeholder actions
- Hardware and Windows-version awareness
- Safe defaults: preview before applying

## Status
The initial application shell and catalogue foundation are being built. System-changing features will be added only with verification, rollback and Windows testing.

## Build
Requires Windows and the .NET 8 SDK with the Windows Desktop workload.

```powershell
dotnet build .\src\360Tweaks\360Tweaks.csproj
dotnet run --project .\src\360Tweaks\360Tweaks.csproj
```

## Safety
This software changes Windows configuration. Review each operation before applying it. Create a restore point and keep backups before making system-level changes. Some operations may require administrator privileges.
