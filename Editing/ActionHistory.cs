using System.Collections.ObjectModel;

namespace Bseprite.Editing
{
    /// <summary>
    /// Linear undo history for one document.
    /// <para>
    /// Kept as a single list plus a cursor (rather than two stacks) so the History panel can show
    /// every state and jump to any of them. <see cref="Entries"/>[0] is the initial state;
    /// <see cref="CurrentIndex"/> points at the state the document is in now. Recording a new action
    /// while some steps are undone discards those steps (no branching), like Photoshop.
    /// </para>
    /// </summary>
    public sealed class ActionHistory
    {
        private HistoryEntry? _savedEntry;
        private Transaction? _transaction;
        private bool _isApplying;

        public ActionHistory(string initialName, string initialGlyph = "")
        {
            Reset(initialName, initialGlyph);
        }

        /// <summary>All states, oldest first. Bind the History panel to this.</summary>
        public ObservableCollection<HistoryEntry> Entries { get; } = new();

        public int CurrentIndex { get; private set; }

        /// <summary>Maximum number of actions kept; the oldest are folded into the initial state.</summary>
        public int MaxActions { get; set; } = 100;

        public bool CanUndo => CurrentIndex > 0 && _transaction is null;
        public bool CanRedo => CurrentIndex < Entries.Count - 1 && _transaction is null;

        public HistoryEntry Current => Entries[CurrentIndex];
        public IEditAction? NextUndo => CanUndo ? Entries[CurrentIndex].Action : null;
        public IEditAction? NextRedo => CanRedo ? Entries[CurrentIndex + 1].Action : null;

        /// <summary>True when the document differs from the last saved state.</summary>
        public bool IsDirty => !ReferenceEquals(Current, _savedEntry);

        /// <summary>Raised after any change to the entries, the cursor or the saved state.</summary>
        public event EventHandler? Changed;

        /// <summary>Applies <paramref name="action"/> and records it.</summary>
        public void Execute(IEditAction action)
        {
            ThrowIfApplying();
            action.Do();
            Record(action);
        }

        /// <summary>
        /// Records an action whose effect is already applied (e.g. a drag that updated the document live).
        /// </summary>
        public void Record(IEditAction action)
        {
            ThrowIfApplying();

            if (_transaction is not null)
            {
                _transaction.Actions.Add(action);
                return;
            }

            // Drop the undone "future" steps.
            while (Entries.Count - 1 > CurrentIndex)
                Entries.RemoveAt(Entries.Count - 1);

            Entries.Add(new HistoryEntry(action, action.Name, action.Glyph));
            CurrentIndex = Entries.Count - 1;

            // Cap the history: fold the oldest action into the initial state.
            while (Entries.Count - 1 > MaxActions)
            {
                if (ReferenceEquals(Entries[1], _savedEntry)) _savedEntry = Entries[0];
                Entries.RemoveAt(1);
                CurrentIndex--;
            }

            Notify();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            Apply(() => StepBack());
            Notify();
        }

        public void Redo()
        {
            if (!CanRedo) return;
            Apply(() => StepForward());
            Notify();
        }

        /// <summary>Moves the document to the state at <paramref name="index"/> (undoing or redoing as needed).</summary>
        public void JumpTo(int index)
        {
            if (_transaction is not null || index < 0 || index >= Entries.Count || index == CurrentIndex) return;
            Apply(() =>
            {
                while (CurrentIndex > index) StepBack();
                while (CurrentIndex < index) StepForward();
            });
            Notify();
        }

        /// <summary>
        /// Groups every action recorded until the returned scope is disposed into one history step.
        /// Nested calls join the outer group. Nothing is recorded if no action was added.
        /// </summary>
        public IDisposable BeginTransaction(string name, string? glyph = null)
        {
            if (_transaction is not null)
            {
                _transaction.Depth++;
                return _transaction;
            }

            _transaction = new Transaction(this, name, glyph);
            return _transaction;
        }

        /// <summary>Marks the current state as saved (call after saving the document).</summary>
        public void MarkSaved()
        {
            _savedEntry = Current;
            Notify();
        }

        /// <summary>Clears everything; the document's current state becomes the new initial state.</summary>
        public void Reset(string initialName, string initialGlyph = "")
        {
            _transaction = null;
            Entries.Clear();
            Entries.Add(new HistoryEntry(null, initialName, initialGlyph));
            CurrentIndex = 0;
            _savedEntry = Entries[0];
            Notify();
        }

        private void StepBack()
        {
            Entries[CurrentIndex].Action!.Undo();
            CurrentIndex--;
        }

        private void StepForward()
        {
            CurrentIndex++;
            Entries[CurrentIndex].Action!.Do();
        }

        private void Apply(Action body)
        {
            _isApplying = true;
            try { body(); }
            finally { _isApplying = false; }
        }

        private void ThrowIfApplying()
        {
            if (_isApplying)
                throw new InvalidOperationException("Actions must not record new actions while being undone or redone.");
        }

        private void Notify()
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                Entries[i].State = i < CurrentIndex ? HistoryEntryState.Applied
                    : i == CurrentIndex ? HistoryEntryState.Current
                    : HistoryEntryState.Undone;
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private sealed class Transaction : IDisposable
        {
            private readonly ActionHistory _owner;
            private readonly string _name;
            private readonly string? _glyph;

            public Transaction(ActionHistory owner, string name, string? glyph)
            {
                _owner = owner;
                _name = name;
                _glyph = glyph;
            }

            public List<IEditAction> Actions { get; } = new();
            public int Depth { get; set; } = 1;

            public void Dispose()
            {
                if (--Depth > 0 || !ReferenceEquals(_owner._transaction, this)) return;

                _owner._transaction = null;
                if (Actions.Count > 0)
                    _owner.Record(new CompositeAction(_name, Actions, _glyph));
                else
                    _owner.Notify();
            }
        }
    }
}
