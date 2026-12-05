# Registry transaction engine

The registry transaction service is the first guarded write layer for 360 Tweaks.

## Guarantees
- Preview reads the existing value and describes the proposed value without writing.
- Apply validates the request and its registry data type.
- Original value, type, key existence and value existence are persisted to a uniquely named JSON backup before modification.
- The changed value is read back and verified.
- If application or verification fails, the transaction attempts to restore the original state immediately.
- Revert uses the stored backup and verifies the restored value.
- Machine-wide changes require an elevated process.
- Several highly sensitive machine registry locations are blocked from automated writes.

## Current limitations
- Requests must come from the curated internal catalogue; do not expose arbitrary registry path entry in the UI.
- This engine has not yet been exercised against real Windows registry scenarios.
- Registry rollback is not a substitute for a system restore point.
- The first version supports String, ExpandString, DWord, QWord, Binary and MultiString values.
- A backup is retained after revert so that operations remain auditable.

## Next validation
Add Windows integration tests using disposable test keys under HKCU, including create/update/delete/revert cases and simulated access failures, before wiring the service to end-user tweak buttons.
