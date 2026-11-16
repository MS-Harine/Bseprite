using System.Collections.ObjectModel;
using System.Windows;

namespace Bseprite.Models
{
    /// <summary>
    /// One open map (save format ver.2). Tiles are kept in drawing order: later tiles are drawn on top.
    /// Mutate only through edit actions so every change is undoable.
    /// </summary>
    public sealed class TileMapDocument
    {
        private readonly List<PlacedTile> _tiles = new();

        public int GridWidth { get; set; } = 32;
        public int GridHeight { get; set; } = 32;

        public ObservableCollection<Tileset> Tilesets { get; } = new();

        public IReadOnlyList<PlacedTile> Tiles => _tiles;

        /// <summary>Raised when objects are added, removed, moved or shown/hidden.</summary>
        public event EventHandler? TilesChanged;

        /// <summary>Raised (after <see cref="TilesChanged"/>) when objects change position.</summary>
        public event EventHandler? TilesMoved;

        public void InsertTile(int index, PlacedTile tile)
        {
            _tiles.Insert(index, tile);
            TilesChanged?.Invoke(this, EventArgs.Empty);
        }

        public void RemoveTileAt(int index)
        {
            _tiles.RemoveAt(index);
            TilesChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Moves several objects at once (one change notification).</summary>
        public void MoveTiles(IEnumerable<(PlacedTile Tile, int X, int Y)> moves)
        {
            foreach (var (tile, x, y) in moves)
            {
                tile.X = x;
                tile.Y = y;
            }
            TilesChanged?.Invoke(this, EventArgs.Empty);
            TilesMoved?.Invoke(this, EventArgs.Empty);
        }

        public void SetVisible(PlacedTile tile, bool visible)
        {
            if (tile.IsVisible == visible) return;
            tile.IsVisible = visible;
            TilesChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Z order of an object: its index in drawing order (0 = bottom).</summary>
        public int IndexOf(PlacedTile tile) => _tiles.IndexOf(tile);

        // Map hit tests only see visible objects (hidden ones are reachable from the Layers panel).

        /// <summary>Visible objects covering a map pixel, bottom to top.</summary>
        public IEnumerable<PlacedTile> TilesAt(Point p) => _tiles.Where(t => t.IsVisible && t.Contains(p));

        /// <summary>The top-most visible object covering a map pixel, if any.</summary>
        public PlacedTile? TopTileAt(Point p) => _tiles.LastOrDefault(t => t.IsVisible && t.Contains(p));

        /// <summary>The top-most object whose top-left corner is exactly at (x, y), if any.</summary>
        public PlacedTile? TopTileAt(int x, int y) => _tiles.LastOrDefault(t => t.X == x && t.Y == y);

        /// <summary>Visible objects whose bounds intersect a map rectangle, bottom to top.</summary>
        public IEnumerable<PlacedTile> TilesIn(Rect rect) => _tiles.Where(t => t.IsVisible && t.IntersectsWith(rect));

        /// <summary>All objects (visible or not) overlapping a map rectangle, bottom to top.</summary>
        public IEnumerable<PlacedTile> StackIn(Rect rect) => _tiles.Where(t => t.IntersectsWith(rect));
    }
}
