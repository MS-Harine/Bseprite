using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Bseprite.Editing
{
    public enum HistoryEntryState
    {
        /// <summary>Applied and before the current step.</summary>
        Applied,
        /// <summary>The step the document is currently at.</summary>
        Current,
        /// <summary>Undone; still available for redo until a new action is recorded.</summary>
        Undone,
    }

    /// <summary>One row of the History panel. Entry 0 is the document's initial state and has no action.</summary>
    public sealed class HistoryEntry : INotifyPropertyChanged
    {
        private HistoryEntryState _state;

        internal HistoryEntry(IEditAction? action, string name, string glyph)
        {
            Action = action;
            Name = name;
            Glyph = glyph;
        }

        public IEditAction? Action { get; }
        public string Name { get; }
        public string Glyph { get; }

        public HistoryEntryState State
        {
            get => _state;
            internal set
            {
                if (_state == value) return;
                _state = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
