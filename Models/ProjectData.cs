using System.Collections.Generic;

namespace Bseprite.Models
{
    public class ProjectData
    {
        public List<string> ImagePaths { get; set; } = new List<string>();
        public int TileWidth { get; set; } = 32;
        public int TileHeight { get; set; } = 32;
        public List<TileItem> PlacedTiles { get; set; } = new List<TileItem>();
        
        // Backwards compatibility for single image if needed, but we'll migrate
        public string? ImagePath { get; set; }
    }
}