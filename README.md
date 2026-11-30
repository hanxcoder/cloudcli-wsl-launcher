# CloudCLI Desktop Launcher for WSL 2.2.0

[English](README.md) · [简体中文](readme_zh-CN.md) · [繁體中文](readme_zh-TW.md)

Run CloudCLI in WSL and open its web interface in a Windows desktop window. This WinForms launcher uses WebView2 to display the page and WSL to run the service.

[Release notes](CHANGELOG.md)

## Deployment

1. In Windows PowerShell, run `wsl -l -q` to find the distribution the launcher will use. If WSL is missing, install it with `wsl --install` and complete the distribution's first-run setup.
2. Install Node.js 22 or later and npm in the first listed distribution. If you prefer to install [CloudCLI](https://github.com/siteboon/claudecodeui) yourself, run:

   ```bash
   npm install -g @cloudcli-ai/cloudcli
   command -v cloudcli
   cloudcli start --port 3001
   ```

   Open `http://localhost:3001/` in a Windows browser to check that the CloudCLI page loads. Press `Ctrl+C` in the WSL terminal to stop the test instance before trying automatic startup.
3. Install the Microsoft Edge WebView2 Runtime on Windows, then download and run [CloudCLI-Setup-2.2.0.exe](https://github.com/hanxcoder/cloudcli-wsl-launcher/releases/download/v2.2.0/CloudCLI-Setup-2.2.0.exe). On the final installer page, select **Run CloudCLI** to open it immediately. The checkbox is cleared by default.
4. Open CloudCLI. Choose **Set it up for me** for silent background WSL installation, in-app Linux user creation, isolated Node.js 22 LTS & CloudCLI setup on native WSL ext4 with live progress bars on port 3001, and optional first-run installation of **Claude Code**, **Cursor CLI**, or **OpenCode**. Choose **Customize or use an existing setup** to set a local port, pick a WSL distribution when multiple developer distributions exist (Docker/Rancher/Podman container distros are filtered automatically), and auto-detect Node.js 22+ across `PATH` and major version managers (`nvm`, `fnm`, `volta`, `asdf`, `mise`, `nodenv`, `pnpm`, `proto`, `n`, Linuxbrew, Nix, plus login shell fallback). To connect to a service you manage yourself, clear the option to start it when offline. The launcher remembers your choice after a successful connection.

Press `F5` to reload or `Ctrl+I` to open developer tools. Links requesting a new window open through Windows. The launcher follows the Windows display language. Set `CLOUDCLI_LANG` to `en`, `zh-CN`, or `zh-TW` to override it.
To update an existing installation silently, run the installer with `/UPDATE`. It uses the registered installation directory and exits with code 2 if the launcher is missing.

## Install AI coding CLIs

CloudCLI is the workspace, while the AI coding agents it supports (**Claude Code**, **Cursor CLI**, **OpenCode**, and **Codex CLI**) are installed in WSL:

- **First-run setup**: Under **Set it up for me**, optionally check **Claude Code**, **Cursor CLI**, or **OpenCode** to install them before CloudCLI first starts. **Codex CLI** is bundled with CloudCLI and ready to sign in out of the box.
- **Anytime from the system tray**: Right-click the CloudCLI tray icon and choose **Install AI coding CLIs** to install or update **Claude Code**, **Cursor CLI**, **OpenCode** (`opencode-ai@1.19.6`), or standalone **Codex CLI** directly inside the launcher. Executables are exposed in `~/.local/bin` so they work in both CloudCLI and WSL terminals.
- **Sign in**: Sign in directly inside CloudCLI (**Settings → Agents**) or run the CLI once in WSL. If you manage Node.js yourself (`nvm`, `fnm`, `Volta`, etc.), see the [AI Coding CLI Deployment Guide](docs/agent-clis.md).

## Service and data

The launcher checks the configured port and connects to an existing CloudCLI service. If startup is enabled and the port is free, it starts CloudCLI in WSL. It reports an error if another service occupies the port. When you close the window, CloudCLI stays in the system tray. Use **Open window** to restore it or **Exit** to stop a service started by this launcher and close the launcher. A service started separately keeps running. The launcher exits if the connected service stops.

The launcher writes to `logs\launcher.log` under its installation directory, service startup output goes to `logs\server.log`, and tray/in-app agent installation logs go to `logs\ai-cli-install.log`. WebView2 stores its profile in `data\webview2` under the installation directory and imports an existing profile from `%LOCALAPPDATA%\CloudCLI\webview2` on first use if available. Uninstalling removes the local `logs` and `data` directories.

## Build

From the project root in WSL, use Bash with a .NET SDK and NSIS on your PATH. The commands below use the .NET Framework 4.8 assemblies from the Windows host mounted at `/mnt/c`.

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

The installer is written to `dist/CloudCLI-Setup-2.2.0.exe`.

## License

CloudCLI Desktop Launcher for WSL is licensed under [GPL-3.0-only](LICENSE). [Upstream CloudCLI](https://github.com/siteboon/claudecodeui/blob/main/LICENSE) is licensed under AGPLv3. The bundled Microsoft WebView2 SDK DLLs are subject to Microsoft’s license terms.
