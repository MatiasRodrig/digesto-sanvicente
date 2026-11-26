# Digesto Jurídico Municipal — HCD San Vicente, Misiones

Aplicación web del **Digesto Jurídico del Honorable Concejo Deliberante de San Vicente, Misiones** (*Capital Nacional de la Madera*), inspirada en la estructura del Digesto Jurídico de Posadas y diseñada con la identidad visual institucional de la Municipalidad de San Vicente.

## Arquitectura del Proyecto

- **Frontend (`frontend/`)**: React + TypeScript + Vite + Tailwind CSS v4.
- **Backend API (`backend/DigestoSanVicente.Api/`)**: .NET 10 Minimal API con `MySqlConnector` + `Dapper`, extracción de texto en C# puro para `.pdf` (`PdfPig`), `.docx` (`ZipArchive` sobre `word/document.xml`) y `.doc` (`OpenMcdf`).
- **Base de datos (`database/`)**: MariaDB 10.6+ / 11.x (`database/schema.sql` + `database/seed_ordenanzas.sql`) con respaldo de `docker-compose.yml`.
- **Carpetas fuente**: Las 15 carpetas temáticas (`I. ADMINISTRATIVO` a `XVI - TRÁNSITO, TRANSPORTE Y SERVICIOS`, 94 ordenanzas en total) permanecen intactas en la raíz del proyecto y sirven tanto para la indexación inicial como para la descarga y vista integrada de archivos.

---

## Inicio rápido local (pruebas)

Para levantar **Frontend + Backend** juntos en un solo paso en Windows (sin necesidad de configurar MariaDB previamente):

- **Doble clic** en [iniciar-local.bat](iniciar-local.bat) o desde terminal:
  ```powershell
  .\iniciar-local.bat
  ```
- O directamente en PowerShell:
  ```powershell
  .\iniciar-local.ps1
  ```
- Para probar conectado a **MariaDB**:
  ```powershell
  .\iniciar-local.ps1 -Mode MariaDb
  ```
- Opciones adicionales: `-NoBrowser` (no abre el navegador automáticamente), `-ApiPort 5050`, `-WebPort 5173`. Presioná `Ctrl+C` para detener ambos servidores a la vez.

---

## Puesta en marcha con MariaDB

### Opción A: Usando Docker Compose (recomendado)

```bash
docker-compose up -d
```

Esto levanta `mariadb:11` en el puerto `3306` con la base `digesto_san_vicente` (`digesto` / `digesto_pass`) e importa automáticamente `database/schema.sql` y `database/seed_ordenanzas.sql`.

### Opción B: MariaDB instalado localmente

1. Crear la base y el usuario en MariaDB (o usar `root` en `ConnectionStrings:MariaDb`):

```sql
CREATE DATABASE IF NOT EXISTS digesto_san_vicente CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER IF NOT EXISTS 'digesto'@'localhost' IDENTIFIED BY 'digesto_pass';
GRANT ALL PRIVILEGES ON digesto_san_vicente.* TO 'digesto'@'localhost';
FLUSH PRIVILEGES;
```

2. Importar el esquema y los datos iniciales:

```bash
mariadb -u digesto -p digesto_san_vicente < database/schema.sql
mariadb -u digesto -p digesto_san_vicente < database/seed_ordenanzas.sql
```

*(Si `Digesto:AutoInitializeDatabase` y `Digesto:AutoIndexOnStartup` están en `true`, la API también puede crear el esquema e indexar las carpetas automáticamente si la tabla `ordenanzas` está vacía).*

---

## Ejecución en Desarrollo

### 1. API .NET 10

Configurar la cadena de conexión en `backend/DigestoSanVicente.Api/appsettings.Development.json` si usás credenciales distintas a las predeterminadas:

```json
{
  "ConnectionStrings": {
    "MariaDb": "Server=localhost;Port=3306;Database=digesto_san_vicente;User=digesto;Password=digesto_pass;AllowUserVariables=True;CharSet=utf8mb4;"
  }
}
```

Luego ejecutar:

```bash
dotnet run --project backend/DigestoSanVicente.Api
```

La API escucha por defecto en `http://localhost:5050`.

*(Para previsualización sin conexión a MariaDB se puede iniciar explícitamente con `--Storage:Mode=LocalIndex`, que indexa las mismas carpetas en memoria).*

### 2. Frontend React + Vite

```bash
cd frontend
npm install
npm run dev
```

Abrir en el navegador: `http://localhost:5173`.

---

## Panel de Administración, Login y Roles

El portal incluye un sistema de autenticación JWT con control de roles (`/login` y `/admin`) y medidas de seguridad institucional para administrar el contenido sin modificar código fuente:

