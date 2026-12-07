<p align="center">
  <img src="assets/readme/logo.png" alt="CloudCLI Desktop Launcher 圖示" width="88" height="88">
</p>

<h1 align="center">CloudCLI Desktop Launcher for WSL 2.2.1</h1>

<p align="center">
  <strong>在原生 Windows 桌面視窗中執行 WSL 裡的 CloudCLI</strong>
</p>

<p align="center">
  透過 WinForms 與 WebView2 呈現 CloudCLI 網頁介面，託管 WSL 服務生命週期，提供一鍵環境設定、系統列選單與內建 AI CLI 工具安裝
</p>

<p align="center">
  <a href="https://github.com/hanxcoder/cloudcli-wsl-launcher/releases/tag/v2.2.1"><img src="https://img.shields.io/badge/Release-v2.2.1-3B82F6?style=flat-square" alt="Release v2.2.1"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20%2B%20WSL2-0078D6?style=flat-square&logo=windows&logoColor=white" alt="Windows 10/11 + WSL2">
  <img src="https://img.shields.io/badge/WebView2-WinForms-6366F1?style=flat-square" alt="WebView2 WinForms">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0--only-22C55E?style=flat-square" alt="License GPL-3.0-only"></a>
</p>

<p align="center">
  <a href="README.md">English</a> · <a href="readme_zh-CN.md">简体中文</a> · <a href="readme_zh-TW.md">繁體中文</a>
</p>

<p align="center"> ·
  <a href="#介面預覽">介面預覽</a> ·
  <a href="#部署步驟">部署步驟</a> ·
  <a href="#安裝-ai-程式開發-cli">安裝 AI 程式開發 CLI</a> ·
  <a href="#服務與資料">服務與資料</a> ·
  <a href="#從原始碼建置">從原始碼建置</a> ·
  <a href="CHANGELOG.md">更新紀錄</a> ·
</p>

<p align="center"><em>原生 Windows 桌面視窗中的 CloudCLI 工作區</em></p>
<p align="center">
  <img src="assets/readme/zh-TW/workspace.png" alt="原生 Windows 桌面視窗中的 CloudCLI 工作區" width="900">
</p>

## 介面預覽

<p align="center">
  <img src="assets/readme/zh-TW/setup.png" alt="初次啟動設定模式選擇" width="49%">
  <img src="assets/readme/zh-TW/progress.png" alt="4 步驟環境部署即時進度" width="49%">
</p>
<p align="center"><em>初次啟動設定模式選擇 &amp; 4 步驟 WSL / Node.js / CloudCLI 即時部署進度</em></p>

<p align="center">
  <img src="assets/readme/zh-TW/wsl-user.png" alt="應用程式內建立 WSL Linux 使用者" width="49%">
  <img src="assets/readme/zh-TW/ai-cli-installer.png" alt="系統列內建 AI 程式開發工具安裝視窗" width="49%">
</p>
<p align="center"><em>應用程式內建立 Linux 使用者 &amp; 系統列內建 AI 程式開發工具安裝視窗</em></p>

## 部署步驟

