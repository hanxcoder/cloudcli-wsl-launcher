# 在 WSL 中部署 AI 程式開發 CLI（Claude Code、Cursor CLI、OpenCode、Codex）

[English](agent-clis.md) · [简体中文](agent-clis.zh-CN.md) · [繁體中文](agent-clis.zh-TW.md)

[CloudCLI](https://github.com/siteboon/claudecodeui) 本身提供桌面與網頁操作工作區（包含檔案瀏覽、Git 檢視與對話階段管理），背後實際負責寫程式與執行任務的 AI 代理則來自你在 WSL 中安裝並登入的各項 CLI 工具。

請務必將需要的 CLI 安裝在 **與 CloudCLI 相同的 WSL 發行版** 中（即在 Windows PowerShell 執行 `wsl -l -q` 時排在第一位的發行版，或你在啟動器中所選定的發行版）。

---

## 事前準備

先在 WSL 終端機確認已安裝 Node.js 22 以上版本與 `npm`（建議使用 [nvm](https://github.com/nvm-sh/nvm) 管理版本）：

```bash
node --version
npm --version
```

> **提醒**：若你使用的是啟動器的「自動設定並啟動」，就不必自己另外管理 Node.js。初次設定時可以直接勾選想裝的 **Claude Code**、**Cursor CLI** 或 **OpenCode**，日後也能隨時在右下角工作列通知區域的圖示按右鍵、點選「**安裝 AI 程式開發工具**」，於啟動器內安裝或更新（**Codex CLI** 已隨 CloudCLI 內建，裝好即可直接登入）。以下手動指令主要是給自行管理 Node.js 環境的使用者參考。

---

## 1. Claude Code（Anthropic）

在 WSL 中全域安裝：

```bash
npm install -g @anthropic-ai/claude-code
```

確認版本並登入：

```bash
claude --version
claude
```

依終端機指示完成 Anthropic 帳號登入（或設定 `ANTHROPIC_API_KEY`），之後也可直接在 CloudCLI 的「**設定 → Agents**」頁面管理登入狀態與使用。

---

## 2. Cursor CLI

請以一般 WSL 使用者身分執行安裝指令碼：

```bash
curl -fsSL https://cursor.com/install | bash
```

確認安裝（`cursor-agent` 預設會裝進 `~/.local/bin`）：

```bash
cursor-agent --version
```

完成後可在 CloudCLI 的「**設定 → Agents**」進行登入，或在 WSL 終端機執行一次 `cursor-agent` 完成驗證。

---

## 3. OpenCode

在 WSL 中安裝（此處鎖定與 CloudCLI v1 協定相容的 `1.19.6` 版本）：

```bash
npm install -g opencode-ai@1.19.6
```

確認版本：

```bash
opencode --version
```

---

## 4. OpenAI Codex CLI

CloudCLI 已內建 `@openai/codex`。只要系統尚未另外安裝獨立版 `codex`，啟動器就會自動把內建版本接到服務的 `PATH` 尾端，因此在 CloudCLI 的「**設定 → Agents**」裡裝好就能直接登入使用。

若平常也想在 WSL 終端機直接執行 `codex` 指令，可以另外安裝一份：

```bash
npm install -g @openai/codex
codex --version
codex
```

依畫面提示登入 ChatGPT 帳號，或在 WSL 環境變數中設定 `OPENAI_API_KEY`。

---

## 驗證與疑難排解

1. **確認安裝在正確的 WSL 發行版**：
   在 Windows PowerShell 執行 `wsl -l -q`，確認 CLI 安裝並登入於 CloudCLI 實際使用的那個發行版中。
2. **確認執行檔位於 `PATH` 搜尋路徑內**：
   ```bash
   command -v claude cursor-agent opencode codex
   ```
   請確認 `~/.local/bin` 已加入 `PATH`；若使用 `nvm`、`fnm`、`volta`、`mise` 或 `asdf`，請確認裝有這些全域套件的 Node 版本已設為預設版本。
3. **安裝或登入後畫面尚未辨識**：
   在 CloudCLI 視窗按 `F5` 重新整理，或在右下角通知區域圖示按右鍵點選「**結束**」後重新開啟，讓伺服器重新掃描 CLI 與登入憑證。