- **Seguridad de contraseñas y sesiones**:
  - **BCrypt (`BCrypt.Net-Next`, work factor 12)** con salt aleatorio de 128 bits por contraseña (migración automática transparente desde hashes anteriores al iniciar sesión).
  - **Política de contraseña robusta**: mínimo 10 caracteres, mayúscula, minúscula, número y carácter especial, sin contener el nombre de usuario.
  - **Cambio obligatorio de clave inicial**: el usuario inicial (`admin`) y las cuentas con cambio pendiente deben actualizar su contraseña antes de poder modificar contenido.
  - **Protección contra fuerza bruta**: límite de intentos por IP (`RateLimiter`, HTTP `429`) y bloqueo temporal de cuenta tras 5 intentos fallidos (`HTTP 423`, desbloqueable por un `Admin`).
  - **Revocación de sesiones en servidor (`token_version`)**: cerrar sesión (`POST /api/auth/logout`), cambiar/restablecer contraseña o revocar sesiones desde **Usuarios y Roles** invalida de inmediato los JWT previos.
  - **Inactividad en el navegador**: cierre automático tras 30 minutos sin actividad y almacenamiento en `sessionStorage` por defecto (opcional "Mantener sesión" para equipos propios).
  - **Auditoría y cabeceras HTTP**: registro de accesos, intentos fallidos e IP en `auditoria_admin`, más cabeceras `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN` y `Cache-Control: no-store` en rutas de administración.
- **Roles disponibles**:
  - `Admin`: Control total (gestión de usuarios/roles, desbloqueo y revocación de sesiones, creación/edición/eliminación de ordenanzas, ramas, autoridades, páginas institucionales, documentos, boletines, consolidaciones y reindexación).
  - `Editor`: Carga diaria (subir/editar ordenanzas y sus documentos, editar Prólogo, Renumeración, Reseña Histórica, Metodología de Trabajo, Instructivo, Autoridades, Documentos, Boletines y Consolidaciones). No puede eliminar registros ni gestionar usuarios.
  - `Consulta`: Acceso interno de solo lectura al panel y al historial de auditoría.
- **Usuario administrador inicial**: Se crea automáticamente al iniciar si la tabla `usuarios` está vacía (`admin` / `AdminDigesto2026!`). El sistema obliga a cambiar la contraseña predeterminada en el primer ingreso.
- **Checklist de producción** (`backend/DigestoSanVicente.Api/appsettings.json` o variables de entorno `Auth__JwtSecret`):
  - Definir un `Auth:JwtSecret` largo y secreto distinto al valor de desarrollo.
  - Usar HTTPS detrás de proxy inverso y `Storage:Mode = "MariaDb"` para persistencia en base de datos.

## Carga futura de datos institucionales pendientes

Las secciones institucionales que quedan pendientes de carga se administran desde el **Panel de Administración (`/admin`)** o directamente en MariaDB sin modificar código del frontend ni de la API:

- **`autoridades`**: Nombres y fotos de Presidencia HCD, Vicepresidencias 1° y 2° y Dirección de Digesto Jurídico (`nombre_completo`, `foto_url`).
- **`paginas_institucionales`**: Contenido HTML de `prologo`, `renumeracion`, `resenia`, `metodologia-trabajo` e `instructivo-informativo` (actualizar `contenido_html` y poner `pendiente = 0`).
- **`documentos_institucionales`**: Carta Orgánica Municipal, Reglamento Interno HCD, Glosario Jurídico y Ordenanza de Consolidación (`ruta_archivo`, `pendiente = 0`).
- **`boletines_oficiales`** y **`consolidaciones`**: Ediciones del Boletín Oficial Municipal (B.O.M.) y Consolidaciones anuales.
- **Metadatos adicionales de ordenanzas**: `fecha_sancion`, `tipo_boletin`, `numero_boletin`, `fecha_publicacion`, `pagina_boletin`, `tipo_promulgacion`, `decreto_promulgatorio` y `fecha_promulgacion` en la tabla `ordenanzas`.

## Reindexación ante nuevas ordenanzas

Cuando se agreguen o actualicen carpetas/archivos manualmente en la raíz:

- **Desde el Panel Admin**: Sección **Ramas Jurídicas → Reindexar Carpetas** (requiere rol `Admin`).
- **O vía API autenticada (con token `Admin`)**:
  ```bash
  curl -X POST http://localhost:5050/api/admin/reindex -H "Authorization: Bearer <TOKEN>"
  ```
- **Regenerar el archivo SQL seed**:
  ```bash
  dotnet run --project backend/DigestoSanVicente.Api -- --export-sql ../database/seed_ordenanzas.sql
  ```

## Despliegue en Servidor Físico Debian

El proyecto incluye configuración lista para producción nativa en **Debian** (`systemd` para la API .NET 10 en el puerto **`6106`** + **Nginx** para el frontend en el puerto **`6107`** con proxy `/api` → `127.0.0.1:6106` y **MariaDB** local):

- Plantilla de variables secretas (no se sube `.env` al repo): [`.env.example`](.env.example)
- Scripts y guía paso a paso: [`deploy/DEPLOY-DEBIAN.md`](deploy/DEPLOY-DEBIAN.md), [`deploy/setup-debian.sh`](deploy/setup-debian.sh) y [`deploy/update-debian.sh`](deploy/update-debian.sh)

## Pruebas automatizadas

```bash
dotnet test backend/DigestoSanVicente.slnx
```
