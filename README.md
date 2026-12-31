# Windows Dynamic Island

A customizable **Dynamic Island** utility for Windows 10 & 11 built with **.NET 8** and **WPF**. Features smooth high-refresh-rate morphing animations (up to 144Hz), **Notch** and **Floating Pill** layouts, live media controls, Formula 1 telemetry, weather, system monitoring, clipboard history, and a drag-and-drop file shelf.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet)
![WPF](https://img.shields.io/badge/UI-WPF%20%2F%20Win32-0078D4?style=flat-square&logo=windows)
![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-30D158?style=flat-square)

---

## Preview

https://github.com/user-attachments/assets/15f85ba0-2955-4ace-bc0a-f309d8f7d347

---

## Features

### Fluid Island & Live Activities
- **Notch & Floating Pill Modes:** Switch seamlessly between a top-attached curved notch and a detached floating pill bar.
- **High-Refresh-Rate Animations:** Fluid morphing transitions unlocked for 120Hz/144Hz monitors with automatic fullscreen hiding and top-edge tucking.
- **Hardware & Privacy Indicators:** Real-time camera (green) and microphone (orange) privacy dots, volume HUD, charging/battery alerts, and Bluetooth/headphone/controller connection popups.
- **Windows Notifications:** Intercepts incoming Windows toast notifications directly inside the island.

### Multi-Tab Hub
- **Media Player & Quick Launcher:** Real-time Windows GSMTC media tracking (album art, waveform animation, seekable timeline, playback controls, vertical brightness & volume sliders). Automatically transitions to an installed music app launcher (Spotify, Apple Music, YouTube) when idle.
- **Formula 1 Hub:** Weekend session schedule (Yesterday / Today / Race), session results, live status badges, countdown timers, and full Driver Championship Standings.
- **Weather:** Live conditions, feels-like temperature, humidity, and wind speed with custom vector weather icons.
- **System Monitor:** Lightweight real-time CPU load, RAM usage, and disk space metrics powered by native Win32 APIs.
- **Stopwatch & Countdown Timer:** Preset durations (`1m`–`25m`), detached compact timer bubble when active, and completion alerts.
- **Calendar:** Minimal two-column monthly calendar widget with today indicator.
- **Clipboard History:** Native clipboard format listener supporting text, URLs, code snippets, and live hex color previews with one-click copy.
- **AI Status Tab:** Live status and activity tracking for local AI agent sessions.

<p align="center">
  <img src="assets/weather.png" alt="Windows Dynamic Island - Weather" width="48%" />
  &nbsp;
  <img src="assets/timer.png" alt="Windows Dynamic Island - Stopwatch and Countdown Timer" width="48%" />
</p>

### Quick Drop Shelf (Island Shelf)
- Drag and drop files or images directly onto the island to keep them accessible across apps.
- Drag files right back out into Discord, Slack, browsers, or Explorer.
- **Auto-Screenshot Integration:** Automatically captures `Win + Shift + S` snips onto the shelf with one-click snip trigger.

<p align="center">
  <img src="assets/island_shelf.png" alt="Windows Dynamic Island - Media Player and Island Shelf" width="560" />
</p>

### Deep Customization
- **12 Curated Themes:** 4 solid minimal shades + 8 dark atmospheric gradients, configurable **independently** for Compact and Expanded states.
- **Frosted Glass Blur:** Optional background blur with adjustable intensity.
- **Typography:** Bundled with `Inter`, `Poppins`, `JetBrains Mono`, and `Segoe UI`.
- **Compact Bar Toggles:** Choose which elements appear in compact mode (Clock, Date, Battery, Weather, Shelf Counter).
- **Startup & Pinning:** Launch on Windows startup and always-on-top pinning.

<p align="center">
  <img src="assets/blur.png" alt="Windows Dynamic Island - Frosted Glass Blur Effect" width="560" />
</p>

---

## Tech Stack

- **Framework:** C# / .NET 8 (`net8.0-windows10.0.19041.0`) & WPF
- **Windows APIs:**
  - WinRT `GlobalSystemMediaTransportControls` (Media playback & artwork)
  - WinRT `UserNotificationListener` (System notifications)
  - Core Audio COM API (`IAudioEndpointVolume` & `IMMDeviceEnumerator`)
  - WMI / DXVA2 (`BrightnessManager`)
  - Win32 P/Invoke (`GetSystemTimes`, `GlobalMemoryStatusEx`, `AddClipboardFormatListener`, Registry privacy monitoring)
- **Data & Storage:** `Microsoft.Data.Sqlite`, `System.Text.Json`

---

## Getting Started

### Prerequisites
- Windows 10 (19041+) or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Build & Run
```bash
git clone https://github.com/SametERILTER/WindowsDynamicIsland.git
cd WindowsDynamicIsland
dotnet run
```
Or double-click `start.bat` to launch (automatically builds on first run if needed).

### Build Release Executable
```bash
dotnet publish -c Release -r win-x64 --self-contained false
```

---

## License

This project is licensed under the [MIT License](LICENSE).
