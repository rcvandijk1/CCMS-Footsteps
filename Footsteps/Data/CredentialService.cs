using System;
using CredentialManagement;
using Footsteps.Models;

namespace Footsteps.Data
{
    public static class CredentialService
    {
        private const string TargetPrefix = "Footsteps_";
        private const string WindowsAuthSentinel = "__WINDOWS_AUTH__";

        public static void Save(ConnectionProfile profile)
        {
            var target = TargetPrefix + profile.ServerName.ToUpperInvariant();

            using (var cred = new Credential())
            {
                cred.Target = target;
                cred.PersistanceType = PersistanceType.LocalComputer;

                if (profile.UseWindowsAuth)
                {
                    cred.Username = WindowsAuthSentinel;
                    cred.Password = string.Empty;
                }
                else
                {
                    cred.Username = profile.Username;
                    cred.Password = profile.Password;
                }

                if (!cred.Save())
                {
                    throw new InvalidOperationException(
                        $"Failed to save credentials for server '{profile.ServerName}' to Windows Credential Manager.");
                }
            }
        }

        public static ConnectionProfile Load(string serverName)
        {
            try
            {
                var target = TargetPrefix + serverName.ToUpperInvariant();

                using (var cred = new Credential { Target = target })
                {
                    if (!cred.Load())
                        return null;

                    if (cred.Username == WindowsAuthSentinel)
                    {
                        return new ConnectionProfile
                        {
                            ServerName = serverName,
                            UseWindowsAuth = true
                        };
                    }

                    return new ConnectionProfile
                    {
                        ServerName = serverName,
                        UseWindowsAuth = false,
                        Username = cred.Username,
                        Password = cred.Password
                    };
                }
            }
            catch
            {
                return null;
            }
        }

        public static void Delete(string serverName)
        {
            try
            {
                var target = TargetPrefix + serverName.ToUpperInvariant();

                using (var cred = new Credential { Target = target })
                {
                    cred.Delete();
                }
            }
            catch
            {
                // Best-effort, never throws
            }
        }
    }
}
