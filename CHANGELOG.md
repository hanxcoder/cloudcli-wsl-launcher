# Changelog

## 2.3.0 · 2026-12-08

- **Direct launch cache & faster WSL discovery**: Added `data/launch-cache.txt` and `direct` mode in `src/launcher-service.cjs` to skip redundant Node.js/CLI discovery and `--version` checks on routine restarts (automatically falling back to full discovery if the cached path breaks). Moved Linux Node.js 22+ discovery into a standalone LF-enforced `src/find-node.sh` script.
- **Redesigned system tray menu**: Switched to a minimalist Windows 11 floating menu with a live read-only port status header, a full-width hairline divider, iconless left-aligned typography with a right chevron on **Install AI coding CLIs**, full-bleed row hover states, automatic taskbar light/dark adaptation (`SystemUsesLightTheme`), unified DPI layout sizing, and full Windows High Contrast system colors.
- **Safer port probing & installer polish**: Kept TCP connect timeouts as `Unreachable` with a 2.5s confirmation re-check in `auto`/`existing` modes instead of treating slow services as available. Quoted `UninstallString`, cleaned up legacy multilingual uninstall shortcuts, packaged/uninstalled `find-node.sh`, and removed the `Ctrl+I` DevTools shortcut.
- **Codebase & documentation**: Split `MainForm` into focused `src/MainForm.*.cs` partial classes, localized `README.md` (Simplified Chinese default) with trilingual UI screenshots, and expanded offline regression tests in `tests/agent-install.cjs`.

## 2.2.1 · 2026-12-04

- Fixed a 120-second startup timeout on WSL2 with mirrored networking. Windows could try IPv6 first for `localhost` even when the running CloudCLI server listened only on IPv4. The launcher now checks `127.0.0.1` first and falls back to `::1` when needed.
- WebView2 opens the address that returned a recognizable CloudCLI page. When reusing an external service, health checks continue on that same address. The launcher records the destination in `logs/launcher.log`.
- After upgrading, WebView2 may ask you to sign in again because the numeric loopback address has a different browser origin from `localhost`.

## 2.2.0 · 2026-12-01

Feature and polish release adding in-app AI coding CLI management, out-of-the-box Codex CLI login support, adaptive window theming, and cleaner Windows install/uninstall process handling.

- **In-app AI coding CLI installer**: Added optional **Claude Code**, **Cursor CLI**, and **OpenCode** (`opencode-ai@1.19.6`) checkboxes to **Set it up for me**, plus a tray menu **Install AI coding CLIs** dialog to install or update **Claude Code**, **Cursor CLI**, **OpenCode**, and **Codex CLI** directly inside the launcher. Logs write to `logs/ai-cli-install.log`, and wrappers in `~/.local/bin/` keep all tools usable from both CloudCLI and WSL terminals.
- **Out-of-the-box Codex CLI bridge**: Bridges upstream CloudCLI's bundled `@openai/codex` binary at the end of the service `PATH` when no standalone `codex` is installed so GUI sign-in works without an extra install step.
- **Adaptive title bar & WebView2 polish**: Automatically switches the Windows title bar between dark and light themes via DWM (`DwmSetWindowAttribute`) to follow the CloudCLI page, hides Edge WebView2's duplicate native password reveal/clear icons on `http:` pages, and refines first-run checkbox chips with custom dark checkboxes, optical centering, and inline SVG checkmarks.
- **Installer & WSL reliability**: Terminates `CloudCLI.exe` process trees cleanly before installing or uninstalling (aborting with a trilingual warning if still locked to prevent partial/fake uninstalls), prefers the launcher-managed Node.js runtime in automatic/installer modes, and hardens first-run Linux user creation and external link validation.

## 2.1.0 · 2026-11-27

Major update bringing zero-to-one automatic WSL/Node.js/CloudCLI onboarding, live deployment progress, multi-distro support, and expanded Node.js version manager detection.

