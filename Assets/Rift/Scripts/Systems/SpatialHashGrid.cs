using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>
    /// Reusable 2D (XZ) spatial hash for broad-phase queries. Cells and their entry lists are
    /// kept between frames: after warmup, <see cref="Clear"/>, <see cref="Insert"/> and
    /// <see cref="Query"/> allocate nothing.
    /// </summary>
    public sealed class SpatialHashGrid
    {
        struct Entry
        {
            public int Id;
            public float X;
            public float Z;
        }

        readonly float _cellSize;
        readonly float _inverseCellSize;
        readonly Dictionary<long, List<Entry>> _cells = new Dictionary<long, List<Entry>>(256);
        readonly List<long> _activeCells = new List<long>(256);

        public SpatialHashGrid(float cellSize)
        {
            _cellSize = Mathf.Max(0.01f, cellSize);
            _inverseCellSize = 1f / _cellSize;
        }

        /// <summary>Edge length of one square cell in world units.</summary>
        public float CellSize => _cellSize;

        /// <summary>Empties every cell but keeps its list (and the cell table) for reuse.</summary>
        public void Clear()
        {
            for (int i = 0; i < _activeCells.Count; i++) _cells[_activeCells[i]].Clear();
            _activeCells.Clear();
        }

        /// <summary>Hashes one id at a world position (only X/Z are used; Y is ignored).</summary>
        public void Insert(int id, Vector3 position)
        {
            long key = Key(Cell(position.x), Cell(position.z));
            if (!_cells.TryGetValue(key, out List<Entry> list))
            {
                list = new List<Entry>(8);
                _cells.Add(key, list);
            }
            if (list.Count == 0) _activeCells.Add(key);
            list.Add(new Entry { Id = id, X = position.x, Z = position.z });
        }

        /// <summary>
        /// Appends every id whose inserted XZ position lies within <paramref name="radius"/> of
        /// <paramref name="center"/> to <paramref name="results"/> (the list is cleared first).
        /// </summary>
        public void Query(Vector3 center, float radius, List<int> results)
        {
            if (results == null) return;
            results.Clear();
            if (radius < 0f) return;

            int minX = Cell(center.x - radius);
            int maxX = Cell(center.x + radius);
            int minZ = Cell(center.z - radius);
            int maxZ = Cell(center.z + radius);
            float sqrRadius = radius * radius;

            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (!_cells.TryGetValue(Key(x, z), out List<Entry> list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        Entry entry = list[i];
                        float dx = entry.X - center.x;
                        float dz = entry.Z - center.z;
                        if (dx * dx + dz * dz > sqrRadius) continue;
                        results.Add(entry.Id);
                    }
                }
            }
        }

        int Cell(float coordinate) => Mathf.FloorToInt(coordinate * _inverseCellSize);

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    }
}
