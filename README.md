# Kexi — Adaptive Keyboard & Taskbar System (Windows)

A modular, context-aware **Adaptive Keyboard & Taskbar System** for Windows built with **C# / .NET 11 + WPF + Win32 P/Invoke**.

Kexi detects what you are actively doing and dynamically adapts keyboard behaviors and a contextual taskbar-docked HUD across four core scenarios (**Gaming**, **Music**, **Coding**, **Movie/Media**) plus a safe **Default** fallback.

---

## Architecture (5 Decoupled Modules)

| Module | Location | Responsibility |
| --- | --- | --- |
| **1. Activity Detector** | `src/Kexi.Core/ActivityDetector` + `Win32WindowContextProvider` | Polls foreground window title, process name, exe path, and fullscreen state. Debounces brief window flickers (default `600ms`). |
| **2. Adaptive Intelligence Engine** | `src/Kexi.Core/Intelligence` | Deterministic priority rule-based classifier v1 implementing `IContextClassifier` so future AI/ML classifiers can be plugged in without rewriting UI or hooks. |
| **3. Keyboard Manager** | `src/Kexi.Core/Keyboard` + `Win32KeyboardHookAdapter` | Installs a `WH_KEYBOARD_LL` low-level hook on a dedicated message-loop thread. Supports safe pass-through for critical OS shortcuts (`Alt+Tab`, `Alt+F4`, `Win+*`, `Ctrl+Shift+Esc`, `Ctrl+Alt+Delete`), prevents self-injection recursion, and provides a global Emergency Bypass hotkey (`Ctrl+Alt+Shift+B`). |
| **4. Taskbar Manager** | `src/Kexi.App/Views/TaskbarHudWindow.*` | Docked, always-on-top, non-activating overlay adapting layout density per mode (`Minimal` for Movie, `Compact` for Default/Music, `Rich` for Coding/Gaming). |
| **5. Customisation** | `src/Kexi.Core/Customization` + `config/profiles.json` | Loads, validates, saves, and hot-reloads JSON profiles, rules, priorities, and key mappings via `FileSystemWatcher`. |

### Independent Mini Toggle & System Tray Lifecycle
- `App.xaml` runs with `ShutdownMode="OnExplicitShutdown"`.
- The **Mini Toggle Window** (compact draggable pill) and **System Tray Icon** run independently of the **Main Dashboard**.
- Closing, hiding, or never opening the Main Dashboard **does not** disable Adaptive Mode or unload the keyboard hook.
- Toggling Adaptive Mode ON/OFF from either the Mini Toggle, System Tray, or Dashboard immediately updates keyboard interception and Taskbar HUD state across all surfaces.

---

## Repository Layout

```text
Kexi/
├── LICENSE
├── README.md
├── Kexi.sln
├── config/
│   └── profiles.json
├── src/
│   ├── Kexi.Core/          # OS-agnostic core engine (net11.0)
│   ├── Kexi.Windows/       # Isolated Win32 / Core Audio / DDC-CI adapters (net11.0-windows)
│   └── Kexi.App/           # WPF UI, Mini Toggle, Taskbar HUD, System Tray (net11.0-windows)
└── tests/
    └── Kexi.Tests/         # Zero-dependency automated test runner (net11.0)
```

---

## Setup & Run Instructions (Windows)

### Prerequisites
- Windows 10 or Windows 11
- [.NET 11 SDK](https://dotnet.microsoft.com/) (or retarget `.csproj` files to `net10.0` / `net10.0-windows` if desired)

### Build & Run
```powershell
# Build the entire solution
dotnet build Kexi.sln

# Run unit tests
dotnet run --project tests/Kexi.Tests/Kexi.Tests.csproj

# Launch the desktop app (starts with Mini Toggle + System Tray + Taskbar HUD)
dotnet run --project src/Kexi.App/Kexi.App.csproj
```

---

## Permissions & Elevation Notes (Important on Windows)
Windows enforces **UIPI (User Interface Privilege Isolation)**:
- A standard (non-elevated) low-level keyboard hook (`WH_KEYBOARD_LL`) **cannot intercept or send keystrokes** to windows running as **Administrator** (including some games with anti-cheat or elevated launchers/terminals).
- If you want Kexi to interact with elevated games or admin tools, run `Kexi.App.exe` **as Administrator**.
- Some anti-cheat systems block synthetic `SendInput` or global hooks altogether regardless of elevation.
- **Brightness control** uses DDC/CI via `dxva2.dll` for external monitors. On virtual machines or internal displays that do not expose DDC/CI, Kexi falls back gracefully and displays a clear status message without crashing.

---

## How to Test Each Scenario

1. **Gaming (e.g., CS2, VALORANT, Minecraft, Elden Ring)**
   - Focus the game (or choose **Manual Override → Gaming** from the Mini Toggle/Tray/Dashboard).
   - Confirm `W/A/S/D` pass straight through untouched.
   - Try `Ctrl+Alt+Up/Down/M` for volume, or click **Game Bar / Capture** in the Rich Taskbar HUD.
2. **Music (Spotify / Apple Music)**
   - Focus Spotify (or choose **Manual Override → Music**).
   - `W/S` adjust volume, `A/D` switch tracks, `Space` toggles play/pause, `M` mutes.
   - Need to type in Spotify Search? Toggle Adaptive OFF on the Mini Toggle pill or press **`Ctrl+Alt+Shift+B`** (Emergency Bypass).
3. **Coding (VS Code, Visual Studio, Rider, Windows Terminal)**
   - Focus your IDE (or choose **Manual Override → Coding**).
   - Rich Taskbar HUD shows **Terminal**, **Snip**, **Clipboard**, and **Dashboard** quick actions.
   - Hotkeys: `Ctrl+Alt+T` (Terminal), `Ctrl+Alt+S` (Snip), `Ctrl+Alt+V` (Clipboard History), `Ctrl+Alt+K` (Dashboard).
4. **Movie / Media Player (VLC, MPV, or fullscreen Netflix/Prime Video)**
   - Focus VLC or fullscreen streaming (or choose **Manual Override → Movie**).
   - HUD switches to **Minimal** density showing only playback, volume, and brightness controls.
5. **Independent Lifecycle Check**
   - Open **Main Dashboard** from the System Tray or Mini Toggle (`⊞`).
   - Close the Main Dashboard window (`X`).
   - Confirm the **Mini Toggle pill**, **System Tray icon**, **Taskbar HUD**, and **live keyboard hook** keep working.
   - Toggle Adaptive Mode **OFF** from the Mini Toggle or Tray icon — HUD hides and keyboard hook uninstalls cleanly.
6. **Hot-Reload Customization**
   - Edit `config/profiles.json` (e.g., add a process name or change a key mapping) and save.
   - Kexi validates and hot-reloads the configuration automatically within ~250ms.

---

## Extending Intelligence (AI / ML Hook)
Implement `Kexi.Core.Interfaces.IContextClassifier` and pass it to `AdaptiveSystemController` (or call `controller.Intelligence.SetClassifier(myClassifier)`). No changes are required to `KeyboardManager`, `TaskbarHudWindow`, `MiniToggleWindow`, or `TrayIconManager`.

---

## License
Licensed under the **MIT License**. See [LICENSE](LICENSE) for full details.
