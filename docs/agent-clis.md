# Deploying AI Coding CLIs in WSL (Claude Code, Cursor CLI, OpenCode, Codex)

[English](agent-clis.md) · [简体中文](agent-clis.zh-CN.md) · [繁體中文](agent-clis.zh-TW.md)

[CloudCLI](https://github.com/siteboon/claudecodeui) provides the desktop/web workspace, file browser, Git view, and session manager, while the AI coding agents are powered by the CLI tools installed inside your WSL distribution.

Install the CLI(s) you want to use inside **the same WSL distribution** that CloudCLI runs in (the first distribution returned by `wsl -l -q` in Windows PowerShell, or the distribution selected in the launcher).

---

## Prerequisites

Make sure Node.js 22+ and `npm` are available on your WSL shell `PATH` (for example via [nvm](https://github.com/nvm-sh/nvm)):

```bash
node --version
npm --version
```

> **Note**: If you used the launcher's **Set it up for me** option, you do not need to manage Node.js yourself. You can check **Claude Code**, **Cursor CLI**, or **OpenCode** during first-run setup, or right-click the system tray icon at any time and choose **Install AI coding CLIs** to install or update them inside the launcher (**Codex CLI** is bundled with CloudCLI for immediate login). The manual steps below are for users who manage Node.js themselves.

---

## 1. Claude Code (Anthropic)

Install in WSL:

```bash
npm install -g @anthropic-ai/claude-code
```

Verify and sign in:

```bash
claude --version
claude
```

Follow the interactive prompt to sign in with your Anthropic account (or configure your `ANTHROPIC_API_KEY`). Once signed in, you can also sign in or use Claude Code directly inside CloudCLI (**Settings → Agents**).

---

## 2. Cursor CLI

Install in WSL as your regular user:

```bash
curl -fsSL https://cursor.com/install | bash
```

Verify (`cursor-agent` installs under `~/.local/bin`):

```bash
cursor-agent --version
```

Sign in inside CloudCLI (**Settings → Agents**) or run `cursor-agent` in WSL to authenticate.

---

## 3. OpenCode

Install in WSL (pinned to the v1 protocol version compatible with CloudCLI):

```bash
npm install -g opencode-ai@1.19.6
```

Verify:

```bash
opencode --version
```

---

## 4. OpenAI Codex CLI

CloudCLI bundles `@openai/codex` and the launcher bridges it at the end of the service `PATH`, so **Codex CLI** works in CloudCLI **Settings → Agents** out of the box without a separate install.

If you also want a standalone `codex` command in your WSL terminal, install it in WSL:

```bash
npm install -g @openai/codex
codex --version
codex
```

Sign in with your ChatGPT account or configure `OPENAI_API_KEY` in your WSL environment.

---

## Verification & Troubleshooting

1. **Check the target WSL distribution**:
   Run `wsl -l -q` in Windows PowerShell. Make sure you installed and signed in to your CLIs inside the distribution CloudCLI uses.
2. **Confirm executables are on `PATH`**:
   ```bash
   command -v claude cursor-agent opencode codex
   ```
   Ensure `~/.local/bin` is on `PATH`. If you use `nvm`, `fnm`, `volta`, `mise`, or `asdf`, make sure the active Node version containing these global packages is your default version.
3. **Refresh CloudCLI after installing or signing in**:
   Press `F5` inside the CloudCLI window, or right-click the system tray icon, choose **Exit**, and reopen CloudCLI so the server picks up newly installed CLIs and credentials.
