# Guía de Despliegue — Servidor Físico Debian

Esta guía detalla el despliegue nativo del **Digesto Jurídico HCD San Vicente** en un servidor físico con **Debian**, utilizando:

- **MariaDB local** (ya instalado en el servidor)
- **API .NET 10** como servicio `systemd` en el puerto **`6106`**
- **Frontend React + Vite** servido por **Nginx** en el puerto **`6107`** (con proxy inverso `/api` → `127.0.0.1:6106`)

---

## 1. Requisitos previos en Debian

Instalar dependencias base (`git`, `git-lfs`, `nginx`, `curl`):

```bash
sudo apt update
sudo apt install -y git git-lfs nginx curl ca-certificates gnupg
```

### Instalar .NET 10 SDK (si no está instalado)

```bash
# Ejemplo para Debian 12 (bookworm); ajustar si es Debian 13 (trixie)
curl -fsSL https://packages.microsoft.com/config/debian/12/packages-microsoft-prod.deb -o packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
rm packages-microsoft-prod.deb
sudo apt update
sudo apt install -y dotnet-sdk-10.0
dotnet --version
```

### Instalar Node.js 20 LTS o superior (si no está instalado)

```bash
curl -fsSL https://deb.nodesource.com/setup_22.x | sudo -E bash -
sudo apt install -y nodejs
node -v && npm -v
```

---

## 2. Preparar MariaDB en el servidor

Crear la base de datos `digesto_san_vicente` y verificar permisos para el usuario `matias`:

```bash
sudo mariadb
```

Dentro de la consola de MariaDB:

```sql
CREATE DATABASE IF NOT EXISTS digesto_san_vicente
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

GRANT ALL PRIVILEGES ON digesto_san_vicente.* TO 'matias'@'localhost';
GRANT ALL PRIVILEGES ON digesto_san_vicente.* TO 'matias'@'127.0.0.1';
FLUSH PRIVILEGES;
EXIT;
```

> **Nota:** La API tiene `Digesto__AutoInitializeDatabase=true` y `Digesto__AutoIndexOnStartup=true`, por lo que al arrancar por primera vez creará automáticamente las tablas (`database/schema.sql`) e indexará las 15 carpetas de ordenanzas.
> Si preferís precargar los datos con el SQL seed antes del primer arranque:
> ```bash
> mariadb -u matias -p digesto_san_vicente < /opt/digesto-san-vicente/database/schema.sql
> mariadb -u matias -p digesto_san_vicente < /opt/digesto-san-vicente/database/seed_ordenanzas.sql
> ```

---

## 3. Clonar el repositorio privado (con Git LFS)

El archivo `IV. CULTURA/ORDENANZA IV - N° 3/ORDENANZA IV N° 3 ANTES 18 85 ANEXO UNICO.docx` (~242 MB) se gestiona con **Git LFS**, por lo que es importante activar `git lfs`:

```bash
git lfs install
sudo mkdir -p /opt/digesto-san-vicente
sudo chown -R "$USER:$USER" /opt/digesto-san-vicente
git clone <URL_DE_TU_REPO_PRIVADO_GITHUB> /opt/digesto-san-vicente
cd /opt/digesto-san-vicente
git lfs pull
```

---

## 4. Configurar el archivo `.env` (no viaja en el repo)

Copiá tu `.env` local al servidor (por `scp`) o crealo a partir de `.env.example`:

```bash
cp /opt/digesto-san-vicente/.env.example /opt/digesto-san-vicente/.env
nano /opt/digesto-san-vicente/.env
chmod 600 /opt/digesto-san-vicente/.env
```

Podés generar una clave `Auth__JwtSecret` aleatoria en el servidor con:

```bash
openssl rand -base64 48
```

---

## 5. Ejecutar el instalador automático

```bash
cd /opt/digesto-san-vicente
sudo bash deploy/setup-debian.sh
```

Este script:
1. Verifica dependencias y que el archivo Git LFS esté descargado completo.
2. Publica la API .NET 10 en `publish/api`.
3. Compila el frontend React en `frontend/dist`.
4. Crea el usuario de sistema `digesto`, ajusta permisos y configura `systemd` (`digesto-api.service` en puerto **6106**).
5. Configura **Nginx** en el puerto **6107** haciendo proxy de `/api/` → `127.0.0.1:6106`.
6. Valida que ambos endpoints `/api/health` respondan `ok`.

---

## 6. Firewall (si usás UFW)

```bash
sudo ufw allow 6107/tcp comment "Digesto San Vicente Web"
# Opcional: solo abrir 6106 si necesitás consultar la API directo desde fuera del servidor
# sudo ufw allow 6106/tcp comment "Digesto San Vicente API"
```

---

## 7. Primer ingreso al Panel de Administración

1. Abrí `http://<IP-DEL-SERVIDOR>:6107/login`
2. Ingresá con el usuario inicial: `admin` / `AdminDigesto2026!` (o el valor que hayas definido en `Auth__DefaultAdminPassword`).
3. El sistema te pedirá **obligatoriamente** cambiar la contraseña por una clave institucional robusta antes de permitir cambios.

---

## 8. Operación diaria y mantenimiento

- **Ver logs en tiempo real de la API:**
  ```bash
  sudo journalctl -u digesto-api -f
  ```
- **Estado de los servicios:**
  ```bash
  sudo systemctl status digesto-api nginx mariadb
  ```
- **Actualizar el servidor tras un `git push`:**
  ```bash
  cd /opt/digesto-san-vicente
  sudo bash deploy/update-debian.sh
  ```
- **Backup recomendado (base de datos + archivos subidos):**
  ```bash
  mysqldump -u matias -p --single-transaction digesto_san_vicente > backup_digesto_$(date +%F).sql
  tar -czf backup_uploads_$(date +%F).tar.gz /opt/digesto-san-vicente/uploads
  ```
