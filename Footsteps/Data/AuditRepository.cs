using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Threading.Tasks;
using Footsteps.Models;

namespace Footsteps.Data
{
    public class AuditRepository
    {
        private readonly string _connectionString;

        public AuditRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<bool> AuditDatabaseExistsAsync()
        {
            try
            {
                using (var conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT 1 FROM sys.databases WHERE name = N'dBAudit'";

                        var result = await cmd.ExecuteScalarAsync();
                        return result != null;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public async Task<List<AuditEntry>> GetVersionsAsync(string objectName, string schemaName, string databaseName)
        {
            try
            {
                var entries = new List<AuditEntry>();

                using (var conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = @"
SELECT object_name, object_type, database_name, schema_name,
       changed_by, [timestamp], object_text
FROM dBAudit.dbo.audit
WHERE object_name = @objectName
  AND schema_name = @schemaName
  AND database_name = @databaseName
ORDER BY [timestamp] DESC";

                        cmd.Parameters.Add("@objectName", SqlDbType.NVarChar, 128).Value = objectName;
                        cmd.Parameters.Add("@schemaName", SqlDbType.NVarChar, 128).Value = schemaName;
                        cmd.Parameters.Add("@databaseName", SqlDbType.NVarChar, 128).Value = databaseName;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                entries.Add(new AuditEntry
                                {
                                    ObjectName = reader.GetString(0),
                                    ObjectType = reader.GetString(1),
                                    DatabaseName = reader.GetString(2),
                                    SchemaName = reader.GetString(3),
                                    ChangedBy = reader.GetString(4),
                                    Timestamp = reader.GetDateTime(5),
                                    ObjectText = reader.IsDBNull(6) ? string.Empty : reader.GetString(6)
                                });
                            }
                        }
                    }
                }

                return entries;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Failed to retrieve version history: {ex.Message}", ex);
            }
        }
    }
}
