# CloudCLI Desktop Launcher for WSL 2.2.1

[English](README.md) · [简体中文](readme_zh-CN.md) · [繁體中文](readme_zh-TW.md)

Run CloudCLI in WSL inside a native Windows desktop window. This WinForms launcher hosts the CloudCLI web UI in WebView2 and manages the WSL service lifecycle.

[Release notes](CHANGELOG.md)

## Deployment

1. In Windows PowerShell, run `wsl -l -q` to check which distribution the launcher will use by default. If WSL is not installed yet, run `wsl --install` and finish its initial setup.
2. Ensure Node.js 22+ and npm are available in your default distribution. If you prefer to install [CloudCLI](https://github.com/siteboon/claudecodeui) yourself, run:

   ```bash
   npm install -g @cloudcli-ai/cloudcli
   command -v cloudcli
   cloudcli start --port 3001
   ```

   Visit `http://localhost:3001/` in a Windows browser to confirm it loads, then press `Ctrl+C` in WSL to stop the test server before starting the launcher.
3. Install the Microsoft Edge WebView2 Runtime on Windows, then download and run [CloudCLI-Setup-2.2.1.exe](https://github.com/hanxcoder/cloudcli-wsl-launcher/releases/download/v2.2.1/CloudCLI-Setup-2.2.1.exe). On the finish page, check **Run CloudCLI** if you want to launch it right away (unchecked by default).
4. Open CloudCLI and pick a setup mode:
   - **Set it up for me**: Installs WSL silently if missing, guides first-time Linux user creation inside the app, sets up an isolated Node.js 22 LTS and CloudCLI runtime on native WSL ext4 with live progress bars (port `3001`), and lets you optionally install **Claude Code**, **Cursor CLI**, or **OpenCode**.
   - **Customize or use an existing setup**: Lets you set a custom local port, choose a WSL distribution when multiple developer distros are installed (container distros from Docker, Rancher, or Podman are filtered out automatically), and detect Node.js 22+ across `PATH` and common version managers (`nvm`, `fnm`, `volta`, `asdf`, `mise`, `nodenv`, `pnpm`, `proto`, `n`, Linuxbrew, Nix, plus a login shell fallback). Uncheck the auto-start option if you run the server yourself. Settings are saved after a successful connection.

Press `F5` to reload or `Ctrl+I` to open developer tools; external links open in your default Windows browser. The UI follows your Windows display language and can be overridden with `CLOUDCLI_LANG=en|zh-CN|zh-TW`.
To update an existing installation silently, run the installer with `/UPDATE` (reads the registered install folder and exits with code `2` if not found).

## Install AI coding CLIs

CloudCLI provides the workspace, while its supported AI coding agents (**Claude Code**, **Cursor CLI**, **OpenCode**, and **Codex CLI**) run inside WSL:

- **During first-run setup**: Under **Set it up for me**, check **Claude Code**, **Cursor CLI**, or **OpenCode** to install them before CloudCLI starts for the first time. **Codex CLI** is bundled with CloudCLI and ready to sign in right away.
- **Anytime from the system tray**: Right-click the CloudCLI tray icon and choose **Install AI coding CLIs** to install or update **Claude Code**, **Cursor CLI**, **OpenCode** (`opencode-ai@1.19.6`), or standalone **Codex CLI** directly inside the launcher. Each tool is linked into `~/.local/bin` so it works in both CloudCLI and your WSL shell.
- **Signing in**: Sign in inside CloudCLI (**Settings → Agents**) or run the CLI once in WSL. If you manage Node.js yourself (`nvm`, `fnm`, `Volta`, etc.), see the [AI Coding CLI Deployment Guide](docs/agent-clis.md).

## Service and data

At startup, the launcher checks the configured port and attaches to any running CloudCLI instance. When auto-start is enabled and the port is free, it starts CloudCLI in WSL (or reports an error if another process holds the port). Closing the window keeps the launcher in the system tray: use **Open window** to restore it, or **Exit** to shut down the launcher and any service it started (externally started services stay running; if the connected service stops, the launcher exits too).

Logs and WebView2 state are stored in the installation directory:

- `logs\launcher.log`: launcher diagnostics and lifecycle events.
- `logs\server.log`: CloudCLI WSL server output.
- `logs\ai-cli-install.log`: in-app AI CLI installation output.
- `data\webview2`: WebView2 user profile (migrated from `%LOCALAPPDATA%\CloudCLI\webview2` on first run if present). Uninstalling removes both `logs` and `data`.

## Build

From the project root in WSL, run Bash with a .NET SDK and NSIS on `PATH`. The script links against the .NET Framework 4.8 reference assemblies on Windows via `/mnt/c`.

```bash
(
  set -e
  sdk=$(dotnet --list-sdks | tail -1)
  sdk_root=$(sed -n 's/.*\[\(.*\)\]/\1/p' <<< "$sdk")
  csc="$sdk_root/${sdk%% *}/Roslyn/bincore/csc.dll"
  fw=/mnt/c/Windows/Microsoft.NET/Framework64/v4.0.30319
  mkdir -p dist
  dotnet "$csc" -nologo -nostdlib -target:winexe -platform:x64 \
    -out:dist/CloudCLI.exe -win32icon:src/icon.ico -win32manifest:src/app.manifest \
    -r:"$fw"/{mscorlib,System,System.Core,System.Windows.Forms,System.Drawing}.dll \
    -r:lib/Microsoft.Web.WebView2.{Core,WinForms}.dll src/Program.cs
  cp lib/*.dll LICENSE WebView2-*.txt src/icon.ico src/installer.nsi src/launcher-service.cjs dist/
  cd dist
  makensis -WX -V2 installer.nsi
)
```

The installer is written to `dist/CloudCLI-Setup-2.2.1.exe`.

## License

CloudCLI Desktop Launcher for WSL is licensed under [GPL-3.0-only](LICENSE). [Upstream CloudCLI](https://github.com/siteboon/claudecodeui/blob/main/LICENSE) is licensed under AGPLv3. The bundled Microsoft WebView2 SDK DLLs are subject to Microsoft’s license terms.
