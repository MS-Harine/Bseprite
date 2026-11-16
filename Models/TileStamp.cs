namespace Bseprite.Models
{
    /// <summary>
    /// A block of tiles picked in the tileset panel (1×1 for a single click, larger for a drag).
    /// Placed on the map as one object whose top-left lands on the target cell.
    /// </summary>
    public sealed record TileStamp(Tileset Tileset, int Column, int Row, int Columns, int Rows)
    {
        /// <summary>The stamp's tiles with their offsets (map pixels) from the top-left.</summary>
        public IReadOnlyList<TileCell> CreateCells()
        {
            var slice = Tileset.Slice;
            var cells = new List<TileCell>(Columns * Rows);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                    cells.Add(new TileCell(Tileset.GetTileRect(Column + c, Row + r), c * slice.TileWidth, r * slice.TileHeight));
            return cells;
        }

        public int PixelWidth => Columns * Tileset.Slice.TileWidth;
        public int PixelHeight => Rows * Tileset.Slice.TileHeight;
    }
}
