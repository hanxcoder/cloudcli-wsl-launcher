const assert = require("node:assert/strict");
const { agentInstallArgs } = require("../src/launcher-service.cjs");
const prefix = "/home/test user/.local/share/cloudcli-launcher/agents";
for (const [key, pkg] of [["claude", "@anthropic-ai/claude-code"], ["codex", "@openai/codex"], ["gemini", "@google/gemini-cli"]]) {
    assert.deepEqual(agentInstallArgs(key, prefix),
        ["install", "--global", "--no-audit", "--no-fund", "--prefix", prefix, pkg + "@latest"]);
}
assert.throws(() => agentInstallArgs("codex; echo invalid", prefix), /Unknown AI CLI/);

const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const execFile = require("node:util").promisify(require("node:child_process").execFile);

async function checkFirstRun() {
    const home = fs.mkdtempSync(path.join(os.tmpdir(), "agent's test "));
    try {
        const script = path.join(home, "launcher-service.cjs");
        fs.copyFileSync(require.resolve("../src/launcher-service.cjs"), script);
        // An isolated Node directory keeps the supervisor from finding the developer's real npm.
        const node = path.join(home, "node");
        fs.copyFileSync(process.execPath, node);
        fs.writeFileSync(path.join(home, "npm"), `#!/bin/sh
set -eu
for pkg do :; done
case "$pkg" in
    @openai/codex@latest) exit 42 ;;
    @google/gemini-cli@latest) key=gemini ;;
    *) exit 2 ;;
esac
mkdir -p "$6/bin"
printf '%s\\n' '#!/bin/sh' 'command -v node' > "$6/bin/$key"
chmod +x "$6/bin/$key"
`, { mode: 0o755 });
        fs.writeFileSync(path.join(home, "cloudcli"), `#!/bin/sh
[ "$1" = --version ] && exit 0
command -v gemini
`, { mode: 0o755 });
        const env = { ...process.env, HOME: home, PATH: "/usr/bin:/bin" };
        const { stdout } = await execFile(node, [script, "auto", "3001", "-", "codex", "gemini"], { env, timeout: 20000 });
        assert.deepEqual(stdout.trim().split("\n"), [
            "PROGRESS:checking_cli", "PROGRESS:verifying_cli", "PROGRESS:agent:codex:1:2",
            "PROGRESS:agent_failed:codex", "PROGRESS:agent:gemini:2:2", "PROGRESS:starting_server"
        ]);
        const agents = path.join(home, ".local/share/cloudcli-launcher/agents");
        assert.ok(fs.readFileSync(path.join(home, "logs/server.log"), "utf8").includes(path.join(agents, "bin/gemini")));
        assert.match(fs.readFileSync(path.join(home, "logs/ai-cli-install.log"), "utf8"), /codex install exited with 42/);
        const login = await execFile("/bin/sh", [".local/share/cloudcli-launcher/agents/login-gemini"], { cwd: home, env });
        assert.equal(login.stdout.trim(), node);
        const restart = await execFile(node, [script, "auto", "3001"], { env, timeout: 20000 });
        assert.doesNotMatch(restart.stdout, /PROGRESS:agent/);
    } finally {
        fs.rmSync(home, { recursive: true, force: true });
    }
}
checkFirstRun().catch(error => { console.error(error); process.exitCode = 1; });
