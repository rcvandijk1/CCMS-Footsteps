using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;
using Footsteps.Commands;
using Footsteps.Models;

namespace Footsteps.UI
{
    public class DiffLine
    {
        public string Text { get; set; }
        public string LineNumber { get; set; }
        public Brush LineBg { get; set; }
    }

    public partial class DiffWindow : Window
    {
        private static readonly Brush DeletedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4B, 0x18, 0x18)));
        private static readonly Brush InsertedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x14, 0x3A, 0x14)));
        private static readonly Brush ModifiedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x3A, 0x2F, 0x00)));
        private static readonly Brush ImaginaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)));
        private static readonly Brush UnchangedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)));

        private bool _syncingScroll;

        public DiffWindow(OENodeInfo nodeInfo, AuditEntry older, AuditEntry newer)
        {
            InitializeComponent();

            TitleText.Text = nodeInfo.FullName;
            OlderHeader.Text = $"Older: {older.TimestampDisplay}  ({older.ChangedBy})";
            NewerHeader.Text = $"Newer: {newer.TimestampDisplay}  ({newer.ChangedBy})";

            var (leftLines, rightLines) = BuildDiff(older.ObjectText ?? string.Empty, newer.ObjectText ?? string.Empty);

            LeftDiffList.ItemsSource = leftLines;
            RightDiffList.ItemsSource = rightLines;
        }

        private static (List<DiffLine> left, List<DiffLine> right) BuildDiff(string oldText, string newText)
        {
            // Normalise line endings
            oldText = Regex.Replace(oldText, @"\r\n?", "\n");
            newText = Regex.Replace(newText, @"\r\n?", "\n");

            var builder = new SideBySideDiffBuilder(new Differ());
            var model = builder.BuildDiffModel(oldText, newText, ignoreWhitespace: false);

            var left = new List<DiffLine>();
            var right = new List<DiffLine>();

            foreach (var piece in model.OldText.Lines)
            {
                left.Add(MapPiece(piece));
            }

            foreach (var piece in model.NewText.Lines)
            {
                right.Add(MapPiece(piece));
            }

            return (left, right);
        }

        private static DiffLine MapPiece(DiffPiece piece)
        {
            if (piece.Type == ChangeType.Imaginary)
            {
                return new DiffLine
                {
                    Text = string.Empty,
                    LineNumber = string.Empty,
                    LineBg = ImaginaryBrush
                };
            }

            Brush bg;
            switch (piece.Type)
            {
                case ChangeType.Deleted:
                    bg = DeletedBrush;
                    break;
                case ChangeType.Inserted:
                    bg = InsertedBrush;
                    break;
                case ChangeType.Modified:
                    bg = ModifiedBrush;
                    break;
                default:
                    bg = UnchangedBrush;
                    break;
            }

            return new DiffLine
            {
                Text = piece.Text ?? string.Empty,
                LineNumber = piece.Position?.ToString() ?? string.Empty,
                LineBg = bg
            };
        }

        private static Brush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        private void LeftScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_syncingScroll)
                return;

            _syncingScroll = true;
            RightScroller.ScrollToVerticalOffset(LeftScroller.VerticalOffset);
            RightScroller.ScrollToHorizontalOffset(LeftScroller.HorizontalOffset);
            _syncingScroll = false;
        }

        private void RightScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_syncingScroll)
                return;

            _syncingScroll = true;
            LeftScroller.ScrollToVerticalOffset(RightScroller.VerticalOffset);
            LeftScroller.ScrollToHorizontalOffset(RightScroller.HorizontalOffset);
            _syncingScroll = false;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
