namespace Bseprite.Editing
{
    /// <summary>
    /// Generic "value changed from A to B" action. The setter applies a value to the document
    /// (and refreshes whatever UI depends on it); it is called with the new value on Do and the old one on Undo.
    /// </summary>
    public sealed class PropertyChangeAction<T> : IEditAction
    {
        private readonly T _oldValue;
        private readonly T _newValue;
        private readonly Action<T> _apply;

        public PropertyChangeAction(string name, T oldValue, T newValue, Action<T> apply, string glyph = "")
        {
            Name = name;
            Glyph = glyph;
            _oldValue = oldValue;
            _newValue = newValue;
            _apply = apply;
        }

        public string Name { get; }
        public string Glyph { get; }

        public void Do() => _apply(_newValue);
        public void Undo() => _apply(_oldValue);
    }
}
