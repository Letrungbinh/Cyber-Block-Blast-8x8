using System.Collections.Generic;
using UnityEngine;

namespace CyberBlockBlast.ScriptableObjects
{
    /// <summary>
    /// ScriptableObject defining a 2D block puzzle piece through relative grid offsets
    /// (<see cref="cells"/>) and visual color. Precomputes all 4 clockwise 90° rotations
    /// so runtime rotation and drag checks allocate 0 bytes of GC memory.
    /// </summary>
    [CreateAssetMenu(
        fileName = "Shape_New",
        menuName = "Cyber Block Blast/Block Shape Data",
        order = 1)]
    public sealed class BlockShapeData : ScriptableObject
    {
        [Header("Identity & Visuals")]
        [SerializeField] private string shapeName = "Block";
        [SerializeField] private List<Vector2Int> cells = new List<Vector2Int> { Vector2Int.zero };
        [SerializeField] private Color blockColor = new Color(0f, 0.94f, 1f, 1f);

        [Header("Spawning & Skills")]
        [Min(1)]
        [SerializeField] private int spawnWeight = 10;
        [SerializeField] private bool canRotate = true;

        // Precomputed 0°, 90°, 180°, 270° clockwise rotations (normalized to minX=0, minY=0).
        private Vector2Int[][] _rotatedCells;
        private Vector2Int[] _rotatedBounds;
        private bool _hasDistinctRotations;
        private bool _cacheBuilt;

        public string ShapeName => string.IsNullOrEmpty(shapeName) ? name : shapeName;
        public IReadOnlyList<Vector2Int> Cells => cells;
        public Color BlockColor => blockColor;
        public Color32 BlockColor32 => blockColor;
        public int SpawnWeight => Mathf.Max(1, spawnWeight);
        public bool CanRotate => canRotate;
        public int CellCount => cells != null ? cells.Count : 0;

        /// <summary>
        /// True if rotating this shape 90° clockwise produces a visually distinct set of cells.
        /// Squares (1x1, 2x2, 3x3) return false even if <see cref="canRotate"/> is enabled.
        /// </summary>
        public bool HasDistinctRotations
        {
            get
            {
                EnsureCache();
                return canRotate && _hasDistinctRotations;
            }
        }

        private void OnEnable()
        {
            _cacheBuilt = false;
            EnsureCache();
        }

        private void OnValidate()
        {
            if (cells == null || cells.Count == 0)
            {
                cells = new List<Vector2Int> { Vector2Int.zero };
            }

            spawnWeight = Mathf.Max(1, spawnWeight);
            _cacheBuilt = false;
            EnsureCache();
        }

        /// <summary>
        /// Programmatic initializer used by Editor generation tools or runtime tests.
        /// </summary>
        public void Configure(
            string newShapeName,
            IReadOnlyList<Vector2Int> newCells,
            Color newColor,
            int newSpawnWeight = 10,
            bool newCanRotate = true)
        {
            shapeName = newShapeName;
            cells = new List<Vector2Int>(newCells != null ? newCells.Count : 1);

            if (newCells != null && newCells.Count > 0)
            {
                for (int i = 0; i < newCells.Count; i++)
                {
                    cells.Add(newCells[i]);
                }
            }
            else
            {
                cells.Add(Vector2Int.zero);
            }

            blockColor = newColor;
            spawnWeight = Mathf.Max(1, newSpawnWeight);
            canRotate = newCanRotate;
            _cacheBuilt = false;
            EnsureCache();
        }

        /// <summary>
        /// Returns the precomputed normalized cell array for the given clockwise rotation step (0..3).
        /// Zero GC allocation after initial cache build.
        /// </summary>
        public Vector2Int[] GetCellsForRotation(int rotationSteps)
        {
            EnsureCache();
            return _rotatedCells[rotationSteps & 3];
        }

        /// <summary>
        /// Returns the bounding dimensions (width, height) in grid cells for the given rotation step (0..3).
        /// Zero GC allocation after initial cache build.
        /// </summary>
        public Vector2Int GetBoundsForRotation(int rotationSteps)
        {
            EnsureCache();
            return _rotatedBounds[rotationSteps & 3];
        }

        /// <summary>
        /// Forces cache rebuild if cells were modified via reflection or custom inspectors.
        /// </summary>
        public void RebuildRotationCache()
        {
            _cacheBuilt = false;
            EnsureCache();
        }

        private void EnsureCache()
        {
            if (_cacheBuilt && _rotatedCells != null && _rotatedBounds != null)
            {
                return;
            }

            int count = cells != null ? cells.Count : 0;
            if (count == 0)
            {
                _rotatedCells = new Vector2Int[4][];
                _rotatedBounds = new Vector2Int[4];
                for (int r = 0; r < 4; r++)
                {
                    _rotatedCells[r] = new[] { Vector2Int.zero };
                    _rotatedBounds[r] = Vector2Int.one;
                }

                _hasDistinctRotations = false;
                _cacheBuilt = true;
                return;
            }

            _rotatedCells = new Vector2Int[4][];
            _rotatedBounds = new Vector2Int[4];

            // Rotation 0: normalize original cells to minX = 0, minY = 0 and deduplicate.
            Vector2Int[] baseNormalized = NormalizeCells(cells);
            _rotatedCells[0] = baseNormalized;
            _rotatedBounds[0] = ComputeBounds(baseNormalized);

            // Rotations 1..3: clockwise 90° in Y-up coordinate space: (x, y) -> (y, -x).
            for (int r = 1; r < 4; r++)
            {
                Vector2Int[] prev = _rotatedCells[r - 1];
                Vector2Int[] rotated = new Vector2Int[prev.Length];
                for (int i = 0; i < prev.Length; i++)
                {
                    rotated[i] = new Vector2Int(prev[i].y, -prev[i].x);
                }

                _rotatedCells[r] = NormalizeCells(rotated);
                _rotatedBounds[r] = ComputeBounds(_rotatedCells[r]);
            }

            _hasDistinctRotations = !AreCellSetsEqual(_rotatedCells[0], _rotatedCells[1]);
            _cacheBuilt = true;
        }

        private static Vector2Int[] NormalizeCells(IReadOnlyList<Vector2Int> source)
        {
            int minX = int.MaxValue;
            int minY = int.MaxValue;

            for (int i = 0; i < source.Count; i++)
            {
                Vector2Int c = source[i];
                if (c.x < minX) minX = c.x;
                if (c.y < minY) minY = c.y;
            }

            // Copy & deduplicate without LINQ.
            var temp = new List<Vector2Int>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                Vector2Int normalized = new Vector2Int(source[i].x - minX, source[i].y - minY);
                if (!ContainsCell(temp, normalized))
                {
                    temp.Add(normalized);
                }
            }

            return temp.ToArray();
        }

        private static bool ContainsCell(List<Vector2Int> list, Vector2Int target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector2Int ComputeBounds(Vector2Int[] normalizedCells)
        {
            int maxX = 0;
            int maxY = 0;

            for (int i = 0; i < normalizedCells.Length; i++)
            {
                Vector2Int c = normalizedCells[i];
                if (c.x > maxX) maxX = c.x;
                if (c.y > maxY) maxY = c.y;
            }

            return new Vector2Int(maxX + 1, maxY + 1);
        }

        private static bool AreCellSetsEqual(Vector2Int[] a, Vector2Int[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < b.Length; j++)
                {
                    if (a[i] == b[j])
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
