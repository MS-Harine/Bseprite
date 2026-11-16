using System.Windows;
using System.Windows.Media;
using Bseprite.Models;

namespace Bseprite.Controls
{
    // The map is drawn as three stacked layers so mouse-move feedback (overlay) doesn't
    // force the (potentially large) tile layer to re-render.

    /// <summary>Draws every placed tile of a document, in drawing order.</summary>
    public sealed class TileLayer : FrameworkElement
    {
        private TileMapDocument? _document;

        public TileLayer()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            IsHitTestVisible = false;
        }

        public TileMapDocument? Document
        {
            get => _document;
            set
            {
                if (_document is not null) _document.TilesChanged -= OnTilesChanged;
                _document = value;
                if (_document is not null) _document.TilesChanged += OnTilesChanged;
                InvalidateVisual();
            }
        }

        private void OnTilesChanged(object? sender, EventArgs e) => InvalidateVisual();

        protected override void OnRender(DrawingContext dc)
        {
            if (_document is null) return;
            foreach (var tile in _document.Tiles)
            {
                if (!tile.IsVisible) continue;
                foreach (var cell in tile.Cells)
                    dc.DrawImage(tile.Tileset.GetCrop(cell.Source),
                        new Rect(tile.X + cell.OffsetX, tile.Y + cell.OffsetY, cell.Source.Width, cell.Source.Height));
            }
        }
    }

    /// <summary>
    /// Map grid: faint lines along cell edges plus a dot at every grid intersection.
    /// Drawn in map coordinates (so it pans/zooms with the map and follows the grid size);
    /// line width and dot size are kept constant on screen via <see cref="Zoom"/>.
    /// </summary>
    public sealed class GridLayer : FrameworkElement
    {
        public static readonly DependencyProperty CellWidthProperty = DependencyProperty.Register(
            nameof(CellWidth), typeof(int), typeof(GridLayer), new FrameworkPropertyMetadata(32, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty CellHeightProperty = DependencyProperty.Register(
            nameof(CellHeight), typeof(int), typeof(GridLayer), new FrameworkPropertyMetadata(32, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
            nameof(Zoom), typeof(double), typeof(GridLayer), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty DotBrushProperty = DependencyProperty.Register(
            nameof(DotBrush), typeof(Brush), typeof(GridLayer), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Brush LineBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x30, 0x80, 0x80, 0x80)));

        /// <summary>Dot radius in screen pixels.</summary>
        private const double DotRadius = 1.1;

        public GridLayer()
        {
            IsHitTestVisible = false;
            // Theme-dependent dot colour (ThemeService swaps the resource on light/dark changes).
            SetResourceReference(DotBrushProperty, "CanvasGridDotBrush");
        }

        public int CellWidth { get => (int)GetValue(CellWidthProperty); set => SetValue(CellWidthProperty, value); }
        public int CellHeight { get => (int)GetValue(CellHeightProperty); set => SetValue(CellHeightProperty, value); }
        public double Zoom { get => (double)GetValue(ZoomProperty); set => SetValue(ZoomProperty, value); }
        public Brush? DotBrush { get => (Brush?)GetValue(DotBrushProperty); set => SetValue(DotBrushProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            int cw = CellWidth, ch = CellHeight;
            double zoom = Zoom;
            // Skip when cells would be too small on screen to be useful.
            if (cw <= 0 || ch <= 0 || cw * zoom < 6 || ch * zoom < 6) return;

            var lines = new StreamGeometry();
            using (var ctx = lines.Open())
            {
                for (double x = 0; x <= w; x += cw)
                {
                    ctx.BeginFigure(new Point(x, 0), false, false);
                    ctx.LineTo(new Point(x, h), true, false);
                }
                for (double y = 0; y <= h; y += ch)
                {
                    ctx.BeginFigure(new Point(0, y), false, false);
                    ctx.LineTo(new Point(w, y), true, false);
                }
            }
            lines.Freeze();
            dc.DrawGeometry(null, new Pen(LineBrush, 1 / zoom), lines);

            // Intersection dots: one dot per cell, tiled by the GPU instead of drawing each dot.
            // The dot sits at the tile centre and the brush is shifted by half a cell, so dots land
            // exactly on the cell corners (0,0), (cw,0), (0,ch), ...
            if (DotBrush is { } dotBrush)
            {
                double r = DotRadius / zoom;
                var tile = new DrawingGroup();
                tile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, cw, ch))));
                tile.Children.Add(new GeometryDrawing(dotBrush, null, new EllipseGeometry(new Point(cw / 2.0, ch / 2.0), r, r)));

                var dots = new DrawingBrush(tile)
                {
                    TileMode = TileMode.Tile,
                    Viewport = new Rect(0, 0, cw, ch),
                    ViewportUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(0, 0, cw, ch),
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Transform = new TranslateTransform(-cw / 2.0, -ch / 2.0),
                };
                dots.Freeze();
                dc.DrawRectangle(dots, null, new Rect(0, 0, w, h));
            }
        }

        private static T Freeze<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }

    /// <summary>
    /// Feedback drawn above the map: selected objects, the selection marquee, and hover previews
    /// (the stamp to be placed, or the area the eraser would clear).
    /// </summary>
    public sealed class MapOverlayLayer : FrameworkElement
    {
        private TileStamp? _stamp;
        private Point _stampOrigin;
        private Rect? _eraseRect;
        private IReadOnlyCollection<PlacedTile> _selection = Array.Empty<PlacedTile>();
        private Rect? _marquee;
        private double _zoom = 1;

        public MapOverlayLayer()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            IsHitTestVisible = false;
        }

        public double Zoom
        {
            get => _zoom;
            set { _zoom = value; InvalidateVisual(); }
        }

        public void ShowStamp(TileStamp stamp, int x, int y)
        {
            _stamp = stamp;
            _stampOrigin = new Point(x, y);
            _eraseRect = null;
            InvalidateVisual();
        }

        public void ShowEraser(Rect rect)
        {
            _stamp = null;
            _eraseRect = rect;
            InvalidateVisual();
        }

        /// <summary>Hides the hover preview (selection and marquee stay).</summary>
        public void Clear()
        {
            if (_stamp is null && _eraseRect is null) return;
            _stamp = null;
            _eraseRect = null;
            InvalidateVisual();
        }

        public void SetSelection(IReadOnlyCollection<PlacedTile> selection)
        {
            _selection = selection;
            InvalidateVisual();
        }

        public void SetMarquee(Rect? marquee)
        {
            _marquee = marquee;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            var accent = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DeepSkyBlue;

            // Selected objects: tinted fill + outline per object.
            if (_selection.Count > 0)
            {
                var selFill = accent.Clone();
                selFill.Opacity = 0.18;
                var selPen = new Pen(accent, 2 / _zoom);
                foreach (var tile in _selection)
                    dc.DrawRectangle(selFill, selPen, tile.Bounds);
            }

            if (_marquee is { } marquee)
            {
                var fill = accent.Clone();
                fill.Opacity = 0.12;
                dc.DrawRectangle(fill, new Pen(accent, 1 / _zoom) { DashStyle = new DashStyle(new[] { 4.0, 2.0 }, 0) }, marquee);
            }

            if (_stamp is { } stamp)
            {
                dc.PushOpacity(0.6);
                foreach (var cell in stamp.CreateCells())
                {
                    var source = cell.Source;
                    if (source.X + source.Width > stamp.Tileset.PixelWidth || source.Y + source.Height > stamp.Tileset.PixelHeight) continue;
                    dc.DrawImage(stamp.Tileset.GetCrop(source),
                        new Rect(_stampOrigin.X + cell.OffsetX, _stampOrigin.Y + cell.OffsetY, source.Width, source.Height));
                }
                dc.Pop();
                dc.DrawRectangle(null, new Pen(accent, 1.5 / _zoom),
                    new Rect(_stampOrigin.X, _stampOrigin.Y, stamp.PixelWidth, stamp.PixelHeight));
            }
            else if (_eraseRect is { } rect)
            {
                var critical = TryFindResource("SystemFillColorCriticalBrush") as Brush ?? Brushes.Red;
                var fill = critical.Clone();
                fill.Opacity = 0.25;
                dc.DrawRectangle(fill, new Pen(critical, 1.5 / _zoom), rect);
            }
        }
    }
}
