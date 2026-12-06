# KingoftheSandbox

A native Windows WPF (.NET 8) GUI for creating, reading, validating, and launching **Windows Sandbox (`.wsb`)** configurations, as well as viewing and managing **Windows Sandbox local Registry policies** (Policy CSP / `WindowsSandbox.admx`).

I worked with Gemini 4 Neon and VSCode to build this for myself to help create and update WSB files for sandboxing. I pushed it to a public repo as there's not reason to make this one private. 

## Features

- **WSB Configuration Builder (`.wsb`)**:
  - Full support for all official Microsoft Learn `.wsb` parameters (`vGPU`, `Networking`, `ProtectedClient`, `MemoryInMB`, `ClipboardRedirection`, `PrinterRedirection`, `AudioInput`, `VideoInput`, `MappedFolders`, and `LogonCommand`) with inline explanations and security notes.
  - Collapsible **Advanced / Undocumented `.wsb` Settings** mined from `WindowsSandbox.exe` and `SandboxCommon.dll` (multi-line `<Command>`, `SmartCardRedirection`, `FullScreenMode`, `TargetDisplay`, `RdpTransport`, `RailMode`, `RebootSupport`, `PersistenceSupport`, `StorageConfiguration`, `AccountUser`/`AccountPassword`, `DisplayName`, `WorkingDirectory`, `SandboxName`, `SandboxType`, `SilentMode`, `ExitInfoPath`).
  - Open/read existing `.wsb` files (file dialog, drag-and-drop, or command-line argument), apply presets (*Windows Default*, *Hardened / Air-Gapped*, *Dev & Testing*), live XML preview, validation, and conflict checks against live local HKLM policies.
  - **Start WSB with Open File** (launches `WindowsSandbox.exe` directly with the open `.wsb` file) and **Quick Launch**.
  - Readable summary bar at the bottom showing effectively enabled/disabled features.
- **Local Policy Configuration (Registry / Policy CSP)**:
  - Live HKLM read and control over all 8 official `HKLM\SOFTWARE\Policies\Microsoft\Windows\Sandbox` policies (`AllowVGPU`, `AllowNetworking`, `AllowAudioInput`, `AllowVideoInput`, `AllowPrinterRedirection`, `AllowClipboardRedirection`, `AllowMappedFolders`, `AllowWriteToMappedFolders`), with per-policy and per-state explanations, OMA-URI, ADMX metadata, and dependency warnings.
  - Collapsible **Internal / Undocumented Registry Settings** (`HKLM\SOFTWARE\Microsoft\Windows Sandbox\Policy` and `CmService\Policy`: `DisableStoreApp`, `InstallStoreAppInBackground`, `DebugTracePolicy`, `DebugTraceWprpPath`, `DebugTraceWprpProfile`, `DebugTraceOutputDir`, `DevelopmentMode`).
  - Live read-only diagnostics for Windows Sandbox feature availability, related RDP policies, and VBS.
  - Built-in UAC elevation (**Restart as Administrator**) for direct Registry writes, plus **Export `.reg` File** for non-elevated or multi-machine deployment.
  - Readable live policy summary bar at the bottom.

## Requirements

- Windows 10 (build 18342+) or Windows 11 (Pro, Enterprise, Education, or IoT Enterprise for Windows Sandbox)
- .NET 8 SDK / .NET 8 Windows Desktop Runtime (`net8.0-windows`)

## Build & Run

```powershell
# Build Release binary
.\build.ps1

# Build and launch
.\build.ps1 -Run

# Build, run unit tests, and launch
.\build.ps1 -Test -Run
```

The compiled binary is written to:
`src\KingoftheSandbox\bin\Release\net8.0-windows\KingoftheSandbox.exe`

## License

This project is licensed under the [MIT No Attribution (MIT-0)](./LICENSE) license — you are free to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of this software with no restrictions or attribution required.

