# Discovery runs entirely in Linux; stdout contains only the selected paths.
valid_node() {
    [ -f "$1" ] && [ -x "$1" ] || return 1
    v=$(timeout 2 "$1" --version 2>/dev/null) || return 1
    v=${v#v}; major=${v%%.*}
    case "$major" in ''|*[!0-9]*) return 1;; esac
    [ "$major" -ge 22 ]
}
select_node() {
    valid_node "$1" || return 1
    printf 'NODE=%s\n' "$1"
    sibling=${1%/*}/cloudcli
    if [ -x "$sibling" ] && [ -f "$sibling" ]; then printf 'CLI=%s\n' "$sibling"; fi
    return 0
}
managed="$HOME/.local/share/cloudcli-launcher/node/bin/node"
if [ "$1" = managed ] && select_node "$managed"; then exit 0; fi
n=$(command -v node 2>/dev/null || true)
if valid_node "$n"; then
    c=$(command -v cloudcli 2>/dev/null || true)
    if [ -f "$c" ] && [ -x "$c" ]; then printf 'NODE=%s\nCLI=%s\n' "$n" "$c"; exit 0; fi
    fallback=$n
else fallback=; fi
# Version sort preserves newest-first selection without crossing the WSL filesystem boundary.
candidates=$(printf '%s\n' \
    "$HOME"/.nvm/versions/node/*/bin/node \
    "$HOME"/.local/share/fnm/node-versions/*/installation/bin/node \
    "$HOME"/.fnm/node-versions/*/installation/bin/node \
    "$HOME"/.volta/tools/image/node/*/bin/node \
    "$HOME"/.asdf/installs/nodejs/*/bin/node \
    "$HOME"/.local/share/mise/installs/node/*/bin/node \
    "$HOME"/.nodenv/versions/*/bin/node \
    "$HOME"/.local/share/pnpm/nodejs/*/bin/node \
    "$HOME"/.proto/tools/node/*/bin/node \
    /usr/local/n/versions/node/*/bin/node \
    /home/linuxbrew/.linuxbrew/bin/node "$HOME/.nix-profile/bin/node" | sort -Vr)
while IFS= read -r n; do
    [ -f "${n%/*}/cloudcli" ] && [ -x "${n%/*}/cloudcli" ] || continue
    if select_node "$n"; then exit 0; fi
done <<EOF
$candidates
EOF
if [ -z "$fallback" ]; then
    while IFS= read -r n; do
        if valid_node "$n"; then fallback=$n; break; fi
    done <<EOF
$candidates
EOF
fi
# Check global CLI shims before invoking interactive shell startup files.
if [ -n "$fallback" ]; then
    for c in "$HOME/.volta/bin/cloudcli" "$HOME/.local/share/pnpm/cloudcli" \
        "$HOME/.asdf/shims/cloudcli" "$HOME/.local/share/mise/shims/cloudcli" \
        "$HOME/.proto/shims/cloudcli" "$HOME/.proto/bin/cloudcli" \
        "$HOME/.npm-global/bin/cloudcli" "$HOME/.nix-profile/bin/cloudcli" \
        /home/linuxbrew/.linuxbrew/bin/cloudcli; do
        if [ -f "$c" ] && [ -x "$c" ]; then
            printf 'NODE=%s\nCLI=%s\n' "$fallback" "$c"; exit 0
        fi
    done
fi
# Custom shell configuration gets one bounded attempt; ignore startup chatter.
s=${SHELL:-/bin/bash}
if [ -x "$s" ]; then
    found=$(timeout 6 "$s" -lic 'printf "CCLI_NODE=%s\nCCLI_CLI=%s\n" "$(command -v node)" "$(command -v cloudcli)"' </dev/null 2>/dev/null || true)
    n=$(printf '%s\n' "$found" | sed -n 's/^CCLI_NODE=//p' | head -n 1)
    c=$(printf '%s\n' "$found" | sed -n 's/^CCLI_CLI=//p' | head -n 1)
    if valid_node "$n"; then fallback=$n; fi
    if [ -n "$fallback" ] && [ -f "$c" ] && [ -x "$c" ]; then
        printf 'NODE=%s\nCLI=%s\n' "$fallback" "$c"; exit 0
    fi
fi
if [ -n "$fallback" ]; then printf 'NODE=%s\n' "$fallback"; exit 0; fi
if select_node "$managed"; then exit 0; fi
select_node "$PWD/data/runtime/${WSL_DISTRO_NAME:-default}/node/bin/node" || true
