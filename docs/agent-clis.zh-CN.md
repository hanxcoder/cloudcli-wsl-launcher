# 在 WSL 中部署 AI 编程 CLI（Claude Code、Cursor CLI、OpenCode、Codex）

[English](agent-clis.md) · [简体中文](agent-clis.zh-CN.md) · [繁體中文](agent-clis.zh-TW.md)

[CloudCLI](https://github.com/siteboon/claudecodeui) 本身是服务端与 Web UI 工作台（负责桌面/网页界面、文件浏览、Git 与会话管理），实际执行 AI 编程能力的后端来自你在 WSL 中安装并登录的各个 CLI 工具。

请将需要使用的 CLI 安装在 **CloudCLI 所使用的同一个 WSL 发行版** 中（即 Windows PowerShell 运行 `wsl -l -q` 输出的第一个发行版，或启动器中选定的发行版）。

---

## 前置准备

在 WSL 终端中确认已准备好 Node.js 22+ 与 `npm`（推荐使用 [nvm](https://github.com/nvm-sh/nvm) 管理）：

```bash
node --version
npm --version
```

> **提示**：如果你用的是启动器的「帮我配置并启动」，无需自己配置 Node.js。你可以直接在首次配置页勾选 **Claude Code**、**Cursor CLI** 或 **OpenCode**，或者随时右键右下角系统托盘图标选择「**安装 AI 编程工具**」在启动器内一键安装或更新（**Codex CLI** 已随 CloudCLI 附带，开箱即可登录）。下面的手动步骤适合自己管理 Node.js 的用户。

---

## 1. Claude Code（Anthropic）

在 WSL 中安装：

```bash
npm install -g @anthropic-ai/claude-code
```

验证并完成首次登录：

```bash
claude --version
claude
```

按终端提示完成 Anthropic 账号登录（或配置 `ANTHROPIC_API_KEY`），也可直接在 CloudCLI 的 **设置 → Agents** 页面完成登录与使用。

---

## 2. Cursor CLI

以普通 WSL 用户身份安装：

```bash
curl -fsSL https://cursor.com/install | bash
```

验证（`cursor-agent` 默认安装到 `~/.local/bin`）：

```bash
cursor-agent --version
```

之后可在 CloudCLI 的 **设置 → Agents** 中或 WSL 终端运行 `cursor-agent` 完成登录授权。

---

## 3. OpenCode

在 WSL 中安装（固定兼容 CloudCLI v1 协议的版本）：

```bash
npm install -g opencode-ai@1.19.6
```

验证：

```bash
opencode --version
```

---

## 4. OpenAI Codex CLI

CloudCLI 已内置 `@openai/codex`，且启动器会在未检测到独立版 `codex` 时于服务 `PATH` 末尾自动桥接内置版本，因此在 CloudCLI **设置 → Agents** 中开箱即可直接登录使用。

如果同时需要在 WSL 终端里直接运行独立版 `codex`，可执行：

```bash
npm install -g @openai/codex
codex --version
codex
```

按提示使用 ChatGPT 账号登录，或在 WSL 环境中配置 `OPENAI_API_KEY`。

---

## 常见问题排查

1. **确认装对了 WSL 发行版**：
   在 Windows PowerShell 运行 `wsl -l -q`，确保 CLI 安装并登录在 CloudCLI 所使用的发行版中。
2. **确认命令在 `PATH` 中可见**：
   ```bash
   command -v claude cursor-agent opencode codex
   ```
   请确保 `~/.local/bin` 在 `PATH` 中；如果使用 `nvm`、`fnm`、`volta`、`mise` 或 `asdf`，请确保安装了这些全局包的 Node 版本已设为默认版本。
3. **安装或登录后界面未立即识别**：
   在 CloudCLI 窗口中按 `F5` 刷新，或在右下角系统托盘右键点击 **退出** 后重新打开，让服务端重新扫描环境与登录凭据。
