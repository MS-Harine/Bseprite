using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Bseprite.Editing;
using Bseprite.Editing.Actions;
using Bseprite.Models;
using Bseprite.Resources;
using Microsoft.Win32;

namespace Bseprite
{
    // Tilesets panel: load sprite sheets, cut them into tiles, pick tiles to paint with.
    public partial class MainWindow
    {
        private static readonly double[] TilesetZoomLevels = { 1, 2, 3, 4, 6, 8 };

        private TileStamp? _stamp;

        private Tileset? ActiveTileset => TilesetSelector.SelectedItem as Tileset;

        private void InitializeTilesets()
        {
            TilesetSelector.ItemsSource = _document.Tilesets;
            _document.Tilesets.CollectionChanged += OnTilesetsCollectionChanged;
            TilesetViewer.StampPicked += (_, stamp) => SetStamp(stamp);
            UpdateTilesetPanel();
        }

        #region Loading

        private void OnLoadImageClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = Strings.Get("Dialog.OpenImage.Title"),
                Filter = Strings.Get("Dialog.OpenImage.Filter"),
                Multiselect = true,
            };
            if (dialog.ShowDialog(this) != true) return;

            var loaded = new List<Tileset>();
            foreach (var path in dialog.FileNames)
            {
                // Already in the document: just switch to it.
                var existing = _document.Tilesets.FirstOrDefault(t => string.Equals(t.SourcePath, path, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    TilesetSelector.SelectedItem = existing;
                    continue;
                }

                try
                {
                    var image = Tileset.LoadImage(path);
                    // New sheets are cut with the current map grid by default.
                    loaded.Add(new Tileset(path, image, new SliceSettings(_document.GridWidth, _document.GridHeight)));
                }
                catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
                {
                    MessageBox.Show(this, Strings.Format("Error.LoadImage", path, ex.Message),
                        Strings.Get("App.Name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            if (loaded.Count == 0) return;

            // Several files at once = one history step.
            using (_history.BeginTransaction(Strings.Get("Action.AddTileset"), ""))
            {
                foreach (var tileset in loaded)
                    _history.Execute(new AddTilesetAction(_document, tileset));
            }
        }

        private void OnTilesetsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems?.Count > 0)
                TilesetSelector.SelectedItem = e.NewItems[^1];
            else if (TilesetSelector.SelectedItem is null && _document.Tilesets.Count > 0)
                TilesetSelector.SelectedItem = _document.Tilesets[^1];

            // Undo of "add tileset" removes it: drop a stamp that pointed into it.
            if (_stamp is not null && !_document.Tilesets.Contains(_stamp.Tileset))
                SetStamp(null);

            UpdateTilesetPanel();
        }

        #endregion

        #region Active tileset view

        private void OnTilesetSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            TilesetViewer.Tileset = ActiveTileset;
            if (ActiveTileset is { } tileset)
                TilesetViewer.Zoom = FitTilesetZoom(tileset);
            UpdateTilesetPanel();
        }

        private void UpdateTilesetPanel()
        {
            var tileset = ActiveTileset;
            bool hasTileset = tileset is not null;

            TilesetEmptyState.Visibility = hasTileset ? Visibility.Collapsed : Visibility.Visible;
            TilesetScrollViewer.Visibility = hasTileset ? Visibility.Visible : Visibility.Collapsed;
            SlicePanel.Visibility = hasTileset ? Visibility.Visible : Visibility.Collapsed;
            TilesetZoomText.Text = hasTileset ? Strings.Format("Status.Zoom", TilesetViewer.Zoom * 100) : "";

            if (tileset is not null)
            {
                var s = tileset.Slice;
                SliceTileWidthBox.Text = s.TileWidth.ToString();
                SliceTileHeightBox.Text = s.TileHeight.ToString();
                SliceOffsetXBox.Text = s.OffsetX.ToString();
                SliceOffsetYBox.Text = s.OffsetY.ToString();
                SliceSpacingXBox.Text = s.SpacingX.ToString();
                SliceSpacingYBox.Text = s.SpacingY.ToString();
                SliceInfoText.Text = Strings.Format("Tilesets.Slice.Info", tileset.Columns, tileset.Rows, tileset.PixelWidth, tileset.PixelHeight);
            }

            TileSelectionText.Text = !hasTileset ? ""
                : _stamp is not null ? Strings.Format("Tilesets.Selection", _stamp.Columns, _stamp.Rows)
                : Strings.Get("Tilesets.NoSelection");
        }

        // Largest zoom level at which the whole sheet width still fits the panel.
        private double FitTilesetZoom(Tileset tileset)
        {
            double available = TilesetScrollViewer.ViewportWidth > 0 ? TilesetScrollViewer.ViewportWidth : TilesetScrollViewer.ActualWidth - 16;
            if (available <= 0) return 2;
            double best = TilesetZoomLevels[0];
            foreach (var z in TilesetZoomLevels)
                if (tileset.PixelWidth * z <= available) best = z;
            return best;
        }

        private void OnTilesetPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control || ActiveTileset is null) return;

