using System.Windows.Controls;
using Bseprite.Editing;
using Bseprite.Resources;

namespace Bseprite.Views
{
    /// <summary>History panel: lists every state of the active document's <see cref="ActionHistory"/>.</summary>
    public partial class HistoryView : UserControl
    {
        private ActionHistory? _history;
        private bool _syncing;

        public HistoryView()
        {
            InitializeComponent();
        }

        /// <summary>The history to display (set when the active document changes).</summary>
        public ActionHistory? History
        {
            get => _history;
            set
            {
                if (_history is not null) _history.Changed -= OnHistoryChanged;
                _history = value;
                EntryList.ItemsSource = _history?.Entries;
                if (_history is not null) _history.Changed += OnHistoryChanged;
                Sync();
            }
        }

        private void OnHistoryChanged(object? sender, EventArgs e) => Sync();

        // Reflect the history cursor in the list without triggering a jump.
        private void Sync()
        {
            _syncing = true;
            try
            {
                EntryList.SelectedIndex = _history?.CurrentIndex ?? -1;
                if (EntryList.SelectedItem is not null)
                    EntryList.ScrollIntoView(EntryList.SelectedItem);
            }
            finally
            {
                _syncing = false;
            }

            UndoButton.IsEnabled = _history?.CanUndo == true;
            RedoButton.IsEnabled = _history?.CanRedo == true;
            PositionText.Text = _history is null
                ? ""
                : Strings.Format("History.Position", _history.CurrentIndex, _history.Entries.Count - 1);
        }

        private void OnEntrySelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncing || _history is null || EntryList.SelectedIndex < 0) return;
            _history.JumpTo(EntryList.SelectedIndex);
        }

        private void OnUndoClick(object sender, System.Windows.RoutedEventArgs e) => _history?.Undo();
        private void OnRedoClick(object sender, System.Windows.RoutedEventArgs e) => _history?.Redo();
    }
}
