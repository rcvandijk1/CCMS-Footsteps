using System.Windows;
using System.Windows.Controls;
using Footsteps.Models;

namespace Footsteps.UI
{
    public partial class ConnectionDialog : Window
    {
        public ConnectionProfile Profile { get; private set; }

        public ConnectionDialog(string serverName)
        {
            InitializeComponent();
            ServerNameBox.Text = serverName;
        }

        private void AuthTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SqlAuthPanel == null)
                return;

            var selected = AuthTypeCombo.SelectedItem as ComboBoxItem;
            if (selected?.Tag as string == "sql")
            {
                SqlAuthPanel.Visibility = Visibility.Visible;
                Height = 390;
            }
            else
            {
                SqlAuthPanel.Visibility = Visibility.Collapsed;
                Height = 310;
            }
        }

        private void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = AuthTypeCombo.SelectedItem as ComboBoxItem;
            bool isSqlAuth = selected?.Tag as string == "sql";

            if (isSqlAuth && string.IsNullOrWhiteSpace(UsernameBox.Text))
            {
                MessageBox.Show(
                    "Please enter a username for SQL Server Authentication.",
                    "Footsteps",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                UsernameBox.Focus();
                return;
            }

            Profile = new ConnectionProfile
            {
                ServerName = ServerNameBox.Text,
                UseWindowsAuth = !isSqlAuth,
                Username = isSqlAuth ? UsernameBox.Text : null,
                Password = isSqlAuth ? PasswordBox.Password : null
            };

            DialogResult = true;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
