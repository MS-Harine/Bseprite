using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Bseprite.Editing.Actions;
using Bseprite.Models;
using Bseprite.Resources;

namespace Bseprite
{
    // Select tool: pick placed objects (click / Ctrl|Shift+click / marquee), drag to move, delete, Esc to clear.
    // Selection is UI state, not a history step; objects that disappear (undo, erase) leave the selection.
    public partial class MainWindow
    {
        private readonly List<PlacedTile> _selection = new();

        // Marquee drag in progress.
        private Point? _marqueeStart;
        private List<PlacedTile> _marqueeBase = new();

        // Move drag: pressed on an object; becomes a move once the pointer travels far enough.
        private const double MoveDragThreshold = 4; // screen px
        private PlacedTile? _movePressed;
        private Point _movePressMap;
        private Point _movePressScreen;
        private bool _moveStarted;
        private bool _moveToggleOnClick; // Ctrl+press: a click (no drag) toggles membership instead
        private List<(PlacedTile Tile, int X, int Y)> _moveOrigins = new();

        private void InitializeSelection()
        {
            _document.TilesChanged += (_, _) => PruneSelection();
            // Objects moved (drag, or undo/redo of a move): selection outlines and the Layers panel follow them.
            _document.TilesMoved += (_, _) =>
            {
                if (_selection.Count == 0) return;
                MapOverlay.SetSelection(_selection.ToList());
                if (!IsMovePending) AnchorLayersToSelection(); // during a drag: once, on release
            };

            // Del key and Edit > Delete. A focused TextBox handles Delete itself first.
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Delete,
                (_, _) => DeleteSelection(), (_, e) => e.CanExecute = _selection.Count > 0));
        }

        /// <summary>
        /// Starts a select-tool gesture. Returns true when the mouse should be captured
        /// (a marquee, or a press on an object that may turn into a move drag).
        /// </summary>
        private bool BeginSelect(Point p, Point screen)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            bool additive = ctrl || shift;
            var hit = _document.TopTileAt(p);

            if (hit is not null)
            {
                if (shift && !ctrl)
                {
                    // Shift+click toggles membership immediately; no drag.
                    if (!_selection.Remove(hit)) _selection.Add(hit);
                    OnSelectionChanged();
                    return false;
                }

                // Ctrl+press is ambiguous until the mouse moves: a drag is a free (unsnapped) move,
                // a plain click toggles membership on release. Decide in UpdateMove / EndMove.
                _moveToggleOnClick = ctrl;

                // Plain press on an unselected object selects it; on a selected one the whole selection
                // stays so it can be dragged together (a plain click narrows it on release).
                if (!ctrl && !_selection.Contains(hit))
                {
                    _selection.Clear();
                    _selection.Add(hit);
                    OnSelectionChanged();
                }
                _movePressed = hit;
                _movePressMap = p;
                _movePressScreen = screen;
                _moveStarted = false;
                return true;
            }

            // Empty spot: marquee. Without a modifier it replaces the selection.
            _marqueeStart = p;
            _marqueeBase = additive ? _selection.ToList() : new List<PlacedTile>();
            if (!additive) _selection.Clear();
            MapOverlay.SetMarquee(new Rect(p, p));
            OnSelectionChanged();
            return true;
        }

        private void UpdateMarquee(Point p)
        {
            if (_marqueeStart is not { } start) return;
            var rect = new Rect(start, p);
            MapOverlay.SetMarquee(rect);

            _selection.Clear();
            _selection.AddRange(_marqueeBase);
            foreach (var tile in _document.TilesIn(rect))
                if (!_selection.Contains(tile)) _selection.Add(tile);
            OnSelectionChanged();
        }

        private void EndMarquee()
        {
            if (_marqueeStart is null) return;
            _marqueeStart = null;
            _marqueeBase = new List<PlacedTile>();
            MapOverlay.SetMarquee(null);
        }

        private bool IsMovePending => _movePressed is not null;

        // Drag the selection. The grabbed object's top-left snaps to the nearest grid line (absolute grid,
        // not "whole cells from where it was"); the rest of the selection keeps its offset to it.
        // While Ctrl is held the move is free (1 px). Clamped so nothing leaves the map.
        private void UpdateMove(Point p, Point screen)
        {
            if (_movePressed is not { } pressed) return;

            if (!_moveStarted)
            {
                if ((screen - _movePressScreen).Length < MoveDragThreshold) return;
                _moveStarted = true;

                // Ctrl+drag on an object outside the selection moves just that object.
                if (!_selection.Contains(pressed))
                {
                    _selection.Clear();
                    _selection.Add(pressed);
                    OnSelectionChanged(reanchorLayers: false);
                }
                _moveOrigins = _selection.Select(t => (t, t.X, t.Y)).ToList();
            }

            var anchor = _moveOrigins.First(o => ReferenceEquals(o.Tile, pressed));
            double targetX = anchor.X + (p.X - _movePressMap.X);
            double targetY = anchor.Y + (p.Y - _movePressMap.Y);
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
            {
                targetX = Math.Round(targetX / _document.GridWidth) * _document.GridWidth;
                targetY = Math.Round(targetY / _document.GridHeight) * _document.GridHeight;
            }

            int ix = (int)Math.Round(targetX) - anchor.X;
            int iy = (int)Math.Round(targetY) - anchor.Y;
            foreach (var (tile, x, y) in _moveOrigins)
            {
                ix = Math.Clamp(ix, -x, (int)MapSurface.Width - tile.Width - x);
                iy = Math.Clamp(iy, -y, (int)MapSurface.Height - tile.Height - y);
            }

            _document.MoveTiles(_moveOrigins.Select(o => (o.Tile, o.X + ix, o.Y + iy)));
            MapOverlay.SetSelection(_selection.ToList());
            StatusText.Text = Strings.Format("Status.Moving", ix, iy);
        }

        /// <summary>Finishes a press/move on an object (mouse released or capture lost).</summary>
        private void EndMove()
        {
            if (_movePressed is not { } pressed) return;
            _movePressed = null;

            if (!_moveStarted)
            {
                if (_moveToggleOnClick)
                {
                    // Ctrl+click: toggle membership.
                    if (!_selection.Remove(pressed)) _selection.Add(pressed);
                    OnSelectionChanged();
                }
                else if (_selection.Count > 1 || !_selection.Contains(pressed))
                {
                    // Plain click on an object of a multi-selection: select just that one.
                    _selection.Clear();
                    _selection.Add(pressed);
                    OnSelectionChanged();
                }
                return;
            }

            _moveStarted = false;
            var moves = _moveOrigins
                .Where(o => o.Tile.X != o.X || o.Tile.Y != o.Y)
                .Select(o => (o.Tile, o.X, o.Y, o.Tile.X, o.Tile.Y))
                .ToList();
            _moveOrigins = new();

            if (moves.Count > 0)
                _history.Record(new MoveTilesAction(_document, moves)); // already applied while dragging

            OnSelectionChanged(); // status text + re-anchor the Layers panel at the new place
        }

        /// <summary>Esc during a move: put everything back, record nothing.</summary>
        private bool CancelMove()
        {
            if (_movePressed is null || !_moveStarted) return false;
            _document.MoveTiles(_moveOrigins);
            _moveOrigins = new();
            _moveStarted = false;
            _movePressed = null;
            MapSurface.ReleaseMouseCapture();
            OnSelectionChanged();
            return true;
        }

        private bool ClearSelection()
        {
            if (_selection.Count == 0) return false;
            _selection.Clear();
            OnSelectionChanged();
            return true;
        }

        private void PruneSelection()
        {
            // Keep the Layers panel's listed area: objects vanished, the place didn't.
            if (_selection.RemoveAll(t => _document.IndexOf(t) < 0) > 0)
                OnSelectionChanged(reanchorLayers: false);
        }

        /// <param name="reanchorLayers">
        /// True for selections made on the map (the Layers panel lists the stack under them);
        /// false when the change comes from the Layers panel itself or from pruning.
        /// </param>
        private void OnSelectionChanged(bool reanchorLayers = true)
        {
            MapOverlay.SetSelection(_selection.ToList());
            StatusText.Text = _selection.Count > 0
                ? Strings.Format("Status.SelectionCount", _selection.Count)
                : Strings.Get("Status.Ready");
            CommandManager.InvalidateRequerySuggested();
            if (reanchorLayers) AnchorLayersToSelection();
        }

        /// <summary>Deletes every selected object (whole objects) as one history step.</summary>
        private void DeleteSelection()
        {
            if (_selection.Count == 0) return;

            // Top-most first so each recorded index is still valid when undo re-inserts in reverse.
            var targets = _selection.OrderByDescending(t => _document.IndexOf(t)).ToList();
            using (_history.BeginTransaction(Strings.Get("Action.DeleteTiles"), ""))
            {
                foreach (var tile in targets)
                    _history.Execute(new RemoveTileAction(_document, tile));
            }

            ClearSelection();
        }

        /// <summary>
        /// Esc: cancel/clear the innermost thing — a tileset drag or pick when the tileset panel has focus,
        /// otherwise the map selection, then the picked stamp. Text boxes, menus and drop-downs keep their own Esc.
        /// </summary>
        private bool HandleEscape(KeyEventArgs e)
        {
            if (e.Key != Key.Escape || Keyboard.Modifiers != ModifierKeys.None) return false;
            if (Keyboard.FocusedElement is TextBoxBase or ComboBox or ComboBoxItem or MenuItem) return false;

            if (TilesetViewer.IsKeyboardFocusWithin)
            {
                if (TilesetViewer.CancelDrag()) return true;
                if (_stamp is null) return false;
                SetStamp(null);
                return true;
            }

            if (CancelMove()) return true;

            if (_marqueeStart is not null)
            {
                MapSurface.ReleaseMouseCapture(); // ends the marquee
                ClearSelection();
                return true;
            }

            if (ClearSelection()) return true;

            if (_stamp is not null)
            {
                SetStamp(null);
                return true;
            }
            return false;
        }
    }
}
