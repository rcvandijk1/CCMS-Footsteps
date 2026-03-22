using System;
using System.ComponentModel.Design;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.SqlServer.Management.UI.VSIntegration;
using Microsoft.SqlServer.Management.UI.VSIntegration.ObjectExplorer;
using Microsoft.VisualStudio.Shell;
using Footsteps.Data;
using Footsteps.Models;
using Footsteps.UI;
using Task = System.Threading.Tasks.Task;

namespace Footsteps.Commands
{
    public class OENodeInfo
    {
        public string ServerName { get; set; }
        public string DatabaseName { get; set; }
        public string SchemaName { get; set; }
        public string ObjectName { get; set; }
        public string OENodeType { get; set; }
        public bool IsWindowsAuth { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }

        public string FullName => $"[{SchemaName}].[{ObjectName}]";
    }

    internal sealed class ViewHistoryCommand
    {
        public const int CommandId = 0x0100;
        public static readonly Guid CommandSet = new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901");

        private readonly AsyncPackage _package;

        private ViewHistoryCommand(AsyncPackage package)
        {
            _package = package ?? throw new ArgumentNullException(nameof(package));
        }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

            var commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            if (commandService == null)
                return;

            var cmdId = new CommandID(CommandSet, CommandId);
            var menuCommand = new OleMenuCommand(OnExecute, cmdId);
            menuCommand.BeforeQueryStatus += OnBeforeQueryStatus;
            commandService.AddCommand(menuCommand);

            _instance = new ViewHistoryCommand(package);
        }

        private static ViewHistoryCommand _instance;

        private static void OnBeforeQueryStatus(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (sender is OleMenuCommand cmd)
            {
                cmd.Visible = TryGetSelectedNode(out _);
            }
        }

        private static void OnExecute(object sender, EventArgs e)
        {
            _instance?._package.JoinableTaskFactory.RunAsync(async () =>
            {
                await _instance.LaunchAsync();
            });
        }

