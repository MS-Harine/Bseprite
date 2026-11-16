namespace Bseprite.Editing
{
    /// <summary>
    /// Several actions recorded as a single history step (e.g. every tile placed during one brush stroke).
    /// Undo runs the children in reverse order.
    /// </summary>
    public sealed class CompositeAction : IEditAction
    {
        private readonly IReadOnlyList<IEditAction> _actions;

        public CompositeAction(string name, IReadOnlyList<IEditAction> actions, string? glyph = null)
        {
            Name = name;
            _actions = actions;
            Glyph = glyph ?? (actions.Count > 0 ? actions[0].Glyph : "");
        }

        public string Name { get; }
        public string Glyph { get; }
        public IReadOnlyList<IEditAction> Actions => _actions;

        public void Do()
        {
            foreach (var action in _actions)
                action.Do();
        }

        public void Undo()
        {
            for (int i = _actions.Count - 1; i >= 0; i--)
                _actions[i].Undo();
        }
    }
}
