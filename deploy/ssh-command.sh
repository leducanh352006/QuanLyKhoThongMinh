#!/usr/bin/env bash
set -euo pipefail

read -r command image actor extra <<< "${SSH_ORIGINAL_COMMAND:-}"
if [[ $command != deploy || -n $extra ||
      ! $image =~ ^ghcr\.io/leducanh352006/quanlykho-thong-minh@sha256:[a-f0-9]{64}$ ||
      ! $actor =~ ^[a-zA-Z0-9-]{1,39}$ ]]; then
    echo "Yêu cầu triển khai không hợp lệ." >&2
    exit 1
fi
exec sudo -n /opt/swms/registry-deploy.sh "$image" "$actor"
