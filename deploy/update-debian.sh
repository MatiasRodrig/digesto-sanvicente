#!/usr/bin/env bash
set -euo pipefail

# Actualización rápida tras hacer cambios en el repositorio
# Uso: sudo bash deploy/update-debian.sh

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
SERVICE_USER="digesto"
SERVICE_NAME="digesto-api"
DOTNET_BIN="$(command -v dotnet)"

if [[ $EUID -ne 0 ]]; then
  echo "ERROR: Ejecutá este script como root (ej: sudo bash deploy/update-debian.sh)."
  exit 1
fi

echo "[1/5] Descargando últimos cambios de Git y Git LFS..."
(
  cd "$APP_DIR"
  git pull --ff-only
  if command -v git-lfs >/dev/null 2>&1; then
    git lfs pull
  fi
)

echo "[2/5] Publicando API (.NET 10 Release)..."
"$DOTNET_BIN" publish "$APP_DIR/backend/DigestoSanVicente.Api/DigestoSanVicente.Api.csproj" \
  -c Release \
  -o "$APP_DIR/publish/api" \
  --nologo

echo "[3/5] Compilando Frontend (React + Vite)..."
(
  cd "$APP_DIR/frontend"
  npm ci
  npm run build
)

echo "[4/5] Ajustando permisos y reiniciando servicio..."
chown -R "$SERVICE_USER:$SERVICE_USER" "$APP_DIR/publish" "$APP_DIR/frontend/dist" "$APP_DIR/uploads"
chmod 600 "$APP_DIR/.env"
chmod -R a+rX "$APP_DIR/frontend/dist"

systemctl restart "$SERVICE_NAME"
systemctl reload nginx

echo "[5/5] Verificando salud..."
sleep 2
curl -fsS http://127.0.0.1:6106/api/health && echo ""
curl -fsS http://127.0.0.1:6107/api/health && echo ""
echo "Actualización finalizada correctamente."
