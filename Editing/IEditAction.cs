namespace Bseprite.Editing
{
    /// <summary>
    /// One user-visible, undoable edit (Photoshop/Lightroom style "history state").
    /// Implementations must be symmetric: Do() after Undo() restores the post-edit state exactly.
    /// </summary>
    public interface IEditAction
    {
        /// <summary>Name shown in the History panel and in "Undo: ..." menu items.</summary>
        string Name { get; }

        /// <summary>Segoe Fluent Icons glyph shown in the History panel.</summary>
        string Glyph => "";

        /// <summary>Applies the edit (first time and on redo).</summary>
        void Do();

        /// <summary>Reverts the edit.</summary>
        void Undo();
    }
}
