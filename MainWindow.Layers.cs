using System.Windows;
using System.Windows.Controls;
using Bseprite.Editing.Actions;
using Bseprite.Models;
using Bseprite.Resources;
using Bseprite.Views;

namespace Bseprite
{
    // Layers panel: the z-ordered stack of objects overlapping the current selection.
    //
    // The listed area ("anchor") is fixed when the selection is made on the map, so picking rows
    // (which changes the selection) doesn't change which objects are listed.
    public partial class MainWindow
    {
        private Rect? _layerAnchor;
        private bool _syncingLayerList;

        private void InitializeLayers()
        {
            // Subscribed after InitializeSelection, so the selection is pruned before the list refreshes.
            _document.TilesChanged += (_, _) => RefreshLayers();
            RefreshLayers();
        }

        /// <summary>Re-anchors the listed area to the current selection (call on map-driven selection changes).</summary>
        private void AnchorLayersToSelection()
        {
            if (_selection.Count == 0)
            {
                _layerAnchor = null;
            }
            else
            {
                var bounds = _selection[0].Bounds;
                foreach (var t in _selection.Skip(1)) bounds.Union(t.Bounds);
                _layerAnchor = bounds;
            }
            RefreshLayers();
        }

        private void RefreshLayers()
        {
            List<LayerItem> items = new();
            if (_layerAnchor is { } anchor)
            {
                // Top-most first, like Photoshop's layer list.
                items = _document.StackIn(anchor)
                    .Select(t => new LayerItem(t, _document.IndexOf(t)))
                    .OrderByDescending(i => i.ZIndex)
                    .ToList();
            }

            _syncingLayerList = true;
            try
            {
                LayerListView.ItemsSource = items;
                LayerListView.SelectedItems.Clear();
                foreach (var item in items.Where(i => _selection.Contains(i.Tile)))
                    LayerListView.SelectedItems.Add(item);
            }
            finally
            {
                _syncingLayerList = false;
            }

            bool any = items.Count > 0;
            LayerEmptyState.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            LayerListView.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            LayersHeaderText.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            LayersHeaderText.Text = Strings.Format("Layers.Header", items.Count);
        }

        // Row selection (click, Ctrl/Shift+click) drives the map selection; the listed area stays.
        private void OnLayerListSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingLayerList) return;
            _selection.Clear();
            _selection.AddRange(LayerListView.SelectedItems.Cast<LayerItem>()
                .OrderBy(i => i.ZIndex).Select(i => i.Tile));
            OnSelectionChanged(reanchorLayers: false);
        }

        private void OnLayerVisibilityClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not LayerItem item) return;
            _history.Execute(new SetTileVisibilityAction(_document, item.Tile, !item.Tile.IsVisible));
        }

        private void OnDeleteLayerClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not LayerItem item) return;
            if (_document.IndexOf(item.Tile) < 0) return;

            using (_history.BeginTransaction(Strings.Get("Action.DeleteTiles"), ""))
                _history.Execute(new RemoveTileAction(_document, item.Tile));
        }
    }
}
