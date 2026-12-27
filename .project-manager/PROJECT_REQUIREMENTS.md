# Project Requirements

## 1. Goal & Intended Users
- **Problem Solved**: Provide a lightweight, always-available, customizable Windows desktop widget that displays full hardware telemetry (temperatures, fan RPMs, CPU/GPU clocks, loads, RAM frequency & usage, storage/network, and total system power draw) without relying on heavy third-party dashboards.
- **Target Users**: Windows 10/11 desktop PC users (including systems with HVCI/Memory Integrity enabled).
- **Definition of Done**: Standalone `SystemWidget.exe` builds cleanly with 0 errors, reads all available hardware sensors accurately, persists all user layout/visibility/order/autostart preferences, and runs reliably on Windows x64.

## 2. Functional Requirements
- [x] **FR-1**: Real-time monitoring of CPU (total & per-core load, package temp, avg/max clock, power), GPU (load, core/hotspot temp, core/mem clocks, power, fan, VRAM), RAM (used/available/total GB, %, configured MT/s), Fans & Motherboard Temps, Storage & Network, System Info, and Total Power (W).
- [x] **FR-2**: Full sensor explorer (`Усі сенсори`) with search filtering and Min/Max tracking.
- [x] **FR-3**: Resizable frameless glassmorphic window (`300×260` minimum up to full dashboard) with responsive 1/2/3-column grid, UI scaling (`75%–150%`), opacity (`30%–100%`), always-on-top, and position lock.
- [x] **FR-4**: Per-block and per-parameter visibility toggles in Settings (`⚙`) with automatic grid column adaptation.
- [x] **FR-5**: Tile reordering via Drag & Drop on the dashboard and `▲`/`▼` buttons in Settings, persisted across restarts.
- [x] **FR-6**: Total system power consumption card (`ЕНЕРГОСПОЖИВАННЯ (W)`) using PSU sensor when available or CPU + GPU + DRAM + platform overhead estimate.
- [x] **FR-7**: Windows autostart toggle (Settings & Tray) using Task Scheduler (`/SC ONLOGON /RL HIGHEST`) for UAC-free elevated startup.
- [x] **FR-8**: System tray integration (`NotifyIcon`) with show/hide, always-on-top, reset size, autostart, and exit actions.
- [ ] **FR-9**: Consolidated single release folder & repeatable publish script.
- [ ] **FR-10**: Automated unit test coverage for settings normalization, power calculation, and formatting helpers.

## 3. Non-Functional Requirements
- **Performance / Reliability**: Minimal CPU/RAM overhead during 0.5s–2s polling; non-overlapping async snapshot capture (`_isSampling` guard) and resilient error handling on transient sensor read failures.
- **Security**: Elevated execution via `app.manifest` (`requireAdministrator`) and WHQL-signed `PawnIO` driver for HVCI-compatible Ring0 sensor access; no network telemetry or external data exfiltration.
- **Constraints (Platform / External Dependencies)**: Windows 10/11 x64, .NET 8 Desktop Runtime (`Microsoft.WindowsDesktop.App 8.0`), `PawnIO` driver for Ring0 sensors under HVCI, `nvidia-smi` (optional fallback for newer NVIDIA GPUs).
