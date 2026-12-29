# HYPE Control Center

A Windows desktop monitor for the Axioo HYPE R 5 Flip OLED, built with C#, WPF, and .NET 8. Monitoring samples are kept in memory for the current session.

## Features

- Live CPU, memory, battery, storage, and uptime summaries with one- and five-minute charts.
- Process memory grouped by process name, with search and paging.
- Battery charge reminders and health information when reported by the device.
- Cooling-policy status and optional CPU temperature and fan readings.
- Monitoring interval, theme, and shortcuts to Windows settings.

## Requirements

- Windows x64 with the .NET 8 Desktop Runtime to run a framework-dependent build.
- .NET SDK 10.0.400 or a later feature-band SDK in the 10.0.4xx band to build this repository. `global.json` selects this SDK band.
- HWiNFO64 with **Shared Memory Support** enabled for optional CPU temperature and fan readings.

## Install and run

Run the app from the repository with the .NET SDK:

```powershell
dotnet run -c Release
```

To publish a framework-dependent build:

```powershell
dotnet publish Hype.csproj -c Release -o publish
```

Copy the full `publish` directory to the target PC. The .NET 8 Desktop Runtime must be installed there.

## Build and test

Build the application and its executable checks in Release:

```powershell
dotnet build Hype.csproj -c Release
dotnet build Tests/Hype.Tests.csproj -c Release -warnaserror
dotnet run --project Tests/Hype.Tests.csproj -c Release --no-build
```

The checks cover calculations, dashboard interactions, and hardware-reading parsers. They read local system information but use simulated delegates for power-policy changes; they do not write Windows power settings. Optional test arguments include `--preview` to write anonymized UI previews, `--minute` to collect data before UI checks, and `--profile` to sample CPU and working-set usage for 30 seconds.

## Limitations

Sensor availability depends on the device and Windows drivers. Battery cycle count, temperature, and health may not be reported. CPU temperature and fan speed require HWiNFO shared memory and only show values reported by its sensors. The app does not directly control fan speed, charging, firmware, or BIOS settings. Windows cooling-policy changes are separate from physical fan behavior and require confirmation. Process working sets may count shared memory in multiple processes.

## References

- [Windows BatteryReport](https://learn.microsoft.com/en-us/uwp/api/windows.devices.power.batteryreport)
- [Windows Power Management](https://learn.microsoft.com/en-us/windows/win32/power/power-management-functions)
- [HWiNFO Shared Memory Interface v2](https://www.hwinfo.com/forum/threads/shared-memory-interface-v2.1032/)
