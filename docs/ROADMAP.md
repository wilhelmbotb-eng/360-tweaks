# 360 Tweaks — Development roadmap

## Build principles
- Independent implementation using Windows-native APIs and documented configuration paths.
- Every system change requires a preview, original-value capture, verification, rollback and audit entry.
- No automatic bulk changes, forced service disabling or unsupported BIOS writes.
- A feature is not marked complete until it builds and has been tested on supported Windows versions.

## Milestone 1 — Foundation
- [x] .NET 8 WPF application shell
- [x] Silver / graphite visual foundation
- [x] Initial catalogue model
- [x] Live local system snapshot service
- [x] Local JSONL activity log
- [x] Windows CI build

## Milestone 2 — Safe core
- [x] Reversible registry transaction engine (preview, backup, verify, rollback)
- [x] Windows smoke tests for registry preview, apply and revert
- [ ] Restore-point preflight and explicit user confirmation
- [ ] Change history UI with restore actions
- [ ] Admin capability detection and safe elevation flow
- [ ] Settings backup and export

## Milestone 3 — Optimisation modules
- [x] Power-plan inventory
- [x] Explicit power-plan switching with previous-plan backup and restore
- [ ] Gaming and capture settings
- [ ] Startup application inventory
- [ ] Temporary-file scan with allowlisted cleanup
- [ ] Network diagnostics (read-only first)
- [ ] Windows services inventory with dependency awareness
- [ ] Storage health and SSD information

## Milestone 4 — Hardware and drivers
- [ ] Hardware inventory
- [ ] Signed driver inventory
- [ ] Windows Update driver discovery
- [ ] Driver backup and restore workflow
- [ ] Vendor driver links and version comparison

## Milestone 5 — Quality
- [ ] Windows 10/11 compatibility matrix
- [ ] Automated tests for every reversible operation
- [ ] Installer and signed release pipeline
- [ ] Crash reporting that is opt-in and privacy-preserving
