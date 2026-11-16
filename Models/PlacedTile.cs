using System.Windows;

namespace Bseprite.Models
{
    /// <summary>One tile of a placed object: a source rectangle and its offset inside the object.</summary>
    public readonly record struct TileCell(Int32Rect Source, int OffsetX, int OffsetY);

    /// <summary>
    /// An object on the map. A stamp picked as a block of tiles in the tileset panel is placed as
    /// ONE object (selected, erased and deleted as a whole); a single tile is an object with one cell.
    /// Source rectangles are stored (not columns/rows) so later slice changes don't alter placed objects.
    /// </summary>
    public sealed class PlacedTile
    {
        public PlacedTile(Tileset tileset, IReadOnlyList<TileCell> cells, int x, int y)
        {
            if (cells.Count == 0) throw new ArgumentException("An object needs at least one cell.", nameof(cells));
            Tileset = tileset;
            Cells = cells;
            X = x;
            Y = y;
            Width = cells.Max(c => c.OffsetX + c.Source.Width);
            Height = cells.Max(c => c.OffsetY + c.Source.Height);
        }

        public Tileset Tileset { get; }

        /// <summary>Hidden objects are not drawn and can't be hit on the map (still listed in the Layers panel).</summary>
        public bool IsVisible { get; internal set; } = true;
        public IReadOnlyList<TileCell> Cells { get; }
        /// <summary>Map position of the top-left corner. Changed only through <see cref="TileMapDocument.MoveTiles"/>.</summary>
        public int X { get; internal set; }
        public int Y { get; internal set; }

        /// <summary>Size of the object's bounding box in map pixels.</summary>
        public int Width { get; }
        public int Height { get; }

        public Rect Bounds => new(X, Y, Width, Height);

        public bool Contains(Point p) => p.X >= X && p.X < X + Width && p.Y >= Y && p.Y < Y + Height;

        /// <summary>True when the object overlaps the rectangle by a positive area (touching edges don't count).</summary>
        public bool IntersectsWith(Rect rect) =>
            X < rect.Right && X + Width > rect.Left && Y < rect.Bottom && Y + Height > rect.Top;

        /// <summary>True when placing these cells at (x, y) would produce an identical object.</summary>
        public bool IsSameAs(Tileset tileset, IReadOnlyList<TileCell> cells, int x, int y) =>
            ReferenceEquals(Tileset, tileset) && X == x && Y == y && Cells.SequenceEqual(cells);
    }
}
