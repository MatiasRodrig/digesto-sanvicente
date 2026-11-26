#!/usr/bin/env bash
set -euo pipefail

# Instalador / configurador inicial para servidor físico Debian
# Uso: sudo bash deploy/setup-debian.sh

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
SERVICE_USER="digesto"
SERVICE_NAME="digesto-api"
NGINX_SITE="digesto-san-vicente"

if [[ $EUID -ne 0 ]]; then
  echo "ERROR: Ejecutá este script como root (ej: sudo bash deploy/setup-debian.sh)."
  exit 1
fi

echo "============================================================"
echo "  Despliegue Digesto Jurídico HCD San Vicente (Debian)"
echo "  Directorio: $APP_DIR"
echo "  API: :6106  |  WEB: :6107"
echo "============================================================"

# 1. Verificar dependencias del sistema
MISSING=()
for bin in git nginx dotnet node npm; do
  if ! command -v "$bin" >/dev/null 2>&1; then
    MISSING+=("$bin")
  fi
done

if [[ ${#MISSING[@]} -gt 0 ]]; then
  echo "ERROR: Faltan herramientas requeridas: ${MISSING[*]}"
  echo "Consultá deploy/DEPLOY-DEBIAN.md para los comandos de instalación en Debian."
  exit 1
fi

DOTNET_BIN="$(command -v dotnet)"
echo "[1/8] Entorno detectado:"
echo "  - dotnet: $($DOTNET_BIN --version) ($DOTNET_BIN)"
echo "  - node:   $(node -v) | npm: $(npm -v)"
echo "  - nginx:  $(nginx -v 2>&1)"

# 2. Verificar Git LFS (archivo de ~242 MB en IV. CULTURA)
LARGE_DOC="$APP_DIR/IV. CULTURA/ORDENANZA IV - N° 3/ORDENANZA IV N° 3 ANTES 18 85 ANEXO UNICO.docx"
if [[ -f "$LARGE_DOC" ]]; then
  FILE_SIZE=$(stat -c%s "$LARGE_DOC" 2>/dev/null || echo 0)
  if [[ "$FILE_SIZE" -lt 1000000 ]]; then
    echo "[2/8] Detectado puntero Git LFS. Descargando archivos grandes..."
    if ! command -v git-lfs >/dev/null 2>&1; then
      echo "ERROR: git-lfs no está instalado. Instalalo con: sudo apt install -y git-lfs"
      exit 1
    fi
    (cd "$APP_DIR" && git lfs pull)
  else
    echo "[2/8] Ordenanzas verificadas (incluye anexos Git LFS completos)."
  fi
else
  echo "[2/8] Aviso: no se encontró $LARGE_DOC (verificá el clon del repo)."
fi

# 3. Verificar archivo .env
ENV_FILE="$APP_DIR/.env"
if [[ ! -f "$ENV_FILE" ]]; then
  cp "$APP_DIR/.env.example" "$ENV_FILE"
  chmod 600 "$ENV_FILE"
  echo "============================================================"
  echo "ATENCIÓN: Se creó $ENV_FILE desde .env.example."
  echo "Editá $ENV_FILE con la contraseña de MariaDB y un Auth__JwtSecret seguro,"
  echo "y luego volvé a ejecutar: sudo bash deploy/setup-debian.sh"
  echo "============================================================"
  exit 1
fi

if grep -q "GENERAR_CLAVE_ALEATORIA" "$ENV_FILE" || grep -q "CAMBIAR_PASSWORD" "$ENV_FILE"; then
  echo "ERROR: $ENV_FILE todavía contiene valores de ejemplo. Completalo antes de continuar."
  exit 1
fi

# Asegurar rutas reales en .env si se clonó fuera de /opt/digesto-san-vicente
if grep -q "^Digesto__RootPath=/opt/digesto-san-vicente$" "$ENV_FILE" && [[ "$APP_DIR" != "/opt/digesto-san-vicente" ]]; then
  echo "AVISO: Digesto__RootPath en .env apunta a /opt/digesto-san-vicente pero estás en $APP_DIR."
  echo "Actualizá Digesto__RootPath y Digesto__UploadsPath en $ENV_FILE si corresponde."
fi

# 4. Crear usuario del sistema para la API
echo "[3/8] Configurando usuario del sistema '$SERVICE_USER'..."
if ! id -u "$SERVICE_USER" >/dev/null 2>&1; then
  useradd --system --no-create-home --shell /usr/sbin/nologin "$SERVICE_USER"
fi

mkdir -p "$APP_DIR/uploads" "$APP_DIR/publish/api"

# 5. Compilar / publicar Backend .NET 10
echo "[4/8] Publicando Backend API (.NET 10 Release)..."
"$DOTNET_BIN" publish "$APP_DIR/backend/DigestoSanVicente.Api/DigestoSanVicente.Api.csproj" \
  -c Release \
  -o "$APP_DIR/publish/api" \
  --nologo

# 6. Compilar Frontend React + Vite
echo "[5/8] Compilando Frontend (React + Vite)..."
(
  cd "$APP_DIR/frontend"
  npm ci
  npm run build
)

# 7. Permisos de archivos
echo "[6/8] Ajustando permisos..."
chown -R "$SERVICE_USER:$SERVICE_USER" "$APP_DIR"
chmod 600 "$ENV_FILE"

# Permitir que Nginx (www-data) atraviese y lea frontend/dist
chmod o+rx "$APP_DIR" "$APP_DIR/frontend"
chmod -R a+rX "$APP_DIR/frontend/dist"

# 8. Instalar y activar servicio systemd (API :6106)
echo "[7/8] Instalando servicio systemd '$SERVICE_NAME'..."
sed \
  -e "s|/opt/digesto-san-vicente|$APP_DIR|g" \
  -e "s|/usr/bin/dotnet|$DOTNET_BIN|g" \
  "$APP_DIR/deploy/systemd/digesto-api.service" > "/etc/systemd/system/${SERVICE_NAME}.service"

systemctl daemon-reload
systemctl enable "$SERVICE_NAME"
systemctl restart "$SERVICE_NAME"

# 9. Instalar y activar sitio Nginx (WEB :6107 -> proxy /api a :6106)
echo "[8/8] Instalando configuración de Nginx (puerto 6107)..."
sed \
  -e "s|/opt/digesto-san-vicente|$APP_DIR|g" \
  "$APP_DIR/deploy/nginx/digesto-san-vicente.conf" > "/etc/nginx/sites-available/${NGINX_SITE}.conf"

ln -sfn "/etc/nginx/sites-available/${NGINX_SITE}.conf" "/etc/nginx/sites-enabled/${NGINX_SITE}.conf"
nginx -t
systemctl enable nginx
systemctl reload nginx

# 10. Verificación de salud
echo ""
echo "Esperando a que la API inicialice (puede tardar unos segundos si indexa por primera vez)..."
API_OK=0
for i in $(seq 1 45); do
  if curl -fsS http://127.0.0.1:6106/api/health >/dev/null 2>&1; then
    API_OK=1
    break
  fi
  sleep 2
done

if [[ "$API_OK" -eq 1 ]]; then
  echo "OK API  (:6106): $(curl -fsS http://127.0.0.1:6106/api/health)"
  echo "OK WEB  (:6107): $(curl -fsS http://127.0.0.1:6107/api/health)"
  echo ""
  echo "============================================================"
  echo "  Despliegue completado con éxito."
  echo "  Web : http://<IP-DEL-SERVIDOR>:6107"
  echo "  API : http://<IP-DEL-SERVIDOR>:6106/api/health"
  echo "  Logs: sudo journalctl -u $SERVICE_NAME -f"
  echo "============================================================"
else
  echo "ERROR: La API no respondió en http://127.0.0.1:6106/api/health."
  echo "Revisá los logs con: sudo journalctl -u $SERVICE_NAME -n 100 --no-pager"
  exit 1
fi
