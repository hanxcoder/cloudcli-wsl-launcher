# 在 WSL 中部署 AI 程式設計 CLI（Claude Code、Cursor CLI、OpenCode、Codex）

[English](agent-clis.md) · [简体中文](agent-clis.zh-CN.md) · [繁體中文](agent-clis.zh-TW.md)

[CloudCLI](https://github.com/siteboon/claudecodeui) 本身是伺服器端與網頁介面工作區（提供桌面／網頁介面、檔案瀏覽、Git 與對話工作階段管理），實際提供 AI 程式開發能力的後端來自你在 WSL 中安裝並登入的各項 CLI 工具。

請將要使用的 CLI 安裝在 **與 CloudCLI 相同的 WSL 發行版** 中（也就是在 Windows PowerShell 執行 `wsl -l -q` 所列出的第一個發行版，或啟動器中所選定的發行版）。

---

## 前置準備

請先在 WSL 終端機確認已具備 Node.js 22 以上版本與 `npm`（建議使用 [nvm](https://github.com/nvm-sh/nvm) 管理）：

```bash
node --version
npm --version
```

> **提示**：如果你使用的是啟動器的「自動設定並啟動」，無需自行管理 Node.js。你可以在初次設定頁面勾選 **Claude Code**、**Cursor CLI** 或 **OpenCode**，或隨時在右下角通知區域圖示按右鍵選擇「**安裝 AI 程式開發工具**」，於啟動器內直接安裝或更新（**Codex CLI** 已隨 CloudCLI 附帶，開箱即可登入）。以下手動步驟適用於自行管理 Node.js 的使用者。

---

## 1. Claude Code（Anthropic）

於 WSL 中安裝：

```bash
npm install -g @anthropic-ai/claude-code
```

驗證並完成初次登入：

```bash
claude --version
claude
```

依終端機提示完成 Anthropic 帳號登入（或設定 `ANTHROPIC_API_KEY`），也可直接在 CloudCLI 的 **設定 → Agents** 頁面登入與使用。

---

## 2. Cursor CLI

以一般 WSL 使用者身份安裝：

```bash
curl -fsSL https://cursor.com/install | bash
```

驗證（`cursor-agent` 預設安裝至 `~/.local/bin`）：

```bash
cursor-agent --version
```

之後可於 CloudCLI 的 **設定 → Agents** 中或在 WSL 終端機執行 `cursor-agent` 完成登入授權。

---

## 3. OpenCode

於 WSL 中安裝（固定相容 CloudCLI v1 協定的版本）：

```bash
npm install -g opencode-ai@1.19.6
```

驗證：

```bash
opencode --version
```

---

## 4. OpenAI Codex CLI

CloudCLI 已內建 `@openai/codex`，啟動器會在未偵測到獨立版 `codex` 時於服務 `PATH` 尾端自動橋接內建版本，因此於 CloudCLI **設定 → Agents** 中開箱即可直接登入使用。

若同時希望在 WSL 終端機直接執行獨立版 `codex`，可執行：

```bash
npm install -g @openai/codex
codex --version
codex
```

依提示登入 ChatGPT 帳號，或在 WSL 環境中設定 `OPENAI_API_KEY`。

---

## 驗證與排錯

1. **確認安裝於正確的 WSL 發行版**：
   在 Windows PowerShell 執行 `wsl -l -q`，確認 CLI 安裝並登入於 CloudCLI 所使用的發行版。
2. **確認執行檔位於 `PATH` 中**：
   ```bash
   command -v claude cursor-agent opencode codex
   ```
   請確認 `~/.local/bin` 位於 `PATH` 中；若使用 `nvm`、`fnm`、`volta`、`mise` 或 `asdf`，請確認裝有這些全域套件的 Node 版本已設為預設版本。
3. **安裝或登入後介面尚未辨識**：
   在 CloudCLI 視窗按 `F5` 重新載入，或於通知區域右鍵選單點擊 **結束** 後重新開啟，讓伺服器重新掃描 CLI 與登入憑證。
