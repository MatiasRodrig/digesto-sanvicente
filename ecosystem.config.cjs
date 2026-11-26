const fs = require('fs');
const path = require('path');

const ROOT_DIR = __dirname;
const LOGS_DIR = path.join(ROOT_DIR, 'logs');
fs.mkdirSync(LOGS_DIR, { recursive: true });

module.exports = {
  apps: [
    {
      name: 'digesto-api',
      cwd: ROOT_DIR,
      script: 'dotnet',
      args: 'publish/api/DigestoSanVicente.Api.dll',
      interpreter: 'none',
      exec_mode: 'fork',
      instances: 1,
      autorestart: true,
      watch: false,
      max_restarts: 10,
      restart_delay: 4000,
      kill_timeout: 10000,
      time: true,
      out_file: path.join(LOGS_DIR, 'digesto-api-out.log'),
      error_file: path.join(LOGS_DIR, 'digesto-api-error.log'),
      merge_logs: true,
      env: {
        // Las credenciales (ConnectionStrings__MariaDb, Auth__JwtSecret, etc.)
        // se cargan automáticamente desde el archivo .env en la raíz del proyecto.
        ASPNETCORE_ENVIRONMENT: 'Production',
        ASPNETCORE_URLS: 'http://0.0.0.0:6106',
      },
    },
    {
      name: 'digesto-web',
      cwd: path.join(ROOT_DIR, 'frontend'),
      script: path.join(ROOT_DIR, 'frontend', 'node_modules', 'vite', 'bin', 'vite.js'),
      args: 'preview --host 0.0.0.0 --port 6107 --strictPort',
      interpreter: 'node',
      exec_mode: 'fork',
      instances: 1,
      autorestart: true,
      watch: false,
      max_restarts: 10,
      restart_delay: 3000,
      kill_timeout: 5000,
      time: true,
      out_file: path.join(LOGS_DIR, 'digesto-web-out.log'),
      error_file: path.join(LOGS_DIR, 'digesto-web-error.log'),
      merge_logs: true,
      env: {
        NODE_ENV: 'production',
      },
    },
  ],
};
