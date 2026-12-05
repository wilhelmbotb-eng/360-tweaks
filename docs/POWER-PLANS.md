# Power plan manager

The power-plan page uses the built-in Windows `powercfg.exe` command-line interface.

## Read operations
- Lists plans using `powercfg /list`.
- Reads the active plan using `powercfg /getactivescheme`.
- Parses plan identifiers and display names returned by Windows.
- Uses a ten-second process timeout and captures standard output/error.

## Change operations
- Only allows selecting a plan returned by the current local inventory.
- Shows an explicit confirmation prompt before switching.
- Saves the previously active plan to a JSON backup before making the change.
- Runs `powercfg /setactive` and reads the active plan again to verify.
- Attempts to re-activate the previous plan if the switch fails.
- Offers an in-session revert action using the persisted backup.

## Limitations
- Plan switching changes the Windows power profile; it does not guarantee more FPS.
- Power plans can affect fan noise, temperatures and battery runtime.
- A previous scheme must still be installed to restore it.
- A build passing in CI does not replace testing on supported physical laptops and desktops.
