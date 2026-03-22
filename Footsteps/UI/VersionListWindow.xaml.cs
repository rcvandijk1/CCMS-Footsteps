using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Footsteps.Commands;
using Footsteps.Models;

namespace Footsteps.UI
{
    public partial class VersionListWindow : Window
    {
        private readonly OENodeInfo _nodeInfo;

        public VersionListWindow(OENodeInfo nodeInfo, List<AuditEntry> versions)
        {
            InitializeComponent();

            _nodeInfo = nodeInfo;
            HeaderText.Text = $"{nodeInfo.FullName} \u00B7 {nodeInfo.DatabaseName} \u00B7 {versions.Count} version(s)";
            VersionList.ItemsSource = versions;
        }

        private void VersionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int count = VersionList.SelectedItems.Count;

            CompareButton.IsEnabled = count == 2;

            SelectionHint.Text = count switch
            {
                0 => "Select 2 versions to compare",
                1 => "Select 1 more version to compare",
                2 => "Ready to compare",
                _ => $"Too many selected ({count}) — select exactly 2"
            };
        }

        private void CompareButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = VersionList.SelectedItems
                .Cast<AuditEntry>()
                .OrderBy(a => a.Timestamp)
                .ToList();

            var older = selected[0];
            var newer = selected[1];

            var diffWindow = new DiffWindow(_nodeInfo, older, newer)
            {
                Owner = this
            };
            diffWindow.ShowDialog();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
