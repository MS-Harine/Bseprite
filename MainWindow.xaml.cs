using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Controls.Primitives;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;
using Bseprite.Models;
using Bseprite.Services;

namespace Bseprite
{
    public enum ToolMode { Draw, Eraser, Select }

    public sealed partial class MainWindow : Window
    {
        private ProjectData _currentProject = new ProjectData();
        private UpdateService _updateService = new UpdateService();
        private Dictionary<string, BitmapImage> _loadedTilesets = new Dictionary<string, BitmapImage>();
        private string? _activeTilesetPath;
        
        private Rect? _selectedTileRect;
        private int _currentZIndex = 0;

        // Selection & Mode State
        private ToolMode _currentTool = ToolMode.Draw;
        private ObservableCollection<TileItem> _selectedLayers = new ObservableCollection<TileItem>();

        // Drag & Multi-Select State
        private bool _isMarqueeSelection = false;
        private bool _isDraggingSelection = false;
        private Point _dragStartPos;
        private List<Point> _initialTilePositions = new List<Point>();
        private Point _marqueeStartPos;

        // Placement tracking to prevent duplicates during drag
        private double _lastPlacedX = -1;
        private double _lastPlacedY = -1;

        // Navigation state
        private DispatcherTimer _navTimer;
        private HashSet<Windows.System.VirtualKey> _pressedKeys = new HashSet<Windows.System.VirtualKey>();
        private const double ScrollSpeed = 20.0;

        public MainWindow()
        {
            this.InitializeComponent();
            LayerListView.ItemsSource = _selectedLayers;
            
            if (this.Content is FrameworkElement root)
            {
                root.KeyDown += OnKeyDown;
                root.KeyUp += OnKeyUp;
                root.Loaded += (s, e) => {
                    root.Focus(FocusState.Programmatic);
                    // Center the view on the 20k x 20k canvas
                    if (MapScrollViewer != null)
                    {
                        MapScrollViewer.ChangeView(10000 - 400, 10000 - 300, null, true);
                    }
                };
                root.PointerPressed += (s, e) => root.Focus(FocusState.Programmatic);
            }

            if (MapCanvas != null)
            {
                MapCanvas.PointerExited += (s, e) => HidePreviews();
            }

            _navTimer = new DispatcherTimer();
            _navTimer.Interval = TimeSpan.FromMilliseconds(16);
            _navTimer.Tick += OnNavTimerTick;
            _navTimer.Start();

            _ = CheckForUpdatesAsync();
        }

        private async Task CheckForUpdatesAsync()
        {
            var result = await _updateService.CheckForUpdatesAsync();
            if (result.IsUpdateAvailable && !string.IsNullOrEmpty(result.DownloadUrl))
            {
                ContentDialog updateDialog = new ContentDialog
                {
                    Title = "Update Available",
                    Content = $"A new version ({result.LatestVersion}) is available.\n\nChanges:\n{result.Changelog}",
                    PrimaryButtonText = "Download & Install",
                    CloseButtonText = "Later",
                    XamlRoot = this.Content.XamlRoot
                };

                var dialogResult = await updateDialog.ShowAsync();
                if (dialogResult == ContentDialogResult.Primary)
                {
                    await Windows.System.Launcher.LaunchUriAsync(new Uri(result.DownloadUrl));
                }
            }
        }

        private void HidePreviews()
        {
            if (DrawPreview != null) DrawPreview.Visibility = Visibility.Collapsed;
            if (EraserPreview != null) EraserPreview.Visibility = Visibility.Collapsed;
            if (MarqueeRect != null) MarqueeRect.Visibility = Visibility.Collapsed;
        }

