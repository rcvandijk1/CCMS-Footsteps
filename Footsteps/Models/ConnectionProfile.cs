using System.Data.SqlClient;

namespace Footsteps.Models
{
    public class ConnectionProfile
    {
        public string ServerName { get; set; }
        public bool UseWindowsAuth { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }

        public string BuildConnectionString(string database = "dBAudit")
        {
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = ServerName,
                InitialCatalog = database,
                ConnectTimeout = 15
            };

            if (UseWindowsAuth)
            {
                builder.IntegratedSecurity = true;
            }
            else
            {
                builder.UserID = Username;
                builder.Password = Password;
            }

            return builder.ConnectionString;
        }
    }
}
