using System.Windows;
using System.Windows.Media;
using Bseprite.Models;
using Bseprite.Resources;

namespace Bseprite.Views
{
    /// <summary>One row of the Layers panel: an object in the stack under the current selection.</summary>
    public sealed class LayerItem
    {
        public LayerItem(PlacedTile tile, int zIndex)
        {
            Tile = tile;
            ZIndex = zIndex;
            Title = tile.Cells.Count == 1
                ? Strings.Get("Layers.Item.Single")
                : Strings.Format("Layers.Item.Group", tile.Cells.Count);
            Detail = Strings.Format("Layers.Item.Detail", zIndex, tile.X, tile.Y, tile.Tileset.Name);
            Thumbnail = CreateThumbnail(tile);
        }

        public PlacedTile Tile { get; }
        public int ZIndex { get; }
        public string Title { get; }
        public string Detail { get; }
        public ImageSource Thumbnail { get; }
        public bool IsVisible => Tile.IsVisible;

        /// <summary>Segoe Fluent Icons: eye when visible, crossed eye when hidden.</summary>
        public string VisibilityGlyph => Tile.IsVisible ? "" : "";

        // Vector composition of the object's cells; the Image scales it to the thumbnail box.
        private static ImageSource CreateThumbnail(PlacedTile tile)
        {
            var group = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.NearestNeighbor);
            foreach (var cell in tile.Cells)
            {
                group.Children.Add(new ImageDrawing(tile.Tileset.GetCrop(cell.Source),
                    new Rect(cell.OffsetX, cell.OffsetY, cell.Source.Width, cell.Source.Height)));
            }
            var image = new DrawingImage(group);
            image.Freeze();
            return image;
        }
    }
}
