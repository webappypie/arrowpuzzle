using System;
using System.Collections.Generic;

namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Complete discrete state of a multi-path puzzle board at a point in time.
    /// Pure C# with fast O(1) cell lookups and deep-clone support for undo/solver.
    /// </summary>
    public sealed class GridState
    {
        public int Width { get; }
        public int Height { get; }
        public int MovesCount { get; set; }
        public string Silhouette { get; }

        private readonly HashSet<CellCoord> _boardMask = new HashSet<CellCoord>();
        private readonly Dictionary<int, ArrowEntity> _arrows = new Dictionary<int, ArrowEntity>();
        private readonly Dictionary<CellCoord, int> _arrowAtCoord = new Dictionary<CellCoord, int>();
        private readonly Dictionary<CellCoord, TileMechanic> _tiles = new Dictionary<CellCoord, TileMechanic>();
        private readonly Dictionary<string, List<CellCoord>> _portalPairs = new Dictionary<string, List<CellCoord>>(StringComparer.Ordinal);
        private readonly HashSet<string> _unlockedKeys = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyCollection<CellCoord> BoardMask => _boardMask;
        public bool HasCustomMask => _boardMask.Count > 0;
        public IReadOnlyDictionary<int, ArrowEntity> Arrows => _arrows;
        public IReadOnlyDictionary<CellCoord, TileMechanic> Tiles => _tiles;
        public IReadOnlyCollection<string> UnlockedKeys => _unlockedKeys;
        public bool IsComplete => _arrows.Count == 0;

        public GridState(int width, int height, string silhouette = "Square", IEnumerable<CellCoord> boardMask = null)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Grid dimensions must be positive.");
            }

            Width = width;
            Height = height;
            Silhouette = string.IsNullOrEmpty(silhouette) ? "Square" : silhouette;

            if (boardMask != null)
            {
                foreach (var c in boardMask)
                {
                    if (IsInBounds(c))
                    {
                        _boardMask.Add(c);
                    }
                }
            }
        }

        public bool IsInBounds(CellCoord c) => c.X >= 0 && c.X < Width && c.Y >= 0 && c.Y < Height;

        public bool IsActiveCell(CellCoord c) => IsInBounds(c) && (_boardMask.Count == 0 || _boardMask.Contains(c));

        public void AddArrow(ArrowEntity arrow)
        {
            if (arrow == null) throw new ArgumentNullException(nameof(arrow));

            for (int i = 0; i < arrow.Points.Count; i++)
            {
                var pt = arrow.Points[i];
                if (!IsActiveCell(pt))
                {
                    throw new ArgumentOutOfRangeException(nameof(arrow), $"Arrow {arrow.Id} point {pt} is out of active board.");
                }

                if (_arrowAtCoord.ContainsKey(pt) || _tiles.ContainsKey(pt))
                {
                    throw new InvalidOperationException($"Cell {pt} is already occupied.");
                }
            }

            _arrows[arrow.Id] = arrow;
            for (int i = 0; i < arrow.Points.Count; i++)
            {
                _arrowAtCoord[arrow.Points[i]] = arrow.Id;
            }
        }

        public void AddTile(TileMechanic tile)
        {
            if (!IsInBounds(tile.Coord))
            {
                throw new ArgumentOutOfRangeException(nameof(tile), $"Tile coord {tile.Coord} out of bounds.");
            }

            if (_arrowAtCoord.ContainsKey(tile.Coord) || _tiles.ContainsKey(tile.Coord))
            {
                throw new InvalidOperationException($"Cell {tile.Coord} is already occupied.");
            }

            if (tile.Type == MechanicType.Empty)
            {
                return;
            }

            _tiles[tile.Coord] = tile;

            if (tile.Type == MechanicType.Portal && !string.IsNullOrEmpty(tile.PortalPairId))
            {
                if (!_portalPairs.TryGetValue(tile.PortalPairId, out var list))
                {
                    list = new List<CellCoord>(2);
                    _portalPairs[tile.PortalPairId] = list;
                }
                list.Add(tile.Coord);
            }
        }

        public bool TryGetArrow(int arrowId, out ArrowEntity arrow) => _arrows.TryGetValue(arrowId, out arrow);

        public bool TryGetArrowAt(CellCoord coord, out ArrowEntity arrow)
        {
            if (_arrowAtCoord.TryGetValue(coord, out int id))
            {
                arrow = _arrows[id];
                return true;
            }
            arrow = null;
            return false;
        }

        public bool TryGetTileAt(CellCoord coord, out TileMechanic tile) => _tiles.TryGetValue(coord, out tile);

        public bool IsArrowLocked(ArrowEntity arrow) =>
            arrow.HasLock && !_unlockedKeys.Contains(arrow.LockKeyId);

        public bool TryGetPortalPartner(CellCoord entryPortal, string pairId, out CellCoord partner)
        {
            if (_portalPairs.TryGetValue(pairId, out var list) && list.Count == 2)
            {
                if (list[0] == entryPortal)
                {
                    partner = list[1];
                    return true;
                }
                if (list[1] == entryPortal)
                {
                    partner = list[0];
                    return true;
                }
            }

            partner = default;
            return false;
        }

        public void RemoveArrow(int arrowId)
        {
            if (_arrows.TryGetValue(arrowId, out var arrow))
            {
                _arrows.Remove(arrowId);
                for (int i = 0; i < arrow.Points.Count; i++)
                {
                    _arrowAtCoord.Remove(arrow.Points[i]);
                }

                if (arrow.HasKey)
                {
                    _unlockedKeys.Add(arrow.KeyId);
                }
            }
        }

        public void UnlockKey(string keyId)
        {
            if (!string.IsNullOrEmpty(keyId))
            {
                _unlockedKeys.Add(keyId);
            }
        }

        public GridState Clone()
        {
            var copy = new GridState(Width, Height, Silhouette, _boardMask.Count > 0 ? _boardMask : null)
            {
                MovesCount = MovesCount
            };

            foreach (var arrow in _arrows.Values)
            {
                var clonedArrow = arrow.Clone();
                copy._arrows[clonedArrow.Id] = clonedArrow;
                for (int i = 0; i < clonedArrow.Points.Count; i++)
                {
                    copy._arrowAtCoord[clonedArrow.Points[i]] = clonedArrow.Id;
                }
            }

            foreach (var tile in _tiles.Values)
            {
                copy.AddTile(tile.Clone());
            }

            foreach (var key in _unlockedKeys)
            {
                copy._unlockedKeys.Add(key);
            }

            return copy;
        }

        /// <summary>
        /// Builds a GridState from a validated LevelDefinition.
        /// </summary>
        public static GridState FromDefinition(LevelDefinition def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (!def.IsValidStructure(out string err))
            {
                throw new ArgumentException($"Invalid level definition: {err}", nameof(def));
            }

            List<CellCoord> mask = null;
            if (def.boardMask != null && def.boardMask.Count > 0)
            {
                mask = new List<CellCoord>(def.boardMask.Count);
                foreach (var pt in def.boardMask)
                {
                    mask.Add(pt.ToCoord());
                }
            }

            var state = new GridState(def.width, def.height, def.silhouette, mask);

            foreach (var path in def.paths)
            {
                var pts = new List<CellCoord>(path.points.Count);
                for (int i = 0; i < path.points.Count; i++)
                {
                    pts.Add(path.points[i].ToCoord());
                }

                state.AddArrow(new ArrowEntity(path.id, pts, path.colorId, path.keyId, path.lockTag));
            }

            if (def.cells != null)
            {
                foreach (var cell in def.cells)
                {
                    var coord = new CellCoord(cell.x, cell.y);
                    var type = (MechanicType)Enum.Parse(typeof(MechanicType), cell.type, true);
                    if (type != MechanicType.Empty)
                    {
                        state.AddTile(new TileMechanic(coord, type, cell.tag));
                    }
                }
            }

            return state;
        }
    }
}
