# KingoftheSandbox

A native Windows WPF (.NET 8) GUI for creating, reading, validating, and launching **Windows Sandbox (`.wsb`)** configurations, as well as viewing and managing **Windows Sandbox local Registry policies** (Policy CSP / `WindowsSandbox.admx`).

I worked with Gemini 4 Neon and VSCode to build this for myself to help create and update WSB files for sandboxing. I pushed it to a public repo as there's not reason to make this one private. 

## Features

KingoftheSandbox is organized into **4 dedicated tabs**:

1. **WSB Builder (`.wsb`)**:
   - Full support for all official Microsoft Learn `.wsb` parameters (`vGPU`, `Networking`, `ProtectedClient`, `MemoryInMB` with live host-RAM guardrail, `ClipboardRedirection`, `PrinterRedirection`, `AudioInput`, `VideoInput`, `MappedFolders`, and `LogonCommand`) with inline explanations and security notes.
   - **Guest Startup Tweaks ("Gloves-Off" & QoL)** injected inside the disposable Sandbox only (host PC untouched): Disable Smart App Control (`VerifiedAndReputablePolicyState=0` + `CiTool -r`), Disable SmartScreen, Disable Defender Real-Time Monitoring & Sample Submission, and Explorer Power-User defaults (show file extensions & hidden files) with auto-chaining into a single `cmd.exe /c` command.
   - Collapsible **Advanced / Undocumented `.wsb` Settings** mined from `WindowsSandbox.exe` and `SandboxCommon.dll` (multi-line `<Command>`, `SmartCardRedirection`, `FullScreenMode`, `TargetDisplay`, `RdpTransport`, `RailMode`, `RebootSupport`, `PersistenceSupport`, `StorageConfiguration`, `AccountUser`/`AccountPassword`, `DisplayName`, `WorkingDirectory`, `SandboxName`, `SandboxType`, `SilentMode`, `ExitInfoPath`).
   - Open/read existing `.wsb` files (dialog, drag-and-drop, Explorer context menu, or CLI arg), presets (*Windows Default*, *Hardened / Air-Gapped*, *Gloves-Off (No SAC)*, *Dev & Testing*), live XML preview, validation, **Start WSB with Open File**, and a readable summary bar.
2. **Profiles & Shortcuts**:
   - Save, load, launch, duplicate, and delete named `.wsb` profiles in `%AppData%\KingoftheSandbox\Profiles`.
   - One-click per-user Windows Explorer right-click menu registration (**Edit in KingoftheSandbox** for `.wsb` files, no admin required).
3. **Live Sandboxes (`wsb.exe`)** *(Windows 11 24H2+)*:
   - Lists currently running Windows Sandbox instances with their IDs and IP addresses (`wsb list --raw`, `wsb ip --raw`).
   - Hot-share host folders into a running sandbox (`wsb share`, read-only or read/write), execute live commands as `ExistingLogin` or `System` (`wsb exec`) with stdout/stderr output, reconnect (`wsb connect`), or stop (`wsb stop`).
4. **Local Policies & Host**:
   - Live HKLM read and control over all 8 official `HKLM\SOFTWARE\Policies\Microsoft\Windows\Sandbox` policies (`AllowVGPU`, `AllowNetworking`, `AllowAudioInput`, `AllowVideoInput`, `AllowPrinterRedirection`, `AllowClipboardRedirection`, `AllowMappedFolders`, `AllowWriteToMappedFolders`), with per-policy and per-state explanations, OMA-URI, ADMX metadata, and dependency warnings.
   - Collapsible **Internal / Undocumented Registry Settings** (`DisableStoreApp`, `InstallStoreAppInBackground`, `DebugTracePolicy`, `DebugTraceWprpPath`, `DebugTraceWprpProfile`, `DebugTraceOutputDir`, `DevelopmentMode`).
   - **Backup Live Policies (`.reg`)**, **Export `.reg`**, **Export PowerShell (`.ps1`)**, and **Export Intune OMA-URI (`.csv`)**, plus built-in UAC elevation (**Restart as Administrator**).
   - Live **Host Readiness** diagnostics (Windows Sandbox feature with 1-click elevated enable button if missing, Host Total RAM, Hardware Virtualization, RDP policies, and VBS) and a readable live policy summary bar.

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

