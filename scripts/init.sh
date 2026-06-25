#!/usr/bin/env bash
# TGADFilterBot 初始化脚本
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_ROOT="$(dirname "$SCRIPT_DIR")"
SLN="$PROJECT_ROOT/src/TGADFilterBot.slnx"

echo "=== TGADFilterBot 初始化脚本 ==="
echo ""

# 1. 检查 .NET SDK
if ! command -v dotnet &> /dev/null; then
    echo "[ERROR] 未找到 dotnet CLI，请先安装 .NET 8 SDK"
    exit 1
fi

echo "[OK] dotnet: $(dotnet --version)"

# 2. 检查 Docker（可选）
if command -v docker &> /dev/null; then
    echo "[OK] docker: $(docker --version 2>/dev/null)"
else
    echo "[WARN] Docker 未安装，跳过 Docker 部署"
fi

# 3. 配置 Bot Token（.env 放在 docker/ 目录）
if [ ! -f "$PROJECT_ROOT/docker/.env" ]; then
    cp "$PROJECT_ROOT/docker/.env.example" "$PROJECT_ROOT/docker/.env"
    echo "[INFO] 已创建 docker/.env 文件，请编辑填入 BOT_TOKEN"
fi

# 4. 还原并编译（slnx 已移至 src/ 目录）
echo ""
echo "=== 还原 NuGet 包 ==="
dotnet restore "$SLN"

echo ""
echo "=== 编译项目 ==="
dotnet build "$SLN" -c Release --no-restore

echo ""
echo "=== 初始化完成 ==="
echo ""
echo "启动方式:"
echo "  Docker:    scripts/deploy.sh  （或 docker compose --env-file docker/.env -f docker/docker-compose.yml up -d）"
echo "  本地开发:  cd src/TGADFilterBot.Worker && dotnet run"
echo ""
echo "Web 管理后台:"
echo "  随 Worker 一起启动: http://localhost:5000"
