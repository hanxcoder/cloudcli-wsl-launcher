# CloudCLI Desktop Launcher for WSL 2.2.1

[English](README.md) · [简体中文](readme_zh-CN.md) · [繁體中文](readme_zh-TW.md)

这个启动器负责在 WSL 中托管上游 `cloudcli` 服务，并用 Windows 桌面窗口（WinForms + WebView2）呈现原有的 Web 界面。安装包内含启动器本体和 WebView2 运行库组件，服务端与页面功能由上游项目提供。

[更新日志](CHANGELOG.md)

## 部署

1. 在 Windows PowerShell 中运行 `wsl -l -q`，确认默认使用的 WSL 发行版。如果尚未安装 WSL，先执行 `wsl --install` 并完成初始化。
2. 确保排在第一位的发行版已安装 Node.js 22+ 与 npm。如需手动安装[上游 CloudCLI](https://github.com/siteboon/claudecodeui)，可执行：

   ```bash
   npm install -g @cloudcli-ai/cloudcli
   command -v cloudcli
   cloudcli start --port 3001
   ```

   在浏览器打开 `http://localhost:3001/` 确认页面正常加载后，回到 WSL 终端按 `Ctrl+C` 停掉测试服务，避免占用端口。
3. 在 Windows 上安装 Microsoft Edge WebView2 Runtime，然后下载并运行 [CloudCLI-Setup-2.2.1.exe](https://github.com/hanxcoder/cloudcli-wsl-launcher/releases/download/v2.2.1/CloudCLI-Setup-2.2.1.exe)。安装结束页可勾选“运行 CloudCLI”（默认不勾选）。
4. 启动 CloudCLI 后选择一种配置方式：
   - **帮我配置并启动**：全程带实时进度条。缺失 WSL 时后台静默安装，在窗口内引导创建 Linux 用户，并把独立版 Node.js 22 LTS 与 CloudCLI 装到 WSL 原生 ext4 目录（默认端口 3001）；同时可按需勾装 **Claude Code**、**Cursor CLI** 或 **OpenCode**。
   - **自定义或使用已有部署**：可自定本机端口；若机器上有多个开发用发行版，可手动指定目标发行版（自动过滤 Docker / Rancher / Podman 等容器发行版），并从 `PATH` 与常见版本管理器（`nvm`、`fnm`、`volta`、`asdf`、`mise`、`nodenv`、`pnpm`、`proto`、`n`、Linuxbrew、Nix 及登录 shell 兜底）检索 Node.js 22+。如果你自己管理服务进程，取消勾选“服务未运行时自动启动”即可。连接成功后会自动保存配置。

界面语言默认跟随 Windows 系统，也可在启动前通过环境变量 `CLOUDCLI_LANG` 指定为 `zh-CN`、`zh-TW` 或 `en`。窗口内按 `F5` 可刷新页面，按 `Ctrl+I` 可打开开发者工具，外部链接会自动交由 Windows 默认浏览器打开。
需要静默覆盖更新时，带 `/UPDATE` 参数运行安装包即可；程序会读取已登记的安装路径，未检测到现有安装时以退出码 2 中止。

## 安装 AI 编程 CLI

CloudCLI 本身只提供工作台界面，实际驱动编码的 CLI Agent（**Claude Code**、**Cursor CLI**、**OpenCode**、**Codex CLI**）运行在 WSL 中：

- **首次配置顺带安装**：选择“帮我配置并启动”时，可以直接勾选需要用到的 **Claude Code**、**Cursor CLI** 或 **OpenCode**，启动前自动装好。**Codex CLI** 已随 CloudCLI 附带，装完就能直接登录。
- **随时通过托盘安装或升级**：右键右下角系统托盘里的 CloudCLI 图标，点选“**安装 AI 编程工具**”，即可在内置窗口中安装或更新 **Claude Code**、**Cursor CLI**、**OpenCode**（`opencode-ai@1.19.6`）或独立版 **Codex CLI**。安装后的命令会自动放到 `~/.local/bin`，在 CloudCLI 里和 WSL 终端里都能直接调用。
- **账号登录**：装好后可在 CloudCLI 的 **设置 → Agents** 页面直接登录，也可以在 WSL 终端里运行一次对应命令完成授权。如果你自己用 `nvm`、`fnm`、`Volta` 等工具管理 Node.js，可参考 [WSL 中部署 AI 编程 CLI 指南](docs/agent-clis.zh-CN.md)。

## 服务启停与数据

启动时程序会先探测目标端口：已有 CloudCLI 实例在运行就直接接入；若开启了自动启动且端口空闲，则在 WSL 中拉起服务；端口被其他程序占用时会弹出提示。点击窗口右上角关闭只是最小化到系统托盘：从托盘选“打开窗口”可恢复界面，选“退出”会关闭启动器并停掉由它拉起的服务（外部自行启动的服务不受影响；如果当前连接的服务中途退出，启动器也会随之退出）。

日志和浏览器运行数据均存放在安装目录下：

- `logs\launcher.log`：启动器自身运行与状态日志。
- `logs\server.log`：WSL 中 CloudCLI 服务的启动与运行日志。
- `logs\ai-cli-install.log`：通过启动器安装或升级 AI 编程工具的日志。
- `data\webview2`：WebView2 用户数据目录（首次运行时若发现 `%LOCALAPPDATA%\CloudCLI\webview2` 下有旧数据会自动迁移过来）。卸载时会一并清理 `logs` 与 `data` 目录。

## 从源码构建

在 WSL 的 Bash 环境下使用 .NET SDK 与 NSIS 编译打包，依赖说明、完整命令和输出路径见[英文 README 的构建说明](README.md#build)。

## 许可证

本启动器基于 [GPL-3.0-only](LICENSE) 开源；[上游 CloudCLI](https://github.com/siteboon/claudecodeui/blob/main/LICENSE) 采用 AGPLv3 协议；随安装包附带的 Microsoft WebView2 SDK DLL 遵循微软对应许可条款。
