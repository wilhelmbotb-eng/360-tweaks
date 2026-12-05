# Downloading the development build

Every successful run of the Windows build workflow publishes a self-contained Windows x64 development build.

1. Open the [360 Tweaks GitHub Actions runs](https://github.com/wilhelmbotb-eng/360-tweaks/actions).
2. Open the latest successful run for the `build/real-dashboard-and-core` branch.
3. Download the artifact named `360Tweaks-development-win-x64`.
4. Extract the artifact and launch `360 Tweaks.exe`.

The artifact is for development testing only. It is unsigned, has not yet been validated on a range of physical Windows 10/11 devices, and should not be distributed as a production release. CI retains the artifact for 14 days.