        private void OnNavTimerTick(object? sender, object e)
        {
            if (MapScrollViewer == null) return;
            double h = MapScrollViewer.HorizontalOffset;
            double v = MapScrollViewer.VerticalOffset;
            bool moved = false;
            if (_pressedKeys.Contains(Windows.System.VirtualKey.W)) { v -= ScrollSpeed; moved = true; }
            if (_pressedKeys.Contains(Windows.System.VirtualKey.S)) { v += ScrollSpeed; moved = true; }
            if (_pressedKeys.Contains(Windows.System.VirtualKey.A)) { h -= ScrollSpeed; moved = true; }
            if (_pressedKeys.Contains(Windows.System.VirtualKey.D)) { h += ScrollSpeed; moved = true; }
            if (moved)
            {
                MapScrollViewer.ChangeView(h, v, null, true);
            }
        }

        private void OnToolButtonClick(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton clickedButton)
            {
                if (clickedButton == DrawModeButton) SetTool(ToolMode.Draw);
                else if (clickedButton == EraserModeButton) SetTool(ToolMode.Eraser);
                else if (clickedButton == SelectModeButton) SetTool(ToolMode.Select);
            }
        }

        private void SetTool(ToolMode mode)
        {
            _currentTool = mode;
            if (DrawModeButton != null) DrawModeButton.IsChecked = (mode == ToolMode.Draw);
            if (EraserModeButton != null) EraserModeButton.IsChecked = (mode == ToolMode.Eraser);
            if (SelectModeButton != null) SelectModeButton.IsChecked = (mode == ToolMode.Select);
            HidePreviews();
            ClearSelection();
        }

        private void ClearSelection()
        {
            _selectedLayers.Clear();
            if (MapSelectionHighlight != null) MapSelectionHighlight.Visibility = Visibility.Collapsed;
        }

        private void OnKeyDown(object sender, KeyRoutedEventArgs e)
        {
            _pressedKeys.Add(e.Key);
            if (e.Key == Windows.System.VirtualKey.B) SetTool(ToolMode.Draw);
            else if (e.Key == Windows.System.VirtualKey.E) SetTool(ToolMode.Eraser);
            else if (e.Key == Windows.System.VirtualKey.V) SetTool(ToolMode.Select);
            else if (e.Key == Windows.System.VirtualKey.Delete && _currentTool == ToolMode.Select)
            {
                var toDelete = _selectedLayers.ToList();
                foreach (var tile in toDelete) RemoveTile(tile);
            }
        }

        private void OnKeyUp(object sender, KeyRoutedEventArgs e) => _pressedKeys.Remove(e.Key);

