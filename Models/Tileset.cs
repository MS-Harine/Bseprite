using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Bseprite.Models
{
    /// <summary>A loaded sprite sheet plus the settings used to cut it into tiles.</summary>
    public sealed class Tileset : INotifyPropertyChanged
    {
        private readonly Dictionary<Int32Rect, BitmapSource> _crops = new();
        private SliceSettings _slice;

        public Tileset(string sourcePath, BitmapSource image, SliceSettings slice)
        {
            SourcePath = sourcePath;
            Name = Path.GetFileName(sourcePath);
            Image = image;
            _slice = slice;
        }

        public Guid Id { get; } = Guid.NewGuid();
        public string Name { get; }
        public string SourcePath { get; }
        public BitmapSource Image { get; }

        public int PixelWidth => Image.PixelWidth;
        public int PixelHeight => Image.PixelHeight;

        public SliceSettings Slice
        {
            get => _slice;
            set
            {
                if (_slice == value) return;
                _slice = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Columns));
                OnPropertyChanged(nameof(Rows));
            }
        }

        /// <summary>Number of whole tiles horizontally with the current slice settings.</summary>
        public int Columns => CountTiles(PixelWidth, _slice.OffsetX, _slice.TileWidth, _slice.SpacingX);

        /// <summary>Number of whole tiles vertically with the current slice settings.</summary>
        public int Rows => CountTiles(PixelHeight, _slice.OffsetY, _slice.TileHeight, _slice.SpacingY);

        /// <summary>Source rectangle (image pixels) of the tile at (column, row).</summary>
        public Int32Rect GetTileRect(int column, int row) => new(
            _slice.OffsetX + column * (_slice.TileWidth + _slice.SpacingX),
            _slice.OffsetY + row * (_slice.TileHeight + _slice.SpacingY),
            _slice.TileWidth,
            _slice.TileHeight);

        /// <summary>Finds the tile under an image-pixel position (positions in spacing/margins miss).</summary>
        public bool TryGetTileAt(Point imagePoint, out int column, out int row, bool clamp = false)
        {
            column = row = -1;
            if (!_slice.IsValid || Columns == 0 || Rows == 0) return false;

            double stepX = _slice.TileWidth + _slice.SpacingX;
            double stepY = _slice.TileHeight + _slice.SpacingY;
            int c = (int)Math.Floor((imagePoint.X - _slice.OffsetX) / stepX);
            int r = (int)Math.Floor((imagePoint.Y - _slice.OffsetY) / stepY);

            if (clamp)
            {
                column = Math.Clamp(c, 0, Columns - 1);
                row = Math.Clamp(r, 0, Rows - 1);
                return true;
            }

            if (c < 0 || r < 0 || c >= Columns || r >= Rows) return false;
            var rect = GetTileRect(c, r);
            if (imagePoint.X >= rect.X + rect.Width || imagePoint.Y >= rect.Y + rect.Height) return false; // in spacing

            column = c;
            row = r;
            return true;
        }

        /// <summary>Cached, frozen crop of the source image (used for drawing placed tiles).</summary>
        public BitmapSource GetCrop(Int32Rect source)
        {
            if (!_crops.TryGetValue(source, out var crop))
            {
                crop = new CroppedBitmap(Image, source);
                crop.Freeze();
                _crops[source] = crop;
            }
            return crop;
        }

        public override string ToString() => Name;

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private static int CountTiles(int imageSize, int offset, int tileSize, int spacing)
        {
            if (tileSize <= 0 || spacing < 0 || offset < 0) return 0;
            int available = imageSize - offset;
            if (available < tileSize) return 0;
            return (available + spacing) / (tileSize + spacing);
        }

        /// <summary>Loads an image file fully into memory (the file is not kept open).</summary>
        public static BitmapSource LoadImage(string path)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
