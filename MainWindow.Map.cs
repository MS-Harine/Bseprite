using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Bseprite.Editing.Actions;
using Bseprite.Models;
using Bseprite.Resources;
using Bseprite.Services;

namespace Bseprite
{
    public enum EditorTool
    {
        Brush,
        Eraser,
        Select,
    }

    // Map editing: tools, painting/erasing strokes, zoom and pan. (Select tool: MainWindow.Selection.cs)
    public partial class MainWindow
    {
        private static readonly double[] MapZoomLevels = { 0.25, 0.5, 1, 2, 3, 4, 6, 8, 12, 16 };

        private readonly TileMapDocument _document = new();

        private EditorTool _tool = EditorTool.Brush;

        // Current stroke (one mouse drag = one history step).
        private IDisposable? _strokeTransaction;
        private Point _strokeAnchor;
        private Point _lastStrokePoint;
        private readonly HashSet<(int X, int Y)> _strokeStamps = new();

        // Panning: middle-drag, or hold the pan key (default Space) + left-drag.
        private bool _panning;
        private MouseButton _panButton;
        private Point _panStart;
        private Point _panStartOffset;
        private bool _panKeyHeld;

        private double MapZoom => MapScale.ScaleX;

        private void InitializeMap()
        {
            MapTiles.Document = _document;
            InitializeSelection();
            InitializeLayers();
            SetMapZoom(1);
            SetTool(EditorTool.Brush);

            UpdateShortcutHints();
            AppSettings.Changed += OnAppSettingsChanged;
            Closed += (_, _) => AppSettings.Changed -= OnAppSettingsChanged;
        }

        private void OnAppSettingsChanged(object? sender, EventArgs e) => UpdateShortcutHints();

        // Tooltips and menu hints show the user's current keys.
        private void UpdateShortcutHints()
        {
            string Key(ShortcutAction a) => Shortcuts.DisplayName(Shortcuts.Get(a));
            DrawModeButton.ToolTip = Strings.Format("Toolbar.Brush.ToolTip", Key(ShortcutAction.Brush));
            EraserModeButton.ToolTip = Strings.Format("Toolbar.Eraser.ToolTip", Key(ShortcutAction.Eraser));
            SelectModeButton.ToolTip = Strings.Format("Toolbar.Select.ToolTip", Key(ShortcutAction.Select));
            BrushMenuItem.InputGestureText = Key(ShortcutAction.Brush);
            EraserMenuItem.InputGestureText = Key(ShortcutAction.Eraser);
            SelectMenuItem.InputGestureText = Key(ShortcutAction.Select);
        }

        #region Tools

