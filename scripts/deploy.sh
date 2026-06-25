#!/usr/bin/env bash
# TGADFilterBot Docker 部署脚本
#
# 工作方式：
#   - Docker 文件位于 docker/ 子目录，build context 为仓库根（见 docker/docker-compose.yml）。
#   - .dockerignore 必须位于 build context 根（即仓库根）才生效；平时不放在根目录以保持整洁，
#     由本脚本在构建前从 docker/.dockerignore 临时拷贝到仓库根，构建后自动清理。
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_ROOT="$(dirname "$SCRIPT_DIR")"
COMPOSE_FILE="$PROJECT_ROOT/docker/docker-compose.yml"
ENV_FILE="$PROJECT_ROOT/docker/.env"

cd "$PROJECT_ROOT"

# 1. 检查 .env（compose 需要 BOT_TOKEN）
if [ ! -f "$ENV_FILE" ]; then
    echo "[ERROR] docker/.env 文件不存在！请先运行 scripts/init.sh 或从 docker/.env.example 复制创建。"
    exit 1
fi

# 2. 临时把 .dockerignore 放到 build context 根，构建后清理
trap 'rm -f "$PROJECT_ROOT/.dockerignore"' EXIT
cp "$PROJECT_ROOT/docker/.dockerignore" "$PROJECT_ROOT/.dockerignore"

echo "=== 构建并启动 TGADFilterBot ==="
docker compose --env-file "$ENV_FILE" -f "$COMPOSE_FILE" build --pull
docker compose --env-file "$ENV_FILE" -f "$COMPOSE_FILE" up -d

echo ""
echo "服务状态："
docker compose -f "$COMPOSE_FILE" ps

echo ""
echo "查看日志:"
echo "  docker compose -f $COMPOSE_FILE logs -f bot"
