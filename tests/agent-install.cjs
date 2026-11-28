const assert = require("node:assert/strict");
const { agentInstallArgs } = require("../src/launcher-service.cjs");
const prefix = "/home/test user/.local/share/cloudcli-launcher/agents";
for (const [key, pkg] of [["claude", "@anthropic-ai/claude-code"], ["codex", "@openai/codex"], ["gemini", "@google/gemini-cli"]]) {
    assert.deepEqual(agentInstallArgs(key, prefix),
        ["install", "--global", "--no-audit", "--no-fund", "--prefix", prefix, pkg + "@latest"]);
}
assert.throws(() => agentInstallArgs("codex; echo invalid", prefix), /Unknown AI CLI/);