        private void OnDeleteLayerClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is TileItem tile) RemoveTile(tile);
        }

        private void RemoveTile(TileItem tile)
        {
            if (tile.VisualElement != null && MapCanvas != null) MapCanvas.Children.Remove(tile.VisualElement);
            _currentProject.PlacedTiles.Remove(tile);
            _selectedLayers.Remove(tile);
            if (_selectedLayers.Count == 0 && MapSelectionHighlight != null) MapSelectionHighlight.Visibility = Visibility.Collapsed;
        }

        private async void OnLoadImageClick(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();
            InitializePicker(picker);
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");

            var file = await picker.PickSingleFileAsync();
            if (file != null)
            {
                if (!_currentProject.ImagePaths.Contains(file.Path))
                {
                    _currentProject.ImagePaths.Add(file.Path);
                    var bmp = new BitmapImage(new Uri(file.Path));
                    _loadedTilesets[file.Path] = bmp;
                    TilesetSelector.Items.Add(System.IO.Path.GetFileName(file.Path));
                }
                TilesetSelector.SelectedIndex = _currentProject.ImagePaths.IndexOf(file.Path);
            }
        }

        private void OnTilesetSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TilesetSelector.SelectedIndex >= 0)
            {
                _activeTilesetPath = _currentProject.ImagePaths[TilesetSelector.SelectedIndex];
                var bmp = _loadedTilesets[_activeTilesetPath];
                if (TilesetImage != null) TilesetImage.Source = bmp;
                bmp.ImageOpened += (s, ev) => {
                    if (TilesetCanvas != null) { TilesetCanvas.Width = bmp.PixelWidth; TilesetCanvas.Height = bmp.PixelHeight; }
                    DrawGridOverlay();
                };
                if (bmp.PixelWidth > 0) { TilesetCanvas.Width = bmp.PixelWidth; TilesetCanvas.Height = bmp.PixelHeight; DrawGridOverlay(); }
            }
        }

        private void InitializePicker(object obj)
        {
            var windowHandle = WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(obj, windowHandle);
        }

        private void DrawGridOverlay()
        {
            if (TilesetGridOverlay == null || MapGridBackground == null || TilesetCanvas == null || GridWidthBox == null || GridHeightBox == null) return;
            TilesetGridOverlay.Children.Clear(); MapGridBackground.Children.Clear();
            int w = (int)GridWidthBox.Value; int h = (int)GridHeightBox.Value;
            if (w <= 0 || h <= 0) return;
            var brush = new SolidColorBrush(Microsoft.UI.Colors.Gray) { Opacity = 0.1 };
            DrawGridOnCanvas(TilesetGridOverlay, TilesetCanvas.Width, TilesetCanvas.Height, w, h, brush);
            DrawGridOnCanvas(MapGridBackground, MapGridBackground.Width, MapGridBackground.Height, w, h, brush);
        }

        private void DrawGridOnCanvas(Canvas target, double width, double height, int w, int h, Brush brush)
        {
            for (double x = 0; x <= width; x += w) target.Children.Add(new Line { X1 = x, Y1 = 0, X2 = x, Y2 = height, Stroke = brush, StrokeThickness = 0.5 });
            for (double y = 0; y <= height; y += h) target.Children.Add(new Line { X1 = 0, Y1 = y, X2 = width, Y2 = y, Stroke = brush, StrokeThickness = 0.5 });
        }

        private void OnTilesetPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (TilesetCanvas == null || GridWidthBox == null || GridHeightBox == null || SelectionRect == null || _activeTilesetPath == null) return;
            var pos = e.GetCurrentPoint(TilesetCanvas).Position;
            int w = (int)GridWidthBox.Value; int h = (int)GridHeightBox.Value;
            if (w <= 0 || h <= 0) return;
            int tileX = (int)(pos.X / w) * w; int tileY = (int)(pos.Y / h) * h;
            _selectedTileRect = new Rect(tileX, tileY, w, h);
            SelectionRect.Visibility = Visibility.Visible;
            SelectionRect.Width = w; SelectionRect.Height = h;
            Canvas.SetLeft(SelectionRect, tileX); Canvas.SetTop(SelectionRect, tileY);
        }

        private void OnMapPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (MapCanvas == null) return;
            var pos = e.GetCurrentPoint(MapCanvas).Position;

            if (_currentTool == ToolMode.Select)
            {
                // Check if clicking on an existing selection to start drag
                bool clickedOnSelection = _selectedLayers.Any(t => 
                    pos.X >= t.CanvasX && pos.X <= t.CanvasX + t.SourceWidth &&
                    pos.Y >= t.CanvasY && pos.Y <= t.CanvasY + t.SourceHeight);

                if (clickedOnSelection)
                {
                    _isDraggingSelection = true;
                    _dragStartPos = pos;
                    _initialTilePositions = _selectedLayers.Select(t => new Point(t.CanvasX, t.CanvasY)).ToList();
                    MapCanvas.CapturePointer(e.Pointer);
                }
                else
                {
                    // Start Marquee Selection
                    _isMarqueeSelection = true;
                    _marqueeStartPos = pos;
                    ClearSelection();
                    if (MarqueeRect != null)
                    {
                        MarqueeRect.Visibility = Visibility.Visible;
                        MarqueeRect.Width = 0; MarqueeRect.Height = 0;
                        Canvas.SetLeft(MarqueeRect, pos.X); Canvas.SetTop(MarqueeRect, pos.Y);
                    }
                    MapCanvas.CapturePointer(e.Pointer);
                }
            }
            else if (_currentTool == ToolMode.Eraser) EraseTile(e);
            else { _lastPlacedX = -1; _lastPlacedY = -1; PlaceTile(e, isPressed: true); }
        }

        private void OnMapPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (MapCanvas == null) return;
            var pos = e.GetCurrentPoint(MapCanvas).Position;

            if (_currentTool == ToolMode.Select)
            {
                if (_isDraggingSelection)
                {
                    double dx = pos.X - _dragStartPos.X;
                    double dy = pos.Y - _dragStartPos.Y;

                    for (int i = 0; i < _selectedLayers.Count; i++)
                    {
                        var tile = _selectedLayers[i];
                        double nx = _initialTilePositions[i].X + dx;
                        double ny = _initialTilePositions[i].Y + dy;

                        // Snap to grid if not holding Ctrl
                        if (!e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
                        {
                            nx = Math.Floor(nx / GridWidthBox.Value) * GridWidthBox.Value;
                            ny = Math.Floor(ny / GridHeightBox.Value) * GridHeightBox.Value;
                        }

                        tile.CanvasX = nx; tile.CanvasY = ny;
                        if (tile.VisualElement != null)
                        {
                            Canvas.SetLeft(tile.VisualElement, nx);
                            Canvas.SetTop(tile.VisualElement, ny);
                        }
                    }
                    UpdateSelectionHighlight();
                }
                else if (_isMarqueeSelection && MarqueeRect != null)
                {
                    double x = Math.Min(pos.X, _marqueeStartPos.X);
                    double y = Math.Min(pos.Y, _marqueeStartPos.Y);
                    double w = Math.Abs(pos.X - _marqueeStartPos.X);
                    double h = Math.Abs(pos.Y - _marqueeStartPos.Y);

                    MarqueeRect.Width = w; MarqueeRect.Height = h;
                    Canvas.SetLeft(MarqueeRect, x); Canvas.SetTop(MarqueeRect, y);
                }
            }
            else if (_currentTool == ToolMode.Draw) { UpdateDrawPreview(e); if (e.GetCurrentPoint(MapCanvas).Properties.IsLeftButtonPressed) PlaceTile(e, isPressed: false); }
            else if (_currentTool == ToolMode.Eraser) { UpdateEraserPreview(e); if (e.GetCurrentPoint(MapCanvas).Properties.IsLeftButtonPressed) EraseTile(e); }
        }

        private void OnMapPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (MapCanvas == null) return;

            if (_isMarqueeSelection)
            {
                var rect = new Rect(Canvas.GetLeft(MarqueeRect), Canvas.GetTop(MarqueeRect), MarqueeRect.Width, MarqueeRect.Height);
                var tiles = _currentProject.PlacedTiles.Where(t => 
                    t.CanvasX < rect.Right && t.CanvasX + t.SourceWidth > rect.Left &&
                    t.CanvasY < rect.Bottom && t.CanvasY + t.SourceHeight > rect.Top
                ).ToList();

                foreach (var t in tiles) _selectedLayers.Add(t);
                UpdateSelectionHighlight();
                if (MarqueeRect != null) MarqueeRect.Visibility = Visibility.Collapsed;
            }

            _isMarqueeSelection = false;
            _isDraggingSelection = false;
            MapCanvas.ReleasePointerCapture(e.Pointer);
        }

        private void UpdateSelectionHighlight()
        {
            if (MapSelectionHighlight == null || _selectedLayers.Count == 0)
            {
                if (MapSelectionHighlight != null) MapSelectionHighlight.Visibility = Visibility.Collapsed;
                return;
            }

            double minX = _selectedLayers.Min(t => t.CanvasX);
            double minY = _selectedLayers.Min(t => t.CanvasY);
            double maxX = _selectedLayers.Max(t => t.CanvasX + t.SourceWidth);
            double maxY = _selectedLayers.Max(t => t.CanvasY + t.SourceHeight);

            MapSelectionHighlight.Visibility = Visibility.Visible;
            MapSelectionHighlight.Width = maxX - minX;
            MapSelectionHighlight.Height = maxY - minY;
            Canvas.SetLeft(MapSelectionHighlight, minX);
            Canvas.SetTop(MapSelectionHighlight, minY);
        }

        private void UpdateDrawPreview(PointerRoutedEventArgs e)
        {
            if (DrawPreview == null || _selectedTileRect == null || MapCanvas == null) return;
            var pos = e.GetCurrentPoint(MapCanvas).Position;
            double x = pos.X; double y = pos.Y;
            bool isFree = e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control);
            int w = (int)_selectedTileRect.Value.Width; int h = (int)_selectedTileRect.Value.Height;
            if (!isFree) { x = Math.Floor(x / w) * w; y = Math.Floor(y / h) * h; } else { x -= w / 2.0; y -= h / 2.0; }
            DrawPreview.Visibility = Visibility.Visible;
            DrawPreview.Width = w; DrawPreview.Height = h;
            Canvas.SetLeft(DrawPreview, x); Canvas.SetTop(DrawPreview, y);
            Canvas.SetZIndex(DrawPreview, 1000000);
        }

        private void UpdateEraserPreview(PointerRoutedEventArgs e)
        {
            if (EraserPreview == null || MapCanvas == null || GridWidthBox == null || GridHeightBox == null) return;
            var pos = e.GetCurrentPoint(MapCanvas).Position;
            int w = (int)GridWidthBox.Value; int h = (int)GridHeightBox.Value;
            double x = Math.Floor(pos.X / w) * w; double y = Math.Floor(pos.Y / h) * h;
            EraserPreview.Visibility = Visibility.Visible;
            EraserPreview.Width = w; EraserPreview.Height = h;
            Canvas.SetLeft(EraserPreview, x); Canvas.SetTop(EraserPreview, y);
            Canvas.SetZIndex(EraserPreview, 1000000);
        }

        private void EraseTile(PointerRoutedEventArgs e)
        {
            if (MapCanvas == null || GridWidthBox == null || GridHeightBox == null) return;
            var pos = e.GetCurrentPoint(MapCanvas).Position;
            int w = (int)GridWidthBox.Value; int h = (int)GridHeightBox.Value;
            double x = Math.Floor(pos.X / w) * w; double y = Math.Floor(pos.Y / h) * h;
            var toDelete = _currentProject.PlacedTiles.Where(t => t.CanvasX == x && t.CanvasY == y).ToList();
            foreach (var tile in toDelete) RemoveTile(tile);
        }

        private void SelectTile(PointerRoutedEventArgs e)
        {
            // Handled in OnMapPointerPressed/Released for multi-select
        }

        private void PlaceTile(PointerRoutedEventArgs e, bool isPressed)
        {
            if (_selectedTileRect == null || _activeTilesetPath == null || MapCanvas == null) return;
            var pos = e.GetCurrentPoint(MapCanvas).Position;
            double x = pos.X; double y = pos.Y;
            bool isFree = e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control);
            if (isFree && !isPressed) return;
            int w = (int)_selectedTileRect.Value.Width; int h = (int)_selectedTileRect.Value.Height;
            if (!isFree) { x = Math.Floor(x / w) * w; y = Math.Floor(y / h) * h; if (x == _lastPlacedX && y == _lastPlacedY) return; _lastPlacedX = x; _lastPlacedY = y; } else { x -= w / 2.0; y -= h / 2.0; }
            var newItem = CreateTileItem(_activeTilesetPath, (int)_selectedTileRect.Value.X, (int)_selectedTileRect.Value.Y, w, h, x, y);
            if (newItem != null) _currentProject.PlacedTiles.Add(newItem);
        }

        private TileItem? CreateTileItem(string imgPath, int srcX, int srcY, int srcW, int srcH, double canvasX, double canvasY)
        {
            if (!_loadedTilesets.ContainsKey(imgPath) || MapCanvas == null) return null;
            var bmp = _loadedTilesets[imgPath];
            var tileContainer = new Grid { Width = srcW, Height = srcH, Clip = new RectangleGeometry { Rect = new Rect(0, 0, srcW, srcH) }, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
            var img = new Image { Source = bmp, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-srcX, -srcY, 0, 0), IsHitTestVisible = false };
            tileContainer.Children.Add(img);
            _currentZIndex++;
            Canvas.SetLeft(tileContainer, canvasX); Canvas.SetTop(tileContainer, canvasY); Canvas.SetZIndex(tileContainer, _currentZIndex);
            MapCanvas.Children.Add(tileContainer);
            return new TileItem { ImagePath = imgPath, SourceX = srcX, SourceY = srcY, SourceWidth = srcW, SourceHeight = srcH, CanvasX = canvasX, CanvasY = canvasY, ZIndex = _currentZIndex, VisualElement = tileContainer, PreviewSource = bmp };
        }

        private void OnGridSizeChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (_currentProject == null || GridWidthBox == null || GridHeightBox == null) return;
            _currentProject.TileWidth = (int)GridWidthBox.Value;
            _currentProject.TileHeight = (int)GridHeightBox.Value;
            DrawGridOverlay();
        }

        private async void OnSaveProjectClick(object sender, RoutedEventArgs e)
        {
            var picker = new FileSavePicker(); InitializePicker(picker);
            picker.FileTypeChoices.Add("Bseprite Project", new List<string>() { ".bsp" });
            picker.SuggestedFileName = "NewProject";
            var file = await picker.PickSaveFileAsync();
            if (file != null) { var json = JsonSerializer.Serialize(_currentProject); await FileIO.WriteTextAsync(file, json); }
        }

        private async void OnLoadProjectClick(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker(); InitializePicker(picker);
            picker.FileTypeFilter.Add(".bsp");
            var file = await picker.PickSingleFileAsync();
            if (file != null)
            {
                var json = await FileIO.ReadTextAsync(file);
                var project = JsonSerializer.Deserialize<ProjectData>(json);
                if (project != null)
                {
                    _currentProject = project;
                    if (GridWidthBox != null) GridWidthBox.Value = project.TileWidth;
                    if (GridHeightBox != null) GridHeightBox.Value = project.TileHeight;
                    TilesetSelector.Items.Clear(); _loadedTilesets.Clear();
                    foreach (var path in project.ImagePaths)
                    {
                        var bmp = new BitmapImage(new Uri(path)); _loadedTilesets[path] = bmp;
                        TilesetSelector.Items.Add(System.IO.Path.GetFileName(path));
                    }
                    if (TilesetSelector.Items.Count > 0) TilesetSelector.SelectedIndex = 0;
                    RestoreTiles();
                }
            }
        }

        private void RestoreTiles()
        {
            if (MapCanvas == null) return;
            MapCanvas.Children.Clear(); _currentZIndex = 0;
            var tiles = _currentProject.PlacedTiles.OrderBy(t => t.ZIndex).ToList();
            _currentProject.PlacedTiles.Clear();
            foreach (var tile in tiles)
            {
                if (tile.ImagePath != null)
                {
                    var newItem = CreateTileItem(tile.ImagePath, tile.SourceX, tile.SourceY, tile.SourceWidth, tile.SourceHeight, tile.CanvasX, tile.CanvasY);
                    if (newItem != null) _currentProject.PlacedTiles.Add(newItem);
                }
            }
        }

        private async void OnExportPngClick(object sender, RoutedEventArgs e)
        {
            if (MapCanvas == null) return;
            var rtb = new RenderTargetBitmap(); await rtb.RenderAsync(MapCanvas);
            var picker = new FileSavePicker(); InitializePicker(picker);
            picker.FileTypeChoices.Add("PNG Image", new List<string>() { ".png" });
            var file = await picker.PickSaveFileAsync();
            if (file != null)
            {
                using (var stream = await file.OpenAsync(FileAccessMode.ReadWrite))
                {
                    var pixels = await rtb.GetPixelsAsync();
                    var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
                    byte[] pixelArray = WindowsRuntimeBufferExtensions.ToArray(pixels, 0, (int)pixels.Length);
                    encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied, (uint)rtb.PixelWidth, (uint)rtb.PixelHeight, 96, 96, pixelArray);
                    await encoder.FlushAsync();
                }
            }
        }
    }
}
