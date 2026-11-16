using Bseprite.Models;
using Bseprite.Resources;

namespace Bseprite.Editing.Actions
{
    /// <summary>Puts a tile at a fixed index of the drawing order (top of the stack when created).</summary>
    public sealed class PlaceTileAction : IEditAction
    {
        private readonly TileMapDocument _document;
        private readonly PlacedTile _tile;
        private readonly int _index;

        public PlaceTileAction(TileMapDocument document, PlacedTile tile)
        {
            _document = document;
            _tile = tile;
            _index = document.Tiles.Count;
        }

        public string Name => Strings.Get("Action.PlaceTiles");
        public string Glyph => "";

        public void Do() => _document.InsertTile(_index, _tile);
        public void Undo() => _document.RemoveTileAt(_index);
    }

    /// <summary>Removes a tile, remembering its index so undo restores the same stacking order.</summary>
    public sealed class RemoveTileAction : IEditAction
    {
        private readonly TileMapDocument _document;
        private readonly PlacedTile _tile;
        private readonly int _index;

        public RemoveTileAction(TileMapDocument document, PlacedTile tile)
        {
            _document = document;
            _tile = tile;
            _index = document.IndexOf(tile);
            if (_index < 0) throw new ArgumentException("Tile is not part of the document.", nameof(tile));
        }

        public string Name => Strings.Get("Action.EraseTiles");
        public string Glyph => "";

        public void Do() => _document.RemoveTileAt(_index);
        public void Undo() => _document.InsertTile(_index, _tile);
    }

    /// <summary>Adds a loaded sprite sheet to the document.</summary>
    public sealed class AddTilesetAction : IEditAction
    {
        private readonly TileMapDocument _document;
        private readonly Tileset _tileset;

        public AddTilesetAction(TileMapDocument document, Tileset tileset)
        {
            _document = document;
            _tileset = tileset;
        }

        public string Name => Strings.Get("Action.AddTileset");
        public string Glyph => "";

        public void Do() => _document.Tilesets.Add(_tileset);
        public void Undo() => _document.Tilesets.Remove(_tileset);
    }

    /// <summary>Shows or hides an object (Layers panel eye button).</summary>
    public sealed class SetTileVisibilityAction : IEditAction
    {
        private readonly TileMapDocument _document;
        private readonly PlacedTile _tile;
        private readonly bool _visible;

        public SetTileVisibilityAction(TileMapDocument document, PlacedTile tile, bool visible)
        {
            _document = document;
            _tile = tile;
            _visible = visible;
        }

        public string Name => Strings.Get(_visible ? "Action.ShowTile" : "Action.HideTile");
        public string Glyph => _visible ? "\uE7B3" : "\uED1A";

        public void Do() => _document.SetVisible(_tile, _visible);
        public void Undo() => _document.SetVisible(_tile, !_visible);
    }

    /// <summary>Moves objects (select tool drag). Recorded after the drag already moved them.</summary>
    public sealed class MoveTilesAction : IEditAction
    {
        private readonly TileMapDocument _document;
        private readonly IReadOnlyList<(PlacedTile Tile, int FromX, int FromY, int ToX, int ToY)> _moves;

        public MoveTilesAction(TileMapDocument document, IReadOnlyList<(PlacedTile Tile, int FromX, int FromY, int ToX, int ToY)> moves)
        {
            _document = document;
            _moves = moves;
        }

        public string Name => Strings.Get("Action.MoveTiles");
        public string Glyph => "\uE7C2";

        public void Do() => _document.MoveTiles(_moves.Select(m => (m.Tile, m.ToX, m.ToY)));
        public void Undo() => _document.MoveTiles(_moves.Select(m => (m.Tile, m.FromX, m.FromY)));
    }
}
