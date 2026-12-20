#!/usr/bin/env bash
# Prepare the fixed inputs in a private directory. No proof tool runs here.
set -euo pipefail
export LC_ALL=C
umask 077
here=$(cd -- "$(dirname -- "$0")" && pwd)
if [[ $(uname -sm) != "Linux x86_64" || $# -gt 1 ]]; then
    echo "Use Linux x64 and bash scripts/prepare-proof.sh [directory]" >&2
    exit 2
fi
root=${1:-"$here/../proof-data"}
mkdir -p -- "$root"
cd -- "$root"
mit='https://math.mit.edu/~drew/openai-bsd/exports'
lean='https://releases.lean-lang.org/lean4/v4.37.0-rc2/lean-4.37.0-rc2-linux.tar.zst'
scratch=$(mktemp -d .prepare.XXXXXXXX)
trap 'rm -rf -- "$scratch"' EXIT

verify() {
    local digest
    digest=$(awk -v name="$1" '$2 == name {print $1}' "$here/SHA256SUMS")
    [[ "$digest" =~ ^[0-9a-f]{64}$ && -f "$2" && ! -L "$2" ]] || {
        echo "Missing digest or unsafe file $2" >&2
        exit 1
    }
    printf '%s  %s\n' "$digest" "$2" | sha256sum --check -
}

fetch() {
    local name=$1 url=$2
    if [[ -e "$name" ]]; then
        verify "$name" "$name"
        return
    fi
    [[ ! -L "$name" && ! -L "$name.part" ]] || exit 1
    curl --proto '=https' --proto-redir '=https' --fail --location --show-error \
        --retry 3 --continue-at - --output "$name.part" "$url"
    verify "$name" "$name.part"
    mv -- "$name.part" "$name"
}

if [[ ! -e con-leche || ! -e con-ron ]]; then
    fetch lean-bin.tar.zst "$lean"
    tar --zstd -xf lean-bin.tar.zst -C "$scratch" --strip-components=2 \
        lean-4.37.0-rc2-linux/bin/con-leche lean-4.37.0-rc2-linux/bin/con-ron
fi
for tool in con-leche con-ron; do
    if [[ ! -e "$tool" ]]; then
        [[ ! -L "$tool" ]] || exit 1
        verify "$tool" "$scratch/$tool"
        chmod 700 "$scratch/$tool"
        mv -- "$scratch/$tool" "$tool"
    else
        verify "$tool" "$tool"
    fi
    [[ -x "$tool" ]] || { echo "Missing execute permission on $tool" >&2; exit 1; }
done
for name in BSD-challenge.ndjson BSD-solution.ndjson; do
    if [[ -e "$name" ]]; then
        verify "$name" "$name"
    else
        [[ ! -L "$name" ]] || exit 1
        fetch "$name.zst" "$mit/$name.zst"
        zstd -qd "$name.zst" -o "$scratch/$name"
        verify "$name" "$scratch/$name"
        mv -- "$scratch/$name" "$name"
    fi
done
echo "Inputs ready in $PWD"
