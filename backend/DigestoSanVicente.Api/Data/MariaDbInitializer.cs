using Dapper;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace DigestoSanVicente.Api.Data;

public sealed class MariaDbInitializer(
    IConfiguration configuration,
    IOptions<DigestoOptions> digestoOptions,
    OrdenanzaIndexerService indexer,
    IDigestoRepository repository,
    IAuthRepository authRepository,
    ILogger<MariaDbInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var connStr = configuration.GetConnectionString("MariaDb")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:MariaDb en la configuración.");

        if (digestoOptions.Value.AutoInitializeDatabase)
        {
            await EnsureDatabaseExistsAsync(connStr, ct);

            var rootPath = indexer.ResolveRootPath();
            var schemaPath = Path.Combine(rootPath, "database", "schema.sql");
            if (File.Exists(schemaPath))
            {
                var sql = await File.ReadAllTextAsync(schemaPath, ct);
                await using var dbConn = new MySqlConnection(connStr);
                await dbConn.OpenAsync(ct);
                foreach (var stmt in SplitSqlStatements(sql))
                {
                    if (string.IsNullOrWhiteSpace(stmt))
                    {
                        continue;
                    }

                    // Already connected to target database; skip CREATE DATABASE / USE to support DB-scoped users and custom DB names.
                    if (stmt.StartsWith("CREATE DATABASE", StringComparison.OrdinalIgnoreCase) ||
                        stmt.StartsWith("USE ", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    await dbConn.ExecuteAsync(stmt);
                }

                // Migraciones idempotentes compatibles con MariaDB y MySQL 8.x
                await EnsureColumnExistsAsync(dbConn, "usuarios", "intentos_fallidos", "INT NOT NULL DEFAULT 0");
                await EnsureColumnExistsAsync(dbConn, "usuarios", "bloqueado_hasta", "TIMESTAMP NULL");
                await EnsureColumnExistsAsync(dbConn, "usuarios", "token_version", "INT NOT NULL DEFAULT 1");
            }
        }

        if (digestoOptions.Value.AutoIndexOnStartup)
        {
            await using var dbConn = new MySqlConnection(connStr);
            await dbConn.OpenAsync(ct);
            int count = await dbConn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordenanzas;");
            if (count == 0)
            {
                logger.LogInformation("Tabla ordenanzas vacía en MariaDB. Ejecutando indexación inicial...");
                await repository.ReindexAsync(ct);
            }
        }

        await authRepository.EnsureDefaultAdminAsync(ct);
    }

    private async Task EnsureDatabaseExistsAsync(string connStr, CancellationToken ct)
    {
        try
        {
            await using var directConn = new MySqlConnection(connStr);
            await directConn.OpenAsync(ct);
            return;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.UnknownDatabase)
        {
            var builder = new MySqlConnectionStringBuilder(connStr);
            var dbName = builder.Database;
            if (string.IsNullOrWhiteSpace(dbName))
            {
                throw;
            }

            builder.Database = "";
            logger.LogInformation("Base de datos '{Database}' no encontrada. Intentando crearla...", dbName);
            await using var serverConn = new MySqlConnection(builder.ConnectionString);
            await serverConn.OpenAsync(ct);
            await serverConn.ExecuteAsync(
                $"CREATE DATABASE IF NOT EXISTS `{dbName.Replace("`", "")}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;");
        }
    }

    private static async Task EnsureColumnExistsAsync(
        MySqlConnection conn,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        int exists = await conn.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = @TableName
              AND COLUMN_NAME = @ColumnName;
            """,
            new { TableName = tableName, ColumnName = columnName });

        if (exists == 0)
        {
            await conn.ExecuteAsync($"ALTER TABLE `{tableName}` ADD COLUMN `{columnName}` {columnDefinition};");
        }
    }

    private static IEnumerable<string> SplitSqlStatements(string sql)
    {
        // Strip single-line SQL comments and split by semicolon outside single-quoted literals
        var cleanedLines = sql.Split('\n')
            .Where(l => !l.TrimStart().StartsWith("--", StringComparison.Ordinal));
        var cleaned = string.Join('\n', cleanedLines);

        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < cleaned.Length; i++)
        {
            char c = cleaned[i];
            if (c == '\'' && (i == 0 || cleaned[i - 1] != '\\'))
            {
                inQuotes = !inQuotes;
            }

            if (c == ';' && !inQuotes)
            {
                var stmt = current.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(stmt))
                {
                    yield return stmt;
                }
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        var tail = current.ToString().Trim();
        if (!string.IsNullOrWhiteSpace(tail))
        {
            yield return tail;
        }
    }
}
