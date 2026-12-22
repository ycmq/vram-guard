# VRAM Guard — Portable Windows GPU Switcher

A **single-file portable Windows executable** (`VramGuard.exe`) with a modern dark Windows 11 Fluent UI. No `.ps1`, no `.bat`, no installation, and no .NET runtime required — just copy `VramGuard.exe` anywhere and double-click it.

VRAM Guard renders in software mode (`RenderMode.SoftwareOnly`), so the app itself consumes **0 MB of GPU VRAM**.

## Features
- **Multi-app checkbox switching:** Check any combination of apps (or use **Select all**, **Check Browsers/Electron**, or **Check >200 MB**) and switch them all at once to **iGPU**, **dGPU**, or **Default**, then **Restart Checked** in one click.
- **G-Sync safe:** Keeps both monitors connected to your discrete GPU so G-Sync stays enabled while offloading browsers and Electron apps to your iGPU via `HKCU\Software\Microsoft\DirectX\UserGpuPreferences`.
- **Live VRAM dashboard:** Shows discrete GPU total/used VRAM (`nvidia-smi` + WMI/CIM fallback), iGPU readiness status, and per-app aggregated Dedicated VRAM usage.
- **Instant per-row switching:** Each row also provides a 3-way `Default | iGPU | dGPU` switcher and per-app **Restart**.
- **Portable profiles & undo:** Export/import your GPU preferences to a portable JSON file next to the `.exe`, or click **Undo Session** to revert all changes made since opening the app.

## How to Use
1. Copy `dist/VramGuard.exe` to your Windows 10/11 PC (Desktop, USB drive, or any folder).
2. Double-click `VramGuard.exe`.
3. If the **Integrated GPU** card shows **Not Detected**, enable **iGPU Multi-Monitor** / **Integrated Graphics** in your BIOS so Windows has an iGPU available for `Power saving` offload.

## Building from Source
```bash
dotnet build VramGuard.csproj -c Release -o dist
```
