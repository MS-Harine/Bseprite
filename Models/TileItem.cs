using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Text.Json.Serialization;

namespace Bseprite.Models
{
    public class TileItem
    {
        public int SourceX { get; set; }
        public int SourceY { get; set; }
        public int SourceWidth { get; set; }
        public int SourceHeight { get; set; }

        public double CanvasX { get; set; }
        public double CanvasY { get; set; }
        public int ZIndex { get; set; }

        public string? ImagePath { get; set; }

        [JsonIgnore]
        public FrameworkElement? VisualElement { get; set; }

        [JsonIgnore]
        public BitmapImage? PreviewSource { get; set; }

        [JsonIgnore]
        public Thickness PreviewMargin => new Thickness(-SourceX, -SourceY, 0, 0);

        [JsonIgnore]
        public string DisplayName => $"Tile ({SourceX}, {SourceY})";

        [JsonIgnore]
        public string DisplayPosition => $"Pos: {CanvasX:F0}, {CanvasY:F0}";
    }
}