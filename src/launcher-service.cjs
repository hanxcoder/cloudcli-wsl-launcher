// WSL side of the launcher. The Windows process keeps stdin open while it owns the service.
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const { createRequire } = require("node:module");
const { spawn } = require("node:child_process");

const [mode, modeArg, hintCli, ...requestedAgents] = process.argv.slice(2);
const port = mode === "install-agent" ? undefined : modeArg;
const agentKey = mode === "install-agent" ? modeArg : undefined;
const root = __dirname;
const home = os.homedir();
const runtime = path.join(home, ".local", "share", "cloudcli-launcher");
const legacyRuntime = path.join(root, "data", "runtime", process.env.WSL_DISTRO_NAME || "default");
const agentPrefix = path.join(runtime, "agents");
const env = { ...process.env, PATH: path.dirname(process.execPath) + (process.env.PATH ? ":" + process.env.PATH : "") };
const localBin = path.join(home, ".local", "bin");
let log;
let child;
let stopping = false;
let stopSignal = "SIGTERM";

function stop() {
    stopping = true;
    if (child && child.pid) {
        try { process.kill(-child.pid, stopSignal); }
        catch (error) { if (error.code !== "ESRCH") throw error; }
    }
}
function isExecutable(file) {
    if (!file) return false;
    try { fs.accessSync(file, fs.constants.X_OK); return fs.statSync(file).isFile(); }
    catch { return false; }
}

function findExecutable(name, searchPath = env.PATH) {
    for (const dir of searchPath.split(":")) {
        if (!path.isAbsolute(dir)) continue;
        const file = path.join(dir, name);
        if (isExecutable(file)) return file;
    }
}

function findManagerCli() {
    const candidates = [
        path.join(home, ".volta", "bin", "cloudcli"),
        path.join(home, ".local", "share", "pnpm", "cloudcli"),
        path.join(home, ".asdf", "shims", "cloudcli"),
        path.join(home, ".local", "share", "mise", "shims", "cloudcli"),
        path.join(home, ".proto", "shims", "cloudcli"),
        path.join(home, ".proto", "bin", "cloudcli"),
        path.join(home, ".npm-global", "bin", "cloudcli"),
        path.join(home, ".nix-profile", "bin", "cloudcli"),
        "/home/linuxbrew/.linuxbrew/bin/cloudcli"
    ];
    for (const file of candidates) {
        if (isExecutable(file)) return file;
    }
}

async function run(file, args, cwd = home, environment = env, output = log, timeout = 0) {
    if (stopping) return 1;
    return new Promise((resolve, reject) => {
        stopSignal = timeout ? "SIGKILL" : "SIGTERM";
        child = spawn(file, args, { cwd, env: environment, detached: true, stdio: ["ignore", output, output] });
        const pid = child.pid;
        const timer = timeout && pid && setTimeout(() => {
            try { process.kill(-pid, "SIGKILL"); }
            catch (error) { if (error.code !== "ESRCH") reject(error); }
        }, timeout);
        let spawnError;
        child.once("error", error => { spawnError = error; });
        child.once("close", code => {
            clearTimeout(timer);
            child = undefined;
            if (spawnError) reject(spawnError);
            else resolve(code ?? 1);
        });
    });
}

function report(stage) {
    try { process.stdout.write("PROGRESS:" + stage + "\n"); }
    catch { /* Ignore closed stdout. */ }
}

function agentInstallArgs(key, prefix) {
    const packages = new Map([
        ["claude", "@anthropic-ai/claude-code@latest"],
        ["opencode", "opencode-ai@1.19.6"],
        ["codex", "@openai/codex@latest"]
    ]);
    if (!packages.has(key)) throw new Error("Unknown AI CLI");
    return ["install", "--global", "--no-audit", "--no-fund", "--prefix", prefix, packages.get(key)];
}

function shellQuote(value) {
    return "'" + value.replaceAll("'", `'"'"'`) + "'";
}

function exposeLocalCommand(key, target) {
    if (!isExecutable(target)) throw new Error("npm completed without installing " + target);
    fs.mkdirSync(localBin, { recursive: true });
    const wrapper = path.join(localBin, key);
    const temp = path.join(localBin, `.${key}.tmp.${process.pid}`);
    const script = "#!/bin/sh\nPATH=" + shellQuote(path.dirname(process.execPath)) + ":\"$PATH\"" + "\nexport PATH\nexec " + shellQuote(target) + ' "$@"\n';
    fs.writeFileSync(temp, script, { mode: 0o755 });
    try { fs.renameSync(temp, wrapper); }
    finally { fs.rmSync(temp, { force: true }); }
    return wrapper;
}

async function installAgent(key, output = log) {
    const deadline = Date.now() + 600000;
    const execute = (file, args, environment = env) => run(file, args, home, environment, output, Math.max(1, deadline - Date.now()));
    if (key === "cursor") {
        const binary = path.join(localBin, "cursor-agent");
        if (process.getuid() === 0) throw new Error("Install Cursor as a regular WSL user.");
        const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "cloudcli-cursor-"));
        try {
            const script = path.join(tmp, "install.sh");
            const download = await execute("curl", ["-fsSL", "https://cursor.com/install", "-o", script]);
            if (download) return download;
            const code = await execute("bash", [script]);
            if (code) return code;
        } finally {
            fs.rmSync(tmp, { recursive: true, force: true });
        }
        return execute(binary, ["--version"]);
    }
    const args = agentInstallArgs(key, agentPrefix);
    const npm = findExecutable("npm");
    if (!npm) throw new Error("npm not found on PATH");
    const code = await execute(npm, args, { ...env, npm_config_cache: path.join(runtime, "cache") });
    if (code) return code;
    const wrapper = exposeLocalCommand(key, path.join(agentPrefix, "bin", key));
    return execute(wrapper, ["--version"]);
}

function servicePath(cli) {
    const dirs = [path.join(agentPrefix, "bin"), ...env.PATH.split(":")];
    if (fs.statSync(localBin, { throwIfNoEntry: false })?.isDirectory() && !dirs.includes(localBin)) dirs.push(localBin);
    const searchPath = dirs.join(":");
    if (findExecutable("codex", searchPath)) return searchPath;
    // Resolve against the active CloudCLI entry point, including hoisted npm dependencies.
    try {
        const manifest = createRequire(fs.realpathSync(cli)).resolve("@openai/codex/package.json");
        const binary = path.join(path.dirname(manifest), "bin", "codex.js");
        if (!isExecutable(binary)) throw new Error("Missing " + binary);
        const dir = path.join(runtime, "bundled-bin");
        fs.mkdirSync(dir, { recursive: true });
        const link = path.join(dir, "codex");
        const temp = path.join(runtime, "codex-link-" + process.pid);
        fs.symlinkSync(binary, temp);
        try { fs.renameSync(temp, link); }
        finally { fs.rmSync(temp, { force: true }); }
        return searchPath + ":" + dir;
    } catch (error) {
        fs.writeSync(log, "Bundled Codex unavailable: " + error.message + "\n");
        return searchPath;
    }
}

async function main() {
    if (!["auto", "existing", "direct"].includes(mode) || !/^\d+$/.test(port) || +port < 1 || +port > 65535) return 1;
    if (mode === "direct") {
        if (requestedAgents.length || (hintCli && !path.isAbsolute(hintCli))) return 1;
        // Older caches omitted the path for launcher-managed installations.
        const cli = hintCli || path.join(runtime, "package", "bin", "cloudcli");
        env.PATH += ":" + path.dirname(cli);
        report("starting_server");
        return run(cli, ["start", "--port", port], home, { ...env, PATH: servicePath(cli) });
    }
    report("checking_cli");
    const managed = path.join(runtime, "package", "bin", "cloudcli");
    const legacyManaged = path.join(legacyRuntime, "package", "bin", "cloudcli");
    let cli = findExecutable("cloudcli");
    if (!cli && hintCli && path.isAbsolute(hintCli) && isExecutable(hintCli)) cli = hintCli;
    if (!cli) cli = findManagerCli();
    if (!cli && isExecutable(managed)) cli = managed;
    if (!cli && isExecutable(legacyManaged)) cli = legacyManaged;
    if (cli) {
        const cliDir = path.dirname(cli);
        if (!env.PATH.split(":").includes(cliDir)) env.PATH = env.PATH + ":" + cliDir;
    }
    let installedNow = false;
    if (!cli) {
        if (mode !== "auto") return 77;
        const npm = findExecutable("npm");
        if (!npm) return 80;
        report("installing_cli");
        const tmp = path.join(runtime, "tmp");
        fs.mkdirSync(tmp, { recursive: true });
        const stage = fs.mkdtempSync(path.join(tmp, "install-"));
        try {
            const code = await run(npm, ["install", "--global", "--no-audit", "--no-fund", "--prefix", stage, "@cloudcli-ai/cloudcli"],
                stage, { ...env, TMPDIR: tmp, npm_config_cache: path.join(runtime, "cache") });
            if (code || stopping) return 79;
            fs.accessSync(path.join(stage, "bin", "cloudcli"), fs.constants.X_OK);
            fs.rmSync(path.join(runtime, "package"), { recursive: true, force: true });
            fs.renameSync(stage, path.join(runtime, "package"));
        } finally {
            fs.rmSync(stage, { recursive: true, force: true });
        }
        cli = managed;
        installedNow = true;
    }
    if (installedNow || requestedAgents.length > 0) {
        report("verifying_cli");
        const version = await run(cli, ["--version"]);
        if (version || stopping) return 1;
    }
    if (mode === "auto") {
        for (const [index, key] of requestedAgents.entries()) {
            if (stopping) return 1;
            report("agent:" + key + ":" + (index + 1) + ":" + requestedAgents.length);
            let output;
            try {
                output = fs.openSync(path.join(root, "logs", "ai-cli-install.log"), "a");
                fs.writeSync(output, "\nInstalling " + key + "\n");
                const code = await installAgent(key, output);
                if (code) throw new Error(key + " install exited with " + code);
            } catch (error) {
                fs.writeSync(log, "AI CLI " + key + ": " + error + "\n");
                if (output !== undefined) fs.writeSync(output, String(error) + "\n");
                report("agent_failed:" + key);
            } finally {
                if (output !== undefined) fs.closeSync(output);
            }
        }
    }
    if (stopping) return 1;
    report("cli_path:" + cli);
    report("starting_server");
    const serviceEnv = { ...env, PATH: servicePath(cli) };
    return run(cli, ["start", "--port", port], home, serviceEnv);
}

module.exports = { agentInstallArgs };
if (require.main === module) {
    fs.mkdirSync(path.join(root, "logs"), { recursive: true });
    const installing = mode === "install-agent";
    log = fs.openSync(path.join(root, "logs", installing ? "ai-cli-install.log" : "server.log"), installing ? "a" : "w");
    process.stdin.on("end", stop);
    process.stdin.on("error", stop);
    process.on("SIGTERM", stop);
    process.stdin.resume();
    (installing ? installAgent(agentKey) : main()).then(code => {
        if (installing && code) fs.writeSync(log, agentKey + " install exited with " + code + "\n");
        process.exitCode = code;
    }).catch(error => {
        fs.writeSync(log, String(error) + "\n");
        process.exitCode = 1;
    }).finally(() => { process.stdin.destroy(); fs.closeSync(log); });
}