        private async Task LaunchAsync()
        {
            await _package.JoinableTaskFactory.SwitchToMainThreadAsync();

            if (!TryGetSelectedNode(out var node))
                return;

            var profile = ResolveProfile(node);

            if (profile == null)
            {
                var dialog = new ConnectionDialog(node.ServerName)
                {
                    Owner = Application.Current.MainWindow
                };

                var result = dialog.ShowDialog();
                if (result != true || dialog.Profile == null)
                    return;

                profile = dialog.Profile;

                try
                {
                    CredentialService.Save(profile);
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(
                        ex.Message,
                        "Footsteps",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }

            // Check if dBAudit exists using master context
            var masterConnStr = profile.BuildConnectionString("master");
            var masterRepo = new AuditRepository(masterConnStr);
            var exists = await masterRepo.AuditDatabaseExistsAsync();

            if (!exists)
                return;

            // Fetch versions from dBAudit
            var auditConnStr = profile.BuildConnectionString("dBAudit");
            var auditRepo = new AuditRepository(auditConnStr);

            try
            {
                var versions = await auditRepo.GetVersionsAsync(
                    node.ObjectName, node.SchemaName, node.DatabaseName);

                await _package.JoinableTaskFactory.SwitchToMainThreadAsync();

                if (versions.Count == 0)
                {
                    MessageBox.Show(
                        $"No audit history found for {node.FullName} in database '{node.DatabaseName}'.",
                        "Footsteps",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                var window = new VersionListWindow(node, versions)
                {
                    Owner = Application.Current.MainWindow
                };
                window.ShowDialog();
            }
            catch (InvalidOperationException ex)
            {
                await _package.JoinableTaskFactory.SwitchToMainThreadAsync();

                MessageBox.Show(
                    ex.Message,
                    "Footsteps — Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private static ConnectionProfile ResolveProfile(OENodeInfo node)
        {
            // Try Windows Auth first
            if (node.IsWindowsAuth)
            {
                return new ConnectionProfile
                {
                    ServerName = node.ServerName,
                    UseWindowsAuth = true
                };
            }

            // Try Credential Manager
            var stored = CredentialService.Load(node.ServerName);
            if (stored != null)
                return stored;

            // Try node password (from SSMS connection)
            if (!string.IsNullOrEmpty(node.Username) && !string.IsNullOrEmpty(node.Password))
            {
                return new ConnectionProfile
                {
                    ServerName = node.ServerName,
                    UseWindowsAuth = false,
                    Username = node.Username,
                    Password = node.Password
                };
            }

            return null;
        }

        private static bool TryGetSelectedNode(out OENodeInfo nodeInfo)
        {
            nodeInfo = null;

            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();

                var explorer = ServiceCache.ServiceProvider.GetService(typeof(IObjectExplorerService)) as IObjectExplorerService;
                if (explorer == null)
                    return false;

                int arraySize;
                INodeInformation[] nodes;
                explorer.GetSelectedNodes(out arraySize, out nodes);

                if (arraySize == 0 || nodes == null || nodes.Length == 0)
                    return false;

                var selectedNode = nodes[0];
                var urn = selectedNode.UrnPath;

                if (string.IsNullOrEmpty(urn))
                    return false;

                return TryParseNode(urn, selectedNode, out nodeInfo);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryParseNode(string urn, INodeInformation selectedNode, out OENodeInfo nodeInfo)
        {
            nodeInfo = null;

            // Match server name
            var serverMatch = Regex.Match(urn, @"Server\[@Name='([^']+)'\]");
            if (!serverMatch.Success)
                return false;

            // Match database name
            var dbMatch = Regex.Match(urn, @"Database\[@Name='([^']+)'\]");
            if (!dbMatch.Success)
                return false;

            // Match object type, name, and schema
            var objMatch = Regex.Match(urn,
                @"/(StoredProcedure|View|UserDefinedFunction)\[@Name='([^']+)' and @Schema='([^']+)'\]$",
                RegexOptions.IgnoreCase);
            if (!objMatch.Success)
                return false;

            var serverName = serverMatch.Groups[1].Value;

            // Detect authentication type from the connection
            bool isWindowsAuth = false;
            string username = null;
            string password = null;

            try
            {
                var conn = selectedNode.Connection as Microsoft.SqlServer.Management.UI.VSIntegration.ObjectExplorer.INodeInformation;
                // Attempt to read auth info from the connection
                // AuthenticationType == 0 or UserName is null/empty → Windows Auth
                var connInfo = selectedNode.Connection;
                if (connInfo != null)
                {
                    // Use reflection or known interface properties
                    var authType = connInfo.GetType().GetProperty("AuthenticationType");
                    var userNameProp = connInfo.GetType().GetProperty("UserName");

                    if (authType != null)
                    {
                        var authVal = authType.GetValue(connInfo);
                        if (authVal != null && Convert.ToInt32(authVal) == 0)
                            isWindowsAuth = true;
                    }

                    if (userNameProp != null)
                    {
                        username = userNameProp.GetValue(connInfo) as string;
                        if (string.IsNullOrEmpty(username))
                            isWindowsAuth = true;
                    }

                    var passwordProp = connInfo.GetType().GetProperty("Password");
                    if (passwordProp != null)
                        password = passwordProp.GetValue(connInfo) as string;
                }
            }
            catch
            {
                // Fall through — will prompt for credentials
            }

            nodeInfo = new OENodeInfo
            {
                ServerName = serverName,
                DatabaseName = dbMatch.Groups[1].Value,
                ObjectName = objMatch.Groups[2].Value,
                SchemaName = objMatch.Groups[3].Value,
                OENodeType = objMatch.Groups[1].Value,
                IsWindowsAuth = isWindowsAuth,
                Username = username,
                Password = password
            };

            return true;
        }
    }
}