        private void OnToolButtonClick(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, DrawModeButton)) SetTool(EditorTool.Brush);
            else if (ReferenceEquals(sender, EraserModeButton)) SetTool(EditorTool.Eraser);
            else if (ReferenceEquals(sender, SelectModeButton)) SetTool(EditorTool.Select);
        }

        private void OnToolMenuClick(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, BrushMenuItem)) SetTool(EditorTool.Brush);
            else if (ReferenceEquals(sender, EraserMenuItem)) SetTool(EditorTool.Eraser);
            else if (ReferenceEquals(sender, SelectMenuItem)) SetTool(EditorTool.Select);
        }

        private void SetTool(EditorTool tool)
        {
            _tool = tool;
            DrawModeButton.IsChecked = tool == EditorTool.Brush;
            EraserModeButton.IsChecked = tool == EditorTool.Eraser;
            SelectModeButton.IsChecked = tool == EditorTool.Select;
            if (!_panKeyHeld) MapSurface.Cursor = null;
            StatusToolText.Text = Strings.Get(tool switch
            {
                EditorTool.Eraser => "Tool.Eraser",
                EditorTool.Select => "Tool.Select",
                _ => "Tool.Brush",
            });
            MapOverlay.Clear();
        }

        // Tool keys (default B / E / V, configurable in Settings); ignored while typing in a text field.
        private bool HandleToolShortcut(KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.None || IsTextInputFocused()) return false;
            switch (Shortcuts.Find(e.Key))
            {
                case ShortcutAction.Brush: SetTool(EditorTool.Brush); return true;
                case ShortcutAction.Eraser: SetTool(EditorTool.Eraser); return true;
                case ShortcutAction.Select: SetTool(EditorTool.Select); return true;
                default: return false;
            }
        }

        private static bool IsTextInputFocused() =>
            Keyboard.FocusedElement is TextBoxBase or System.Windows.Controls.ComboBox;

        // Pan key (default Space): held → hand cursor over the map; left-drag pans.
        // Handled even when a button or list has focus, so Space doesn't also "click" it.
        private bool HandlePanKeyDown(KeyEventArgs e)
        {
            if (e.Key != Shortcuts.Get(ShortcutAction.Pan) || Keyboard.Modifiers != ModifierKeys.None || IsTextInputFocused())
                return false;
            if (!_panKeyHeld)
            {
                _panKeyHeld = true;
                MapOverlay.Clear();
                MapSurface.Cursor = Cursors.Hand;
            }
            return true; // also swallows auto-repeat
        }

        private bool HandlePanKeyUp(KeyEventArgs e)
        {
            if (!_panKeyHeld || e.Key != Shortcuts.Get(ShortcutAction.Pan)) return false;
            ReleasePanKey();
            return true;
        }

        private void ReleasePanKey()
        {
            if (!_panKeyHeld) return;
            _panKeyHeld = false;
            MapSurface.Cursor = null;
            if (_panning && _panButton == MouseButton.Left) MapSurface.ReleaseMouseCapture(); // stop a key-driven pan
        }

        #endregion

        #region Mouse

        private void OnMapMouseDown(object sender, MouseButtonEventArgs e)
        {
            FocusMap();

            if (_panning) return;
            if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && _panKeyHeld))
            {
                _panning = true;
                _panButton = e.ChangedButton;
                _panStart = e.GetPosition(MapScrollViewer);
                _panStartOffset = new Point(MapScrollViewer.HorizontalOffset, MapScrollViewer.VerticalOffset);
                MapSurface.CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
                return;
            }

            if (e.ChangedButton != MouseButton.Left || _strokeTransaction is not null) return;
            var p = e.GetPosition(MapSurface);

            switch (_tool)
            {
                case EditorTool.Brush:
                    if (_stamp is null)
                    {
                        StatusText.Text = Strings.Get("Status.SelectTileFirst");
                        return;
                    }
                    _strokeTransaction = _history.BeginTransaction(Strings.Get("Action.PlaceTiles"), "");
                    _strokeStamps.Clear();
                    _strokeAnchor = SnapToGrid(p);
                    _lastStrokePoint = p;
                    PaintAt(p);
                    break;

                case EditorTool.Eraser:
                    _strokeTransaction = _history.BeginTransaction(Strings.Get("Action.EraseTiles"), "");
                    _lastStrokePoint = p;
                    EraseAt(p);
                    break;

                case EditorTool.Select:
                    if (!BeginSelect(p, e.GetPosition(MapScrollViewer))) { e.Handled = true; return; }
                    break;

                default:
                    return;
            }

            MapSurface.CaptureMouse();
            e.Handled = true;
        }

        private void OnMapMouseMove(object sender, MouseEventArgs e)
        {
            var p = e.GetPosition(MapSurface);
            StatusPositionText.Text = Strings.Format("Status.Position", (int)Math.Floor(p.X), (int)Math.Floor(p.Y));

            if (_panning)
            {
                var now = e.GetPosition(MapScrollViewer);
                MapScrollViewer.ScrollToHorizontalOffset(_panStartOffset.X - (now.X - _panStart.X));
                MapScrollViewer.ScrollToVerticalOffset(_panStartOffset.Y - (now.Y - _panStart.Y));
                return;
            }

            if (_strokeTransaction is not null && e.LeftButton == MouseButtonState.Pressed)
                StrokeTo(p);
            else if (_marqueeStart is not null)
                UpdateMarquee(p);
            else if (IsMovePending)
                UpdateMove(p, e.GetPosition(MapScrollViewer));

            if (_panKeyHeld)
            {
                MapOverlay.Clear(); // no brush/eraser preview while the hand is active
                return;
            }

            // Select tool: move cursor over objects that can be grabbed.
            if (_tool == EditorTool.Select && !_panning)
                MapSurface.Cursor = IsMovePending || _document.TopTileAt(p) is not null ? Cursors.SizeAll : null;

            UpdateMapPreview(p);
        }

        private void OnMapMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_panning && e.ChangedButton == _panButton)
            {
                MapSurface.ReleaseMouseCapture(); // ends the pan in OnMapLostMouseCapture
                return;
            }

            if (e.ChangedButton == MouseButton.Left && (_strokeTransaction is not null || _marqueeStart is not null || IsMovePending))
                MapSurface.ReleaseMouseCapture(); // ends the stroke / marquee / move in OnMapLostMouseCapture
        }

        // Single place that ends drags, so a stroke can't stay open if capture is lost (Alt+Tab etc.).
        private void OnMapLostMouseCapture(object sender, MouseEventArgs e)
        {
            if (_panning)
            {
                _panning = false;
                Cursor = null;
                MapSurface.Cursor = _panKeyHeld ? Cursors.Hand : null;
            }

            EndStroke();
            EndMarquee();
            EndMove();
        }

        private void OnMapMouseLeave(object sender, MouseEventArgs e)
        {
            if (!MapSurface.IsMouseCaptured) MapOverlay.Clear();
        }

        private void EndStroke()
        {
            _strokeTransaction?.Dispose(); // records the whole stroke as one history step
            _strokeTransaction = null;
            _strokeStamps.Clear();
        }

        #endregion

        #region Painting / erasing

        // Mouse-move events arrive sparsely on fast drags: walk the segment from the previous
        // position in half-cell steps so no cell along the path is skipped.
        private void StrokeTo(Point p)
        {
            var delta = p - _lastStrokePoint;
            double step = Math.Max(1, Math.Min(_document.GridWidth, _document.GridHeight) / 2.0);
            int count = Math.Max(1, (int)Math.Ceiling(delta.Length / step));
            for (int i = 1; i <= count; i++)
            {
                var q = _lastStrokePoint + delta * ((double)i / count);
                if (_tool == EditorTool.Brush) PaintAt(q);
                else if (_tool == EditorTool.Eraser) EraseAt(q);
            }
            _lastStrokePoint = p;
        }

        private Point SnapToGrid(Point p) => new(
            Math.Floor(p.X / _document.GridWidth) * _document.GridWidth,
            Math.Floor(p.Y / _document.GridHeight) * _document.GridHeight);

        // Where the stamp lands for a pointer position. During a stroke, stamps are laid on a lattice
        // (stamp size rounded up to whole grid cells) anchored at the first click, so dragging a
        // multi-tile stamp tiles it without overlaps.
        private Point StampOrigin(Point p)
        {
            var cell = SnapToGrid(p);
            if (_strokeTransaction is null || _stamp is null) return cell;

            double stepX = Math.Ceiling((double)_stamp.PixelWidth / _document.GridWidth) * _document.GridWidth;
            double stepY = Math.Ceiling((double)_stamp.PixelHeight / _document.GridHeight) * _document.GridHeight;
            return new Point(
                _strokeAnchor.X + Math.Floor((cell.X - _strokeAnchor.X) / stepX) * stepX,
                _strokeAnchor.Y + Math.Floor((cell.Y - _strokeAnchor.Y) / stepY) * stepY);
        }

        private void PaintAt(Point p)
        {
            if (_stamp is null) return;
            var origin = StampOrigin(p);
            int x = (int)origin.X, y = (int)origin.Y;
            if (!_strokeStamps.Add((x, y))) return; // already stamped here in this stroke

            // The whole stamp becomes ONE object (selected / erased / deleted as a unit).
            var cells = _stamp.CreateCells();
            var tile = new PlacedTile(_stamp.Tileset, cells, x, y);
            if (x < 0 || y < 0 || x + tile.Width > MapSurface.Width || y + tile.Height > MapSurface.Height) return;
            // Don't pile up an identical object on itself.
            if (_document.TopTileAt(x, y)?.IsSameAs(_stamp.Tileset, cells, x, y) == true) return;

            _history.Execute(new PlaceTileAction(_document, tile));
        }

        // Removes every object under the pointer (whole objects; top first so recorded indices stay valid on undo).
        private void EraseAt(Point p)
        {
            foreach (var tile in _document.TilesAt(p).Reverse().ToList())
                _history.Execute(new RemoveTileAction(_document, tile));
        }

        private void UpdateMapPreview(Point p)
        {
            switch (_tool)
            {
                case EditorTool.Brush when _stamp is not null:
                    var origin = StampOrigin(p);
                    MapOverlay.ShowStamp(_stamp, (int)origin.X, (int)origin.Y);
                    break;

                case EditorTool.Eraser:
                    var hits = _document.TilesAt(p).ToList();
                    if (hits.Count == 0)
                    {
                        var cell = SnapToGrid(p);
                        MapOverlay.ShowEraser(new Rect(cell.X, cell.Y, _document.GridWidth, _document.GridHeight));
                    }
                    else
                    {
                        var rect = new Rect(hits[0].X, hits[0].Y, hits[0].Width, hits[0].Height);
                        foreach (var t in hits.Skip(1)) rect.Union(new Rect(t.X, t.Y, t.Width, t.Height));
                        MapOverlay.ShowEraser(rect);
                    }
                    break;

                default:
                    MapOverlay.Clear();
                    break;
            }
        }

        #endregion

        #region Zoom

        private void OnMapPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;

            int index = Array.IndexOf(MapZoomLevels, MapZoom);
            if (index < 0) index = Array.IndexOf(MapZoomLevels, 1.0);
            index = Math.Clamp(index + (e.Delta > 0 ? 1 : -1), 0, MapZoomLevels.Length - 1);

            // Keep the map point under the cursor fixed while zooming.
            var viewportPoint = e.GetPosition(MapScrollViewer);
            var mapPoint = e.GetPosition(MapSurface);
            SetMapZoom(MapZoomLevels[index]);
            MapScrollViewer.UpdateLayout();
            MapScrollViewer.ScrollToHorizontalOffset(mapPoint.X * MapZoom - viewportPoint.X);
            MapScrollViewer.ScrollToVerticalOffset(mapPoint.Y * MapZoom - viewportPoint.Y);
            e.Handled = true;
        }

        private void SetMapZoom(double zoom)
        {
            MapScale.ScaleX = MapScale.ScaleY = zoom;
            MapGrid.Zoom = zoom;
            MapOverlay.Zoom = zoom;
            StatusZoomText.Text = Strings.Format("Status.Zoom", zoom * 100);
        }

        #endregion
    }
}
