const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const execFile = require("node:util").promisify(require("node:child_process").execFile);
const { agentInstallArgs } = require("../src/launcher-service.cjs");

const prefix = "/home/test user/.local/share/cloudcli-launcher/agents";
for (const [key, pkg] of [["claude", "@anthropic-ai/claude-code@latest"], ["codex", "@openai/codex@latest"], ["opencode", "opencode-ai@1.19.6"]]) {
    assert.deepEqual(agentInstallArgs(key, prefix), ["install", "--global", "--no-audit", "--no-fund", "--prefix", prefix, pkg]);
}
for (const key of ["gemini", "codex; echo invalid"]) assert.throws(() => agentInstallArgs(key, prefix), /Unknown AI CLI/);

function executable(file, body) {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, "#!/bin/sh\nset -eu\n" + body + "\n", { mode: 0o755 });
}

async function checkFirstRun() {
    const home = fs.mkdtempSync(path.join(os.tmpdir(), "agent's test "));
    try {
        const script = path.join(home, "launcher-service.cjs");
        fs.copyFileSync(require.resolve("../src/launcher-service.cjs"), script);
        const node = path.join(home, "node");
        fs.copyFileSync(process.execPath, node);
        const runtime = path.join(home, ".local/share/cloudcli-launcher");
        const agents = path.join(runtime, "agents");
        const localBin = path.join(home, ".local/bin");
        const pkg = path.join(home, "cloudcli-package");
        const bundled = path.join(pkg, "node_modules/@openai/codex");
        executable(path.join(bundled, "bin/codex.js"), 'echo "bundled $1"');
        fs.writeFileSync(path.join(bundled, "package.json"), '{"name":"@openai/codex"}');
        executable(path.join(pkg, "node_modules/.bin/private-tool"), "exit 0");
        executable(path.join(pkg, "cli"), `[ "$1" = --version ] && exit 0
command -v private-tool && exit 2
command -v cursor-agent
command -v opencode
codex login`);
        fs.symlinkSync(path.join(pkg, "cli"), path.join(home, "cloudcli"));
        executable(path.join(home, "npm"), `case "$7" in
    @openai/codex@latest) [ -f "$HOME/allow-codex" ] || exit 42; key=codex ;;
    @anthropic-ai/claude-code@latest) key=claude ;;
    opencode-ai@1.19.6) key=opencode ;;
    *) exit 2 ;;
esac
mkdir -p "$6/bin"
printf '%s\\n' '#!/bin/sh' 'test "$1" = --version || exit 3' 'echo "verified $0"' > "$6/bin/$key"
chmod +x "$6/bin/$key"`);
        executable(path.join(home, "curl"), `[ "$#" = 4 ] && [ "$1" = -fsSL ] && [ "$2" = https://cursor.com/install ] && [ "$3" = -o ] || exit 3
if [ -e "$HOME/cancel-download" ]; then
    echo "$4" > "$HOME/active-download"
    exec /bin/sleep 30
fi
echo download >> "$HOME/downloads"
cat > "$4" <<'INSTALL'
set -eu
test -n "$BASH_VERSION"
mkdir -p "$HOME/.local/bin"
printf '%s\\n' '#!/bin/sh' 'test "$1" = --version || exit 3' 'echo verified-cursor' > "$HOME/.local/bin/cursor-agent"
chmod +x "$HOME/.local/bin/cursor-agent"
INSTALL`);
        const systemBin = path.join(home, "system-bin");
        fs.mkdirSync(systemBin);
        executable(path.join(systemBin, "node"), "echo wrong-node >&2; exit 99");
        for (const name of ["bash", "mkdir", "chmod", "cat"])
            fs.symlinkSync("/bin/" + name, path.join(systemBin, name));
        const env = { ...process.env, HOME: home, PATH: systemBin };
        const launch = (...args) => execFile(node, [script, ...args], { env, timeout: 20000 });
        const cursor = path.join(localBin, "cursor-agent");
        if (process.getuid() === 0) {
            await assert.rejects(launch("install-agent", "cursor"));
            executable(cursor, 'echo verified-cursor');
        } else {
            fs.writeFileSync(path.join(home, "cancel-download"), "");
            const install = launch("install-agent", "cursor");
            const cancelled = assert.rejects(install);
            const marker = path.join(home, "active-download");
            try {
                for (let i = 0; i < 100 && !fs.existsSync(marker); i++)
                    await new Promise(resolve => setTimeout(resolve, 30));
                assert.ok(fs.existsSync(marker), "Cursor download started");
            } finally {
                install.child.stdin.end();
                await cancelled;
            }
            const download = fs.readFileSync(marker, "utf8").trim();
            assert.ok(!fs.existsSync(path.dirname(download)), "cancelled download cleaned up");
            fs.unlinkSync(path.join(home, "cancel-download"));
        }
        const { stdout } = await launch("auto", "3001", "-", "claude", "codex", "opencode", "cursor");
        assert.deepEqual(stdout.trim().split("\n"), [
            "PROGRESS:checking_cli", "PROGRESS:verifying_cli", "PROGRESS:agent:claude:1:4",
            "PROGRESS:agent:codex:2:4", "PROGRESS:agent_failed:codex", "PROGRESS:agent:opencode:3:4",
            "PROGRESS:agent:cursor:4:4", "PROGRESS:cli_path:" + path.join(home, "cloudcli"), "PROGRESS:starting_server"
        ]);
        const readLog = name => fs.readFileSync(path.join(home, "logs", name), "utf8");
        const installLog = readLog("ai-cli-install.log");
        assert.match(installLog, /codex install exited with 42/);
        for (const key of ["claude", "opencode"]) assert.ok(installLog.includes("verified " + path.join(agents, "bin", key)));
        assert.match(installLog, /verified-cursor/);
        assert.ok(!fs.readdirSync(agents).some(name => name.startsWith("login-")));
        assert.ok(readLog("server.log").includes(cursor));
        assert.match(readLog("server.log"), /bundled login/);
        assert.deepEqual(fs.readdirSync(path.join(runtime, "bundled-bin")), ["codex"]);
        await launch("install-agent", "cursor");
        if (process.getuid() !== 0) assert.equal(fs.readFileSync(path.join(home, "downloads"), "utf8"), "download\ndownload\n");
        for (const key of ["claude", "opencode"]) {
            fs.writeFileSync(path.join(agents, "bin", key), '#!/usr/bin/env node\nconsole.log("verified " + process.argv[1]);\n');
            const localRun = await execFile(path.join(localBin, key), ["--version"], { env });
            assert.ok(localRun.stdout.includes("verified " + path.join(agents, "bin", key)));
        }
        await assert.rejects(launch("install-agent", "gemini"));
        executable(path.join(home, "codex"), 'echo "user $1"');
        const restart = await launch("auto", "3001");
        assert.doesNotMatch(restart.stdout, /PROGRESS:verifying_cli/);
        assert.doesNotMatch(restart.stdout, /PROGRESS:agent/);
        assert.match(readLog("server.log"), /user login/);
        fs.writeFileSync(path.join(home, "allow-codex"), "");
        await launch("install-agent", "codex");
        const codexRun = await execFile(path.join(localBin, "codex"), ["--version"], { env });
        assert.ok(codexRun.stdout.includes("verified " + path.join(agents, "bin/codex")));
        assert.ok(readLog("ai-cli-install.log").includes("verified " + path.join(agents, "bin/codex")));
        assert.ok(!fs.readdirSync(agents).some(name => name.startsWith("login-")));
        for (const args of [["invalid", "3001"], ["existing", "0"], ["auto", "65536"], ["auto", "abc"]])
            await assert.rejects(launch(...args), { code: 1 });
        const directCli = path.join(home, "saved cli");
        executable(directCli, '[ "$1" = start ] && [ "$2" = --port ] && [ "$3" = 3001 ]');
        executable(path.join(home, "cloudcli"), 'echo unexpected-discovery >&2; exit 91');
        executable(path.join(home, "npm"), 'echo unexpected-install >&2; exit 92');
        const direct = await launch("direct", "3001", directCli);
        assert.equal(direct.stdout.trim(), "PROGRESS:starting_server");
        await assert.rejects(launch("direct", "3001", path.join(home, "missing-cli")), { code: 1 });
        await assert.rejects(launch("direct", "3001", "relative-cli"), { code: 1 });
        const managedCli = path.join(runtime, "package/bin/cloudcli");
        executable(managedCli, '[ "$1" = start ]');
        assert.equal((await launch("direct", "3001")).stdout.trim(), "PROGRESS:starting_server");
        fs.unlinkSync(managedCli);
        fs.unlinkSync(path.join(home, "cloudcli"));
        fs.unlinkSync(path.join(home, "npm"));
        // Neither directories nor non-executable managed entries are usable CLIs.
        fs.mkdirSync(path.join(runtime, "package/bin/cloudcli"), { recursive: true });
        const legacy = path.join(home, "data/runtime", env.WSL_DISTRO_NAME || "default", "package/bin/cloudcli");
        fs.mkdirSync(path.dirname(legacy), { recursive: true });
        fs.writeFileSync(legacy, "not executable");
        await assert.rejects(launch("existing", "3001"), { code: 77 });
        await assert.rejects(launch("auto", "3001"), { code: 80 });
        const noPath = { ...env };
        delete noPath.PATH;
        await assert.rejects(execFile(node, [script, "auto", "3001"], { env: noPath, timeout: 20000 }), { code: 80 });

    } finally {
        fs.rmSync(home, { recursive: true, force: true });
    }
}
async function checkLinuxDiscovery() {
    const script = fs.readFileSync(require.resolve("../src/find-node.sh"), "utf8");
    const home = fs.mkdtempSync(path.join(os.tmpdir(), "discovery's test "));
    try {
        const bin = path.join(home, "bin");
        fs.mkdirSync(bin);
        for (const name of ["timeout", "sort", "sed", "head"])
            fs.symlinkSync("/usr/bin/" + name, path.join(bin, name));
        const env = { ...process.env, HOME: home, PATH: bin, SHELL: "/missing-shell" };
        const discover = async (mode, input = script) => {
            const result = execFile("/bin/sh", ["-s", "--", mode], { env, cwd: home, timeout: 25000 });
            result.child.stdin.end(input.replaceAll("\r", ""));
            return (await result).stdout.trim();
        };
        assert.equal(await discover("existing"), "");
        executable(path.join(bin, "node"), "echo v18.0.0");
        assert.equal(await discover("existing"), "");
        const nvm = path.join(home, ".nvm/versions/node/v22.9.0/bin/node");
        executable(nvm, "echo v22.9.0");
        executable(path.join(path.dirname(nvm), "cloudcli"), "exit 0");
        assert.equal(await discover("existing"), "NODE=" + nvm + "\nCLI=" + path.join(path.dirname(nvm), "cloudcli"));
        const managed = path.join(home, ".local/share/cloudcli-launcher/node/bin/node");
        executable(managed, "echo v22.10.0");
        assert.equal(await discover("managed"), "NODE=" + managed);
        fs.unlinkSync(managed);
        assert.ok((await discover("managed")).includes("NODE=" + nvm));
        fs.unlinkSync(path.join(path.dirname(nvm), "cloudcli"));
        const shell = path.join(home, "login-shell");
        executable(shell, 'echo invoked > "$HOME/shell-invoked"; exit 1');
        env.SHELL = shell;
        for (const rel of [".volta/bin", ".local/share/pnpm", ".asdf/shims", ".local/share/mise/shims", ".proto/shims", ".proto/bin", ".npm-global/bin", ".nix-profile/bin"]) {
            const shim = path.join(home, rel, "cloudcli");
            executable(shim, "exit 0");
            const expected = "NODE=" + nvm + "\nCLI=" + shim;
            assert.equal(await discover("existing"), expected);
            assert.equal(await discover("existing", script.replaceAll("\n", "\r\n")), expected);
            assert.ok(!fs.existsSync(path.join(home, "shell-invoked")));
            fs.unlinkSync(shim);
        }
    } finally { fs.rmSync(home, { recursive: true, force: true }); }
}
Promise.all([checkFirstRun(), checkLinuxDiscovery()]).catch(error => { console.error(error); process.exitCode = 1; });
