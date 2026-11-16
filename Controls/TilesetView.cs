using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Bseprite.Models;

namespace Bseprite.Controls
{
    /// <summary>
    /// Draws a tileset image with its slice grid and lets the user pick a tile (click)
    /// or a block of tiles (drag). Rendered directly for speed with large sheets.
    /// </summary>
    public sealed class TilesetView : FrameworkElement
    {
        public static readonly DependencyProperty TilesetProperty = DependencyProperty.Register(
            nameof(Tileset), typeof(Tileset), typeof(TilesetView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnTilesetChanged));

        public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
            nameof(Zoom), typeof(double), typeof(TilesetView),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty SelectionProperty = DependencyProperty.Register(
            nameof(Selection), typeof(TileStamp), typeof(TilesetView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Brush CheckerBrush = CreateCheckerBrush();
        private static readonly Pen GridPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromArgb(0x66, 0x80, 0x80, 0x80))), 1));

        private (int Column, int Row)? _hover;
        private (int Column, int Row)? _dragAnchor;
        private TileStamp? _dragPreview;

        public TilesetView()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            SnapsToDevicePixels = true;
            Cursor = Cursors.Hand;
            // Focusable so Esc can target the tileset panel (clear pick / cancel drag).
            Focusable = true;
            FocusVisualStyle = null;
        }

        public Tileset? Tileset
        {
            get => (Tileset?)GetValue(TilesetProperty);
            set => SetValue(TilesetProperty, value);
        }

        public double Zoom
        {
            get => (double)GetValue(ZoomProperty);
            set => SetValue(ZoomProperty, value);
        }

        /// <summary>The currently picked stamp (shown highlighted when it belongs to this tileset).</summary>
        public TileStamp? Selection
        {
            get => (TileStamp?)GetValue(SelectionProperty);
            set => SetValue(SelectionProperty, value);
        }

        /// <summary>Raised when the user finishes picking a tile or block of tiles.</summary>
        public event EventHandler<TileStamp>? StampPicked;

        private static void OnTilesetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var view = (TilesetView)d;
            if (e.OldValue is Tileset oldSet) oldSet.PropertyChanged -= view.OnTilesetPropertyChanged;
            if (e.NewValue is Tileset newSet) newSet.PropertyChanged += view.OnTilesetPropertyChanged;
            view._hover = null;
            view._dragAnchor = null;
            view._dragPreview = null;
        }

        private void OnTilesetPropertyChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

        protected override Size MeasureOverride(Size availableSize) =>
            Tileset is { } t ? new Size(t.PixelWidth * Zoom, t.PixelHeight * Zoom) : new Size(0, 0);

        protected override void OnRender(DrawingContext dc)
        {
            if (Tileset is not { } tileset) return;
            double z = Zoom;
            var bounds = new Rect(0, 0, tileset.PixelWidth * z, tileset.PixelHeight * z);

            dc.DrawRectangle(CheckerBrush, null, bounds);
            dc.DrawImage(tileset.Image, bounds);

            // Slice grid: outline of every tile cell.
            if (tileset.Slice.IsValid && tileset.Columns > 0 && tileset.Rows > 0)
            {
                var geometry = new StreamGeometry();
                using (var ctx = geometry.Open())
                {
                    for (int r = 0; r < tileset.Rows; r++)
                        for (int c = 0; c < tileset.Columns; c++)
                            AddRect(ctx, Scale(tileset.GetTileRect(c, r), z));
                }
                geometry.Freeze();
                dc.DrawGeometry(null, GridPen, geometry);
            }

            var accent = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DeepSkyBlue;

            if (_hover is { } h && _dragAnchor is null)
            {
                var hoverRect = Scale(tileset.GetTileRect(h.Column, h.Row), z);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), new Pen(accent, 1), hoverRect);
            }

            var stamp = _dragPreview ?? (ReferenceEquals(Selection?.Tileset, tileset) ? Selection : null);
            if (stamp is not null)
            {
                var first = tileset.GetTileRect(stamp.Column, stamp.Row);
                var last = tileset.GetTileRect(stamp.Column + stamp.Columns - 1, stamp.Row + stamp.Rows - 1);
                var rect = new Rect(first.X * z, first.Y * z, (last.X + last.Width - first.X) * z, (last.Y + last.Height - first.Y) * z);
                var fill = accent.Clone();
                fill.Opacity = 0.3;
                dc.DrawRectangle(fill, new Pen(accent, 2), rect);
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            if (Tileset is not { } tileset) return;
            if (!tileset.TryGetTileAt(ToImage(e.GetPosition(this)), out int c, out int r)) return;

            _dragAnchor = (c, r);
            _dragPreview = new TileStamp(tileset, c, r, 1, 1);
            CaptureMouse();
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Tileset is not { } tileset) return;
            var p = ToImage(e.GetPosition(this));

            if (_dragAnchor is { } a)
            {
                tileset.TryGetTileAt(p, out int c, out int r, clamp: true);
                _dragPreview = new TileStamp(tileset,
                    Math.Min(a.Column, c), Math.Min(a.Row, r),
                    Math.Abs(c - a.Column) + 1, Math.Abs(r - a.Row) + 1);
                InvalidateVisual();
                return;
            }

            (int, int)? hover = tileset.TryGetTileAt(p, out int hc, out int hr) ? (hc, hr) : null;
            if (hover != _hover)
            {
                _hover = hover;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (_dragAnchor is null) return;
            // Take the result before releasing capture: ReleaseMouseCapture raises
            // OnLostMouseCapture synchronously, which clears the drag state.
            var picked = _dragPreview;
            _dragAnchor = null;
            _dragPreview = null;
            ReleaseMouseCapture();
            InvalidateVisual();
            if (picked is not null) StampPicked?.Invoke(this, picked);
        }

        /// <summary>Cancels a pick drag in progress. Returns false if there was none.</summary>
        public bool CancelDrag()
        {
            if (_dragAnchor is null) return false;
            _dragAnchor = null;
            _dragPreview = null;
            ReleaseMouseCapture();
            InvalidateVisual();
            return true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            // Capture lost mid-drag (e.g. Alt+Tab): cancel the pick.
            if (_dragAnchor is not null && e.LeftButton != MouseButtonState.Pressed)
            {
                _dragAnchor = null;
                _dragPreview = null;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (_hover is null) return;
            _hover = null;
            InvalidateVisual();
        }

        private Point ToImage(Point p) => new(p.X / Zoom, p.Y / Zoom);

        private static Rect Scale(Int32Rect r, double z) => new(r.X * z, r.Y * z, r.Width * z, r.Height * z);

        private static void AddRect(StreamGeometryContext ctx, Rect r)
        {
            ctx.BeginFigure(r.TopLeft, false, true);
            ctx.LineTo(r.TopRight, true, false);
            ctx.LineTo(r.BottomRight, true, false);
            ctx.LineTo(r.BottomLeft, true, false);
        }

        private static Brush CreateCheckerBrush()
        {
            // Transparency checkerboard (neutral gray overlay so it works on light and dark panels).
            var squares = new GeometryGroup();
            squares.Children.Add(new RectangleGeometry(new Rect(0, 0, 8, 8)));
            squares.Children.Add(new RectangleGeometry(new Rect(8, 8, 8, 8)));
            var brush = new DrawingBrush(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0x28, 0x80, 0x80, 0x80)), null, squares))
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 16, 16),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 16, 16),
                ViewboxUnits = BrushMappingMode.Absolute,
            };
            brush.Freeze();
            return brush;
        }

        private static T Freeze<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
