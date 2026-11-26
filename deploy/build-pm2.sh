#!/usr/bin/env bash
set -euo pipefail

# Compila API (.NET 10) + Frontend (Vite) y levanta/reinicia ambos procesos en PM2
# Uso: bash deploy/build-pm2.sh

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"

cd "$APP_DIR"

if [[ ! -f "$APP_DIR/.env" ]]; then
  echo "ERROR: Falta $APP_DIR/.env. Copialo desde tu PC o crealo desde .env.example antes de iniciar."
  exit 1
fi

echo "[1/3] Publicando Backend API (.NET 10 Release)..."
dotnet publish backend/DigestoSanVicente.Api/DigestoSanVicente.Api.csproj \
  -c Release \
  -o publish/api \
  --nologo

echo "[2/3] Compilando Frontend (React + Vite)..."
(
  cd frontend
  npm ci
  npm run build
)

echo "[3/3] Iniciando / recargando procesos en PM2..."
pm2 startOrReload ecosystem.config.cjs --update-env
pm2 save

echo ""
echo "Esperando a que la API y la Web respondan..."
for i in $(seq 1 30); do
  if curl -fsS http://127.0.0.1:6106/api/health >/dev/null 2>&1 && curl -fsS http://127.0.0.1:6107/api/health >/dev/null 2>&1; then
    break
  fi
  sleep 2
done

echo "API (:6106): $(curl -fsS http://127.0.0.1:6106/api/health || echo 'SIN RESPUESTA')"
echo "WEB (:6107): $(curl -fsS http://127.0.0.1:6107/api/health || echo 'SIN RESPUESTA')"
pm2 status
