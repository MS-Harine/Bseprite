namespace Bseprite.Models
{
    /// <summary>
    /// How a sprite sheet is cut into tiles (all values in source-image pixels).
    /// Offset = margin before the first tile; Spacing = gap between neighbouring tiles.
    /// </summary>
    public readonly record struct SliceSettings(
        int TileWidth, int TileHeight,
        int OffsetX = 0, int OffsetY = 0,
        int SpacingX = 0, int SpacingY = 0)
    {
        public bool IsValid =>
            TileWidth > 0 && TileHeight > 0 &&
            OffsetX >= 0 && OffsetY >= 0 &&
            SpacingX >= 0 && SpacingY >= 0;
    }
}
