# 在 WSL 中部署 AI 编程 CLI（Claude Code、Cursor CLI、OpenCode、Codex）

[English](agent-clis.md) · [简体中文](agent-clis.zh-CN.md) · [繁體中文](agent-clis.zh-TW.md)

[CloudCLI](https://github.com/siteboon/claudecodeui) 本身只是前端工作台和服务端外壳（负责界面、文件浏览、Git 视图与会话管理），真正干活的 AI 编码能力来自你在 WSL 里安装并登录的各个 CLI 工具。

请把要用的 CLI 装在 **CloudCLI 所在的同一个 WSL 发行版** 里（也就是在 Windows PowerShell 运行 `wsl -l -q` 排在第一位的发行版，或者你在启动器里手动选定的那一个）。

---

## 前置条件

先在 WSL 终端里确认已有 Node.js 22+ 和 `npm`（推荐使用 [nvm](https://github.com/nvm-sh/nvm) 管理版本）：

```bash
node --version
npm --version
```

> **提示**：如果你用的是启动器的“帮我配置并启动”，不需要自己折腾 Node.js。首次引导页里就可以直接勾装 **Claude Code**、**Cursor CLI** 或 **OpenCode**；装好之后也可以随时右键右下角系统托盘图标，点“**安装 AI 编程工具**”在启动器里安装或升级（**Codex CLI** 已随 CloudCLI 附带，进界面就能直接登录）。下面这些命令行步骤主要是给习惯自己管 Node.js 环境的用户参考的。

---

## 1. Claude Code（Anthropic）

在 WSL 中全局安装：

```bash
npm install -g @anthropic-ai/claude-code
```

检查版本并完成登录：

```bash
claude --version
claude
```

按终端提示登录 Anthropic 账号（或提前配好 `ANTHROPIC_API_KEY`），之后在 CloudCLI 的 **设置 → Agents** 页面也能直接管理和使用。

---

## 2. Cursor CLI

用普通 WSL 用户身份执行安装脚本：

```bash
curl -fsSL https://cursor.com/install | bash
```

确认安装结果（`cursor-agent` 默认装在 `~/.local/bin` 下）：

```bash
cursor-agent --version
```

既可以在 CloudCLI 的 **设置 → Agents** 页面里扫码/链接登录，也可以直接在 WSL 终端运行一次 `cursor-agent` 完成授权。

---

## 3. OpenCode

在 WSL 中安装（为兼容 CloudCLI 的 v1 协议，这里固定安装 `1.19.6`）：

```bash
npm install -g opencode-ai@1.19.6
```

检查版本：

```bash
opencode --version
```

---

## 4. OpenAI Codex CLI

CloudCLI 本身已经内置了 `@openai/codex`。如果系统里没有另外安装独立版 `codex`，启动器会自动把内置版本加到服务 `PATH` 末尾，因此在 CloudCLI 的 **设置 → Agents** 里装好就能直接登录使用。

如果平时也想在 WSL 终端里直接敲 `codex` 命令，可以单独装一份：

```bash
npm install -g @openai/codex
codex --version
codex
```

按提示登录 ChatGPT 账号，或在 WSL 环境变量中设置 `OPENAI_API_KEY`。

---

## 常见排查

1. **确认没装错 WSL 发行版**：
   在 Windows PowerShell 运行 `wsl -l -q`，确保 CLI 是装在 CloudCLI 实际使用的那个发行版里。
2. **确认命令在 `PATH` 里能找到**：
   ```bash
   command -v claude cursor-agent opencode codex
   ```
   确认 `~/.local/bin` 已经加入 `PATH`；如果你用 `nvm`、`fnm`、`volta`、`mise` 或 `asdf`，要保证装了这些全局包的 Node 版本已经设为默认版本。
3. **装完或登录后界面还没识别出来**：
   在 CloudCLI 窗口按 `F5` 刷新一下，或者在右下角托盘图标右键点“**退出**”再重新打开，让服务端重新扫描工具和登录状态。
