#!/usr/bin/env bash
set -euo pipefail
umask 077

image=${1:-}
actor=${2:-}
if [[ ! $image =~ ^ghcr\.io/leducanh352006/quanlykho-thong-minh@sha256:[a-f0-9]{64}$ ||
      ! $actor =~ ^[a-zA-Z0-9-]{1,39}$ ]]; then
    echo "Yêu cầu triển khai không hợp lệ." >&2
    exit 1
fi
export DOCKER_CONFIG
DOCKER_CONFIG=$(mktemp -d /run/swms-registry.XXXXXX)
cleanup() {
    docker logout ghcr.io >/dev/null 2>&1 || true
    if [[ -f "$DOCKER_CONFIG/config.json" ]]; then unlink "$DOCKER_CONFIG/config.json"; fi
    rmdir "$DOCKER_CONFIG"
}
trap cleanup EXIT
docker login ghcr.io --username "$actor" --password-stdin
/opt/swms/deploy.sh "$image"
