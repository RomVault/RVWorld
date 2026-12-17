using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using RomVaultAv.Helper;
using RomVaultAv.Models;
using RomVaultAv.ViewModels;
using RomVaultCore;
using RomVaultCore.RvDB;
using System.Diagnostics;
using RVUtils;

namespace RomVaultAv.Controls
{
    public class GameStatusCell : Control
    {
        public static readonly StyledProperty<GameNode?> NodeProperty =
            AvaloniaProperty.Register<GameStatusCell, GameNode?>(nameof(Node));

        public GameNode? Node
        {
            get => GetValue(NodeProperty);
            set => SetValue(NodeProperty, value);
        }

        static GameStatusCell()
        {
            // Repaint whenever the bound node or inherited font size changes.
            AffectsRender<GameStatusCell>(NodeProperty, TextElement.FontSizeProperty);
        }

        public GameStatusCell()
        {
            // Background and text colours come from the theme.
            ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        }

        public override void Render(DrawingContext context) => DrawCell(context);

        /// <summary>
        /// The grid's background: the DataGrid's own brush if it has a visible one, otherwise the theme
        /// background that shows through it (white in Light, dark in Dark, like Dark.dark.bgColor1).
        /// </summary>
        private IBrush GridBackground()
        {
            IBrush? gridBrush = this.FindAncestorOfType<DataGrid>()?.Background;
            if (gridBrush is not null && !(gridBrush is ISolidColorBrush solid && solid.Color.A == 0))
                return gridBrush;

            return ThemeBrush("SystemControlBackgroundAltHighBrush", Brushes.White);
        }

        private IBrush ThemeBrush(string key, IBrush fallback) =>
            this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : fallback;

        /// <summary>
        /// *** Edit your custom drawing here. ***
        /// </summary>
        private void DrawCell(DrawingContext context)
        {
            context.FillRectangle(GridBackground(), new Rect(Bounds.Size));

            GameNode? node = Node;
            if (node is null)
                return;
            RvFile tRvDir = node.gFile;

            IBrush textBrush = ThemeBrush("SystemControlForegroundBaseHighBrush", Brushes.Black);

            //Font drawFont = new Font("Arial", 9);

            int gOff;
            int columnIndex = 0;
            for (int l = 0; l < RepairStatus.DisplayOrder.Length; l++)
            {
                if (l >= 13)
                {
                    columnIndex = l;
                }

                if (tRvDir.DirStatus.Get(RepairStatus.DisplayOrder[l]) <= 0)
                {
                    continue;
                }

                gOff = GameGridViewModel._gameGridColumnXPositions[columnIndex];
                Bitmap? bmg = AssetsHelper.GetBitmap(@"G_" + RepairStatus.DisplayOrder[l]);
                if (bmg != null)
                {
                    context.DrawImage(bmg, new Rect(gOff, 7, 21, 18));
                }
                else
                {
                    Debug.WriteLine("Missing Graphics for " + "G_" + RepairStatus.DisplayOrder[l]);
                }

                columnIndex++;
            }

            columnIndex = 0;
            for (int l = 0; l < RepairStatus.DisplayOrder.Length; l++)
            {
                if (l >= 13)
                {
                    columnIndex = l;
                }

                if (tRvDir.DirStatus.Get(RepairStatus.DisplayOrder[l]) > 0)
                {
                    gOff = GameGridViewModel._gameGridColumnXPositions[columnIndex];
                    string count = tRvDir.DirStatus.Get(RepairStatus.DisplayOrder[l]).ToRvString();

                    var text = new FormattedText(
                        count,
                        System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        new Typeface("Arial"),
                        TextElement.GetFontSize(this),
                        textBrush);
                    context.DrawText(text, new Avalonia.Point(gOff + 22, 8));
                    columnIndex++;
                }
            }

        }
    }
}
