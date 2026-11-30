# Deploying AI Coding CLIs in WSL (Claude Code, Cursor CLI, OpenCode, Codex)

[English](agent-clis.md) · [简体中文](agent-clis.zh-CN.md) · [繁體中文](agent-clis.zh-TW.md)

[CloudCLI](https://github.com/siteboon/claudecodeui) provides the desktop/web workspace, file browser, Git view, and session manager, while the AI coding agents are powered by CLI tools installed inside your WSL distribution.

Make sure to install the CLIs in **the same WSL distribution** that CloudCLI runs in (either the default distribution shown first by `wsl -l -q` in PowerShell, or the distribution selected in the launcher).

---

## Prerequisites

Confirm Node.js 22+ and `npm` are available on your WSL shell `PATH` (for example via [nvm](https://github.com/nvm-sh/nvm)):

```bash
node --version
npm --version
```

> **Note**: If you used **Set it up for me**, you don't need to configure Node.js yourself. Select **Claude Code**, **Cursor CLI**, or **OpenCode** during first-run setup, or right-click the system tray icon anytime and choose **Install AI coding CLIs** to install or update them inside the launcher (**Codex CLI** is bundled with CloudCLI and ready to sign in right away). The manual steps below are for users who manage Node.js themselves.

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

Follow the prompt to sign in with your Anthropic account (or set `ANTHROPIC_API_KEY`). You can also manage login and sessions directly inside CloudCLI under **Settings → Agents**.

---

## 2. Cursor CLI

Install as your regular WSL user:

```bash
curl -fsSL https://cursor.com/install | bash
```

Verify (`cursor-agent` installs under `~/.local/bin`):

```bash
cursor-agent --version
```

Sign in inside CloudCLI (**Settings → Agents**), or run `cursor-agent` once in WSL to authenticate.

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

CloudCLI bundles `@openai/codex`, and the launcher adds it as a fallback on the service `PATH`, so **Codex CLI** works in CloudCLI (**Settings → Agents**) out of the box without a separate install.

If you also want a standalone `codex` command in your WSL shell, install it directly:

```bash
npm install -g @openai/codex
codex --version
codex
```

Sign in with your ChatGPT account or set `OPENAI_API_KEY` in your WSL environment.

---

## Verification & Troubleshooting

1. **Check the target WSL distribution**:
   Run `wsl -l -q` in Windows PowerShell and confirm the CLIs were installed in the distribution CloudCLI is using.
2. **Confirm executables are on `PATH`**:
   ```bash
   command -v claude cursor-agent opencode codex
   ```
   Make sure `~/.local/bin` is on `PATH`. If you use `nvm`, `fnm`, `volta`, `mise`, or `asdf`, ensure the Node version with these global packages is set as your default.
3. **Refresh CloudCLI after installing or signing in**:
   Press `F5` inside the CloudCLI window, or right-click the system tray icon, choose **Exit**, and reopen CloudCLI so it picks up newly installed tools and credentials.