1. 在 Windows PowerShell 執行 `wsl -l -q`，確認啟動器預設會使用的 WSL 發行版。若尚未安裝 WSL，請先執行 `wsl --install` 並完成初次設定。
2. 確認清單中的第一個發行版已安裝 Node.js 22 以上版本與 npm。若想自行安裝[上游 CloudCLI](https://github.com/siteboon/claudecodeui)，請執行：

   ```bash
   npm install -g @cloudcli-ai/cloudcli
   command -v cloudcli
   cloudcli start --port 3001
   ```

   在 Windows 瀏覽器開啟 `http://localhost:3001/` 確認畫面能正常載入後，回到 WSL 終端機按 `Ctrl+C` 停止測試服務，再啟動桌面程式。
3. 在 Windows 安裝 Microsoft Edge WebView2 Runtime，接著下載並執行 [CloudCLI-Setup-2.2.1.exe](https://github.com/hanxcoder/cloudcli-wsl-launcher/releases/download/v2.2.1/CloudCLI-Setup-2.2.1.exe)。安裝完成頁面可勾選「執行 CloudCLI」立即開啟（預設不勾選）。
4. 開啟 CloudCLI 後選擇設定模式：
   - **自動設定並啟動**：提供即時進度條，會在背景安裝尚未就緒的 WSL、於視窗內引導建立 Linux 使用者帳號，並將獨立版 Node.js 22 LTS 與 CloudCLI 安裝到 WSL 原生 ext4 目錄（預設連接埠 3001）；也可順便勾選安裝 **Claude Code**、**Cursor CLI** 或 **OpenCode**。
   - **自訂設定或使用現有部署**：可指定本機連接埠；若環境中裝有多個開發用發行版，可自行挑選目標發行版（Docker／Rancher／Podman 等容器發行版會自動排除），並從 `PATH` 與常見版本管理員（`nvm`、`fnm`、`volta`、`asdf`、`mise`、`nodenv`、`pnpm`、`proto`、`n`、Linuxbrew、Nix 及登入 shell 備援）偵測 Node.js 22+。若服務由你自己管理，取消勾選「服務未執行時自動啟動」即可。連線成功後系統會記住你的設定。

介面語言預設跟隨 Windows 顯示語言，也可在啟動前設定環境變數 `CLOUDCLI_LANG` 為 `zh-TW`、`zh-CN` 或 `en`。在視窗中按 `F5` 可重新整理，按 `Ctrl+I` 可開啟開發人員工具；需要開新視窗的連結會交由 Windows 預設瀏覽器開啟。
若要於背景自動更新現有安裝，請加上 `/UPDATE` 參數執行安裝程式；它會讀取已登錄的安裝目錄，找不到既有安裝時則以結束代碼 2 中止。

## 安裝 AI 程式開發 CLI

CloudCLI 本身是操作工作區，背後實際協作的 AI 代理工具（**Claude Code**、**Cursor CLI**、**OpenCode**、**Codex CLI**）則安裝在 WSL 裡：

- **初次設定時一併安裝**：選擇「自動設定並啟動」時，可直接勾選要安裝的 **Claude Code**、**Cursor CLI** 或 **OpenCode**，在服務首次啟動前就會幫你裝好。**Codex CLI** 已隨 CloudCLI 內建，裝完即可直接登入使用。
- **從工作列通知區域隨時安裝或更新**：在右下角 CloudCLI 圖示上按右鍵點選「**安裝 AI 程式開發工具**」，就能在啟動器視窗內直接安裝或更新 **Claude Code**、**Cursor CLI**、**OpenCode**（`opencode-ai@1.19.6`）或獨立版 **Codex CLI**。安裝完成後會在 `~/.local/bin` 建立指令，無論在 CloudCLI 還是 WSL 終端機中都能直接呼叫。
- **登入帳號**：可直接在 CloudCLI 的「**設定 → Agents**」頁面登入，或在 WSL 終端機執行一次對應指令完成驗證。若你平時自行管理 Node.js（如 `nvm`、`fnm`、`Volta` 等），請參閱 [WSL 中部署 AI 程式開發 CLI 指南](docs/agent-clis.zh-TW.md)。

## 服務與資料

啟動器會先檢查設定的連接埠：若已有 CloudCLI 服務在執行就會直接連線；若開啟了自動啟動且連接埠可用，則會在 WSL 中啟動服務（若連接埠已被其他程式佔用會顯示錯誤訊息）。關閉視窗時程式會常駐於系統通知區域：選「開啟視窗」可叫回畫面，選「結束」會關閉啟動器並一併停止由它啟動的服務（另行手動啟動的服務會繼續執行；若目前連線的服務中斷，啟動器也會跟著結束）。

記錄檔與瀏覽器資料皆存放在安裝目錄下：

- `logs\launcher.log`：啟動器本身的執行紀錄。
- `logs\server.log`：WSL 中 CloudCLI 服務的輸出紀錄。
- `logs\ai-cli-install.log`：透過啟動器安裝或更新 AI 程式開發工具的紀錄檔。
- `data\webview2`：WebView2 使用者設定檔目錄（初次啟動時若偵測到 `%LOCALAPPDATA%\CloudCLI\webview2` 有舊資料會自動匯入）。解除安裝時會一併移除 `logs` 與 `data` 目錄。

## 從原始碼建置

在 WSL 的 Bash 環境使用 .NET SDK 與 NSIS 編譯封裝。所需工具、完整指令與輸出路徑請見[英文 README 的建置說明](README.md#build)。

## 授權條款

本專案啟動器採用 [GPL-3.0-only](LICENSE) 授權；[上游 CloudCLI](https://github.com/siteboon/claudecodeui/blob/main/LICENSE) 採用 AGPLv3 授權；隨附的 Microsoft WebView2 SDK DLL 適用微軟授權條款。