- **End-to-end automatic setup (Option 1)**: Automatically installs WSL (`wsl --install -d Ubuntu --no-launch`) silently in the background with live log streaming, guides first-time Linux username/password creation inside an in-app WebView2 page (never popping up external consoles), downloads and verifies an isolated Node.js 22 LTS runtime, and installs `@cloudcli-ai/cloudcli` onto WSL native ext4 storage (`~/.local/share/cloudcli-launcher/`) for fast installation and startup.
- **Live deployment progress UI**: Replaced the static spinner with a 4-step live checklist featuring per-step progress bars (real MB / percentage for Node.js downloads, live progress parsing for WSL installation, indeterminate bar for npm install) and an elapsed `MM:SS` timer. Local port probing stays silent unless an error occurs.
- **Multi-WSL distribution support**: Filters out container-engine distributions (`docker-desktop`, `docker-desktop-data`, `rancher-desktop`, `rancher-desktop-data`, `podman-machine-*`) so developer distributions are never shadowed, and adds a WSL distribution selector in **Customize or use an existing setup** when two or more distributions are detected (persisted in `data/setup.txt` with backward compatibility).
- **4-tier Node.js 22+ & CloudCLI detection**: Checks system `PATH`, expanded version manager and package paths (`nvm`, `fnm`, `volta`, `asdf`, `mise`, `nodenv`, `pnpm`, `proto`, `n`, Linuxbrew, Nix, plus manager global/shim `cloudcli` binaries), a 6-second login interactive shell fallback (`"$SHELL" -lic`), and the launcher-managed isolated runtime.
- **Reliability & docs**: Fixed UTF-16LE/BOM decoding for `wsl.exe` output on localized Windows systems, separated install (600s) and server boot (120s) timeouts, and added trilingual [AI Coding CLI deployment guides](docs/agent-clis.md) (`en`, `zh-CN`, `zh-TW`).

## 2.0.0 · 2026-11-26

First stable release of CloudCLI Desktop Launcher for WSL.

- Redesigned the first-run setup screen and startup loading screen inside WebView2 with a dark card layout, inline port validation, error banner, and loading spinner, reusing a single WebView2 instance through to the CloudCLI page.
- Upgraded the system tray menu on Windows 11 to use native DWM rounded corners, subtle border, soft system shadow, compact Fluent-proportioned items, and ClearType text rendering, with automatic fallback on Windows 10 and high-contrast themes.

## 1.4.0 · 2026-11-24

- Choose automatic setup or connect to an existing deployment from the main window on first launch. Custom setup supports a local port and an option to connect only. Successful settings carry over to the next launch.
- Automatic setup reuses CloudCLI when available. If installation is needed, npm installs it under the launcher's data directory.
- The launcher starts CloudCLI through WSL directly and checks the Node.js version. It also looks for compatible installations managed by tools such as nvm.
- Startup logs distinguish a missing executable on PATH from a failed probe and record timings. Service output is available in `logs/server.log` under the installation directory.
- Updated English, Simplified Chinese and Traditional Chinese setup messages.

## 1.3.0 · 2026-11-23

- Closing the desktop window keeps CloudCLI available to browser sessions. Use the tray menu to reopen the window or exit. Exiting stops a service started by the launcher and leaves independently started services running.
- The launcher checks port 3001 before startup and reuses an existing CloudCLI service. A second launch leaves the running instance in place.
- The installer now offers to launch CloudCLI on the finish page. The option is off by default.
- Run the installer with `/UPDATE` to update an existing installation silently.

## 1.2.0 · 2026-11-23

First public Windows x64 installer. Changes since 1.0.0:

- The installer follows the scaling of each monitor using PerMonitorV2.
- The desktop window disables the default WebView2 context menu.
- Simplified Chinese startup messages use Microsoft YaHei UI.
- The Start menu uninstall shortcut uses the selected installer language.
- The installer includes the launcher's GPLv3 license and the WebView2 SDK license and notices.

Install upstream CloudCLI in WSL and the WebView2 Runtime on Windows before running the launcher. See the [deployment instructions](https://github.com/hanxcoder/cloudcli-wsl-launcher/blob/v1.2.0/README.md#deployment).
