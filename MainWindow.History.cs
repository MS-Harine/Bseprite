using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AvalonDock.Layout;
using Bseprite.Editing;
using Bseprite.Resources;

namespace Bseprite
{
    // Undo/redo + History panel wiring for the (single, for now) open document.
    public partial class MainWindow
    {
        private const string MapDocumentContentId = "Map";

        private readonly ActionHistory _history = new(Strings.Get("History.Initial.New"));
        private string _documentTitle = Strings.Get("Document.Untitled");

        private void InitializeHistory()
        {
            // Ctrl+Z / Ctrl+Y via ApplicationCommands; a focused TextBox handles these itself first,
            // so typing in a text field keeps its own undo.
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Undo,
                (_, _) => Undo(), (_, e) => e.CanExecute = _history.CanUndo));
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Redo,
                (_, _) => Redo(), (_, e) => e.CanExecute = _history.CanRedo));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Redo, Key.Z, ModifierKeys.Control | ModifierKeys.Shift));

            _history.Changed += (_, _) => OnHistoryChanged();
            HistoryPanel.History = _history;

            ApplyGridSize((_document.GridWidth, _document.GridHeight));
            OnHistoryChanged();
        }

        private void Undo()
        {
            var action = _history.NextUndo;
            if (action is null) return;
            _history.Undo();
            StatusText.Text = Strings.Format("Status.Undone", action.Name);
        }

        private void Redo()
        {
            var action = _history.NextRedo;
            if (action is null) return;
            _history.Redo();
            StatusText.Text = Strings.Format("Status.Redone", action.Name);
        }

        private void OnHistoryChanged()
        {
            UndoMenuItem.Header = _history.NextUndo is { } undo
                ? Strings.Format("Menu.Edit.UndoWithName", EscapeAccessKey(undo.Name))
                : Strings.Get("Menu.Edit.Undo");
            RedoMenuItem.Header = _history.NextRedo is { } redo
                ? Strings.Format("Menu.Edit.RedoWithName", EscapeAccessKey(redo.Name))
                : Strings.Get("Menu.Edit.Redo");

            UpdateDocumentTitle();
            CommandManager.InvalidateRequerySuggested();
        }

        // "제목 없음.bsp*" while there are unsaved changes (VS style).
        private void UpdateDocumentTitle()
        {
            var document = DockManager.Layout.Descendents().OfType<LayoutDocument>()
                .FirstOrDefault(d => d.ContentId == MapDocumentContentId);
            if (document is not null)
                document.Title = _history.IsDirty ? _documentTitle + "*" : _documentTitle;
        }

        private void FocusMap() => MapHost.Focus();

        private static string EscapeAccessKey(string text) => text.Replace("_", "__");

        #region Grid size (first undoable action)

        private void OnGridSizeBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                CommitGridSize();
                FocusMap(); // like Photoshop: leave the field so Ctrl+Z targets the document again
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ApplyGridSize((_document.GridWidth, _document.GridHeight)); // discard the typed value
                FocusMap();
                e.Handled = true;
            }
        }

        private void OnGridSizeBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            // Tabbing between width and height edits one value; commit when leaving the pair.
            if (ReferenceEquals(e.NewFocus, GridWidthBox) || ReferenceEquals(e.NewFocus, GridHeightBox)) return;
            CommitGridSize();
        }

        private void CommitGridSize()
        {
            if (!TryParseGridValue(GridWidthBox.Text, out int width) || !TryParseGridValue(GridHeightBox.Text, out int height))
            {
                ApplyGridSize((_document.GridWidth, _document.GridHeight)); // invalid input: restore
                return;
            }

            if (width == _document.GridWidth && height == _document.GridHeight) return;

            _history.Execute(new PropertyChangeAction<(int Width, int Height)>(
                Strings.Get("Action.GridSize"),
                (_document.GridWidth, _document.GridHeight),
                (width, height),
                ApplyGridSize,
                glyph: ""));
        }

        private static bool TryParseGridValue(string text, out int value) =>
            int.TryParse(text.Trim(), out value) && value is >= 1 and <= 1024;

        // Applies a grid size to the document and every view of it. Used by the action for Do/Undo.
        private void ApplyGridSize((int Width, int Height) size)
        {
            _document.GridWidth = size.Width;
            _document.GridHeight = size.Height;
            MapGrid.CellWidth = size.Width;
            MapGrid.CellHeight = size.Height;
            GridWidthBox.Text = size.Width.ToString();
            GridHeightBox.Text = size.Height.ToString();
            StatusGridText.Text = Strings.Format("Status.GridSize", size.Width, size.Height);
        }

        #endregion
    }
}