            int index = Array.IndexOf(TilesetZoomLevels, TilesetViewer.Zoom);
            if (index < 0) index = 0;
            index = Math.Clamp(index + (e.Delta > 0 ? 1 : -1), 0, TilesetZoomLevels.Length - 1);
            TilesetViewer.Zoom = TilesetZoomLevels[index];
            TilesetZoomText.Text = Strings.Format("Status.Zoom", TilesetViewer.Zoom * 100);
            e.Handled = true;
        }

        private void SetStamp(TileStamp? stamp)
        {
            _stamp = stamp;
            TilesetViewer.Selection = stamp;
            if (stamp is null) MapOverlay.Clear(); // drop a lingering brush preview
            if (stamp is not null && _tool != EditorTool.Brush)
                SetTool(EditorTool.Brush); // picking a tile means "paint with it"
            UpdateTilesetPanel();
        }

        #endregion

        #region Slice settings (undoable)

        private void OnSliceBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                CommitSlice();
                FocusMap();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                UpdateTilesetPanel(); // discard typed values
                FocusMap();
                e.Handled = true;
            }
        }

        private void OnSliceBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            // Moving between the six boxes shouldn't commit half-typed values one by one.
            if (e.NewFocus is TextBox box && SlicePanel.IsAncestorOf(box)) return;
            CommitSlice();
        }

        private void CommitSlice()
        {
            if (ActiveTileset is not { } tileset) return;

            var parsed = new SliceSettings(
                ParseOr(SliceTileWidthBox.Text, -1), ParseOr(SliceTileHeightBox.Text, -1),
                ParseOr(SliceOffsetXBox.Text, -1), ParseOr(SliceOffsetYBox.Text, -1),
                ParseOr(SliceSpacingXBox.Text, -1), ParseOr(SliceSpacingYBox.Text, -1));

            if (!parsed.IsValid || parsed.TileWidth > tileset.PixelWidth || parsed.TileHeight > tileset.PixelHeight)
            {
                UpdateTilesetPanel(); // invalid: restore current values
                return;
            }

            if (parsed == tileset.Slice) return;

            _history.Execute(new PropertyChangeAction<SliceSettings>(
                Strings.Get("Action.SliceTileset"), tileset.Slice, parsed,
                value => ApplySlice(tileset, value), glyph: ""));
        }

        private void ApplySlice(Tileset tileset, SliceSettings slice)
        {
            tileset.Slice = slice;
            // A picked stamp is expressed in columns/rows of the old slicing: drop it.
            if (ReferenceEquals(_stamp?.Tileset, tileset)) SetStamp(null);
            UpdateTilesetPanel();
        }

        private static int ParseOr(string text, int fallback) =>
            int.TryParse(text.Trim(), out int value) && value <= 4096 ? value : fallback;

        #endregion
    }
}
