using System;
using System.Collections.Generic;
using CyberBlockBlast.ScriptableObjects;
using UnityEngine;

namespace CyberBlockBlast.Core
{
    /// <summary>
    /// Pure 8x8 grid puzzle logic manager completely decoupled from Unity UI.
    /// Stores board occupancy in a 2D array <c>CellState[8, 8]</c> mirrored with a 64-bit bitmask
    /// for 0-GC drag previews, simultaneous row/column clearing, combo multipliers, and deadlock detection.
    /// </summary>
    public sealed class GridManager : MonoBehaviour
    {
        public const int GridSize = 8;
        private const ulong Row0Mask = 0xFFUL;
        private const ulong Col0Mask = 0x0101010101010101UL;

        [Header("Scoring Configuration")]
        [SerializeField, Min(1)] private int pointsPerPlacedCell = 10;
        [SerializeField, Min(10)] private int basePointsPerRow = 100;
        [SerializeField, Min(10)] private int basePointsPerColumn = 100;
        [SerializeField, Min(0)] private int crossClearBonusPoints = 50;
        [SerializeField, Range(0f, 2f)] private float multiLineBonusStep = 0.5f;
        [SerializeField, Range(0f, 2f)] private float comboMultiplierStep = 0.5f;
        [SerializeField, Min(0)] private int allClearBonusPoints = 300;

        [Tooltip("How many consecutive moves without clearing a line are tolerated before Combo resets. 2 = 3-move Block Blast combo window.")]
        [SerializeField, Min(0)] private int comboGraceMoves = 2;

        // Core 2D board state as required: CellState[8, 8]
        private readonly CellState[,] _grid = new CellState[GridSize, GridSize];

        // 64-bit occupancy mirror (bit index = y * 8 + x) enabling O(1) zero-GC preview & line checks.
        private ulong _occupiedMask;

        private int _currentScore;
        private int _comboStreak;
        private int _movesSinceLastClear;

        public int CurrentScore => _currentScore;
        public int ComboStreak => _comboStreak;
        public int ComboMaxWindowMoves => comboGraceMoves + 1;
        public int ComboMovesRemaining => _comboStreak > 0 ? Mathf.Max(0, ComboMaxWindowMoves - _movesSinceLastClear) : 0;
        public ulong OccupiedMask => _occupiedMask;
        public bool HasAnyOccupiedCell => _occupiedMask != 0UL;

        public event Action OnBoardReset;
        public event Action<PlacementResult> OnShapePlaced;
        public event Action<BombBlastResult> OnBombDetonated;
        public event Action<int, int> OnScoreChanged; // (newScore, delta)
        public event Action<int> OnComboChanged;      // (newComboStreak)

        private void Awake()
        {
            ResetBoard();
        }

        /// <summary>
        /// Clears all 64 cells, resets score and combo state, and notifies observers.
        /// </summary>
        public void ResetBoard()
        {
            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    _grid[x, y] = CellState.Empty;
                }
            }

            _occupiedMask = 0UL;
            _currentScore = 0;
            _comboStreak = 0;
            _movesSinceLastClear = 0;

            OnBoardReset?.Invoke();
            OnScoreChanged?.Invoke(0, 0);
            OnComboChanged?.Invoke(0);
        }

        /// <summary>
        /// Read-only access to the state of cell (x, y).
        /// </summary>
        public CellState GetCell(int x, int y)
        {
            if ((uint)x >= GridSize || (uint)y >= GridSize)
            {
                return CellState.Empty;
            }

            return _grid[x, y];
        }

        public bool IsCellOccupied(int x, int y)
        {
            if ((uint)x >= GridSize || (uint)y >= GridSize)
            {
                return true;
            }

            return _grid[x, y].IsOccupied;
        }

        /// <summary>
        /// Checks whether <paramref name="shape"/> (at optional clockwise <paramref name="rotationSteps"/>)
        /// fits inside the 8x8 board at (<paramref name="originX"/>, <paramref name="originY"/>) without overlap.
        /// Zero GC allocation.
        /// </summary>
        public bool CanPlaceShape(BlockShapeData shape, int originX, int originY, int rotationSteps = 0)
        {
            if (shape == null || shape.CellCount == 0)
            {
                return false;
            }

            Vector2Int[] cells = shape.GetCellsForRotation(rotationSteps);
            return CanPlaceCells(cells, originX, originY);
        }

        /// <summary>
        /// Vector2Int overload of <see cref="CanPlaceShape(BlockShapeData, int, int, int)"/>.
        /// Zero GC allocation.
        /// </summary>
        public bool CanPlaceShape(BlockShapeData shape, Vector2Int origin, int rotationSteps = 0)
        {
            return CanPlaceShape(shape, origin.x, origin.y, rotationSteps);
        }

        /// <summary>
        /// Computes both valid Ghost Preview cells AND all rows/columns that would clear simultaneously
        /// if the shape were dropped at <paramref name="origin"/>.
        /// Strictly 0 GC allocations — safe to call every frame during drag.
        /// </summary>
        public void EvaluatePreview(
            BlockShapeData shape,
            Vector2Int origin,
            int rotationSteps,
            out PreviewResult preview)
        {
            if (shape == null || shape.CellCount == 0)
            {
                preview = PreviewResult.Invalid;
                return;
            }

            Vector2Int[] cells = shape.GetCellsForRotation(rotationSteps);
            ulong ghostMask = 0UL;

            for (int i = 0; i < cells.Length; i++)
            {
                int gx = origin.x + cells[i].x;
                int gy = origin.y + cells[i].y;

                if ((uint)gx >= GridSize || (uint)gy >= GridSize || _grid[gx, gy].IsOccupied)
                {
                    preview = PreviewResult.Invalid;
                    return;
                }

                ghostMask |= 1UL << (gy * GridSize + gx);
            }

            ulong combinedMask = _occupiedMask | ghostMask;
            ScanFullLines(
                combinedMask,
                out byte fullRowMask,
                out byte fullColMask,
                out ulong clearLinesMask,
                out int projectedRowClears,
                out int projectedColClears);

            preview = new PreviewResult(
                isValid: true,
                origin: origin,
                ghostCellsMask: ghostMask,
                clearLinesMask: clearLinesMask,
                clearedRowMask: fullRowMask,
                clearedColMask: fullColMask,
                projectedRowClears: projectedRowClears,
                projectedColumnClears: projectedColClears);
        }

        /// <summary>
        /// Places a shape on the 8x8 grid, simultaneously detects & clears all full rows/columns,
        /// updates Combo multiplier and Score, and fires <see cref="OnShapePlaced"/>.
        /// </summary>
        public bool TryPlaceShape(
            BlockShapeData shape,
            Vector2Int origin,
            out PlacementResult result,
            int rotationSteps = 0)
        {
            result = default;

            if (shape == null || shape.CellCount == 0)
            {
                return false;
            }

            Vector2Int[] cells = shape.GetCellsForRotation(rotationSteps);
            if (!CanPlaceCells(cells, origin.x, origin.y))
            {
                return false;
            }

            Color32 blockColor = shape.BlockColor32;
            int colorId = (blockColor.r << 16) | (blockColor.g << 8) | blockColor.b;
            ulong placedMask = 0UL;

            // 1. Write shape cells onto CellState[8, 8] and occupancy bitmask.
            for (int i = 0; i < cells.Length; i++)
            {
                int gx = origin.x + cells[i].x;
                int gy = origin.y + cells[i].y;

                _grid[gx, gy] = new CellState
                {
                    IsOccupied = true,
                    BlockColor = blockColor,
                    ColorId = colorId
                };

                ulong bit = 1UL << (gy * GridSize + gx);
                _occupiedMask |= bit;
                placedMask |= bit;
            }

            // 2. Simultaneously scan all full horizontal rows (0..7) and vertical columns (0..7) directly from CellState[8,8].
            ScanGridFullLines(
                out byte fullRowMask,
                out byte fullColMask,
                out ulong clearedCellsMask,
                out int rowsCleared,
                out int colsCleared);

            int linesCleared = rowsCleared + colsCleared;

            // 3. Clear all detected horizontal rows and vertical columns simultaneously.
            if (linesCleared > 0)
            {
                ClearMarkedLines(fullRowMask, fullColMask);
                _occupiedMask &= ~clearedCellsMask;
            }

            // 4. Update Combo streak and calculate score for horizontal rows, vertical columns, and cross clears.
            int previousCombo = _comboStreak;
            float appliedMultiplier = 1f;
            int placementPoints = cells.Length * pointsPerPlacedCell;
            int linePoints = 0;
            bool isCrossClear = rowsCleared > 0 && colsCleared > 0;
            int crossBonus = isCrossClear ? crossClearBonusPoints : 0;
            bool isAllClear = false;
            int allClearBonus = 0;

            if (linesCleared > 0)
            {
                _comboStreak++;
                _movesSinceLastClear = 0;

                float multiLineMultiplier = linesCleared > 1
                    ? 1f + (linesCleared - 1) * multiLineBonusStep
                    : 1f;
                float streakMultiplier = 1f + (_comboStreak - 1) * comboMultiplierStep;
                appliedMultiplier = multiLineMultiplier * streakMultiplier;

                int rawLineScore = rowsCleared * basePointsPerRow + colsCleared * basePointsPerColumn;
                linePoints = Mathf.RoundToInt(rawLineScore * appliedMultiplier);

                if (_occupiedMask == 0UL)
                {
                    isAllClear = true;
                    allClearBonus = allClearBonusPoints;
                }
            }
            else
            {
                _movesSinceLastClear++;
                if (_movesSinceLastClear > comboGraceMoves)
                {
                    _comboStreak = 0;
                }
            }

            int totalEarned = placementPoints + linePoints + crossBonus + allClearBonus;
            _currentScore += totalEarned;

            result = new PlacementResult(
                origin: origin,
                placedCellCount: cells.Length,
                placedCellsMask: placedMask,
                rowsCleared: rowsCleared,
                columnsCleared: colsCleared,
                clearedRowMask: fullRowMask,
                clearedColMask: fullColMask,
                clearedCellsMask: clearedCellsMask,
                comboStreak: _comboStreak,
                comboMultiplier: appliedMultiplier,
                pointsEarned: totalEarned,
                totalScore: _currentScore,
                isCrossClear: isCrossClear,
                isAllClear: isAllClear,
                blockColor: blockColor);

            OnShapePlaced?.Invoke(result);
            OnScoreChanged?.Invoke(_currentScore, totalEarned);
            OnComboChanged?.Invoke(_comboStreak);

            return true;
        }

        /// <summary>
        /// Hybrid Casual Skill #3: Detonates a 3x3 Cyber Bomb centered at <paramref name="center"/>,
        /// clearing up to 9 occupied cells in-place and deducting <paramref name="cost"/> points.
        /// </summary>
        public bool TryDetonateBomb3x3(Vector2Int center, int cost, out BombBlastResult result)
        {
            result = default;

            if ((uint)center.x >= GridSize || (uint)center.y >= GridSize || cost < 0 || _currentScore < cost)
            {
                return false;
            }

            ulong blastMask = 0UL;
            int destroyed = 0;

            int minX = Mathf.Max(0, center.x - 1);
            int maxX = Mathf.Min(GridSize - 1, center.x + 1);
            int minY = Mathf.Max(0, center.y - 1);
            int maxY = Mathf.Min(GridSize - 1, center.y + 1);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (_grid[x, y].IsOccupied)
                    {
                        blastMask |= 1UL << (y * GridSize + x);
                        destroyed++;
                    }
                }
            }

            if (destroyed == 0)
            {
                return false;
            }

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    _grid[x, y] = CellState.Empty;
                }
            }

            _occupiedMask &= ~blastMask;
            _currentScore -= cost;

            result = new BombBlastResult(center, blastMask, destroyed, cost, _currentScore);
            OnBombDetonated?.Invoke(result);
            OnScoreChanged?.Invoke(_currentScore, -cost);
            return true;
        }

        /// <summary>
        /// Computes the 64-bit preview mask of a 3x3 Cyber Bomb centered at <paramref name="center"/> (0 GC).
        /// </summary>
        public static ulong ComputeBombPreviewMask(Vector2Int center)
        {
            if ((uint)center.x >= GridSize || (uint)center.y >= GridSize)
            {
                return 0UL;
            }

            ulong mask = 0UL;
            int minX = Mathf.Max(0, center.x - 1);
            int maxX = Mathf.Min(GridSize - 1, center.x + 1);
            int minY = Mathf.Max(0, center.y - 1);
            int maxY = Mathf.Min(GridSize - 1, center.y + 1);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    mask |= 1UL << (y * GridSize + x);
                }
            }

            return mask;
        }

        /// <summary>
        /// Writes current 8x8 board state, score, and combo streak into <paramref name="snapshot"/> for Auto-Save.
        /// </summary>
        public void WriteSnapshot(SavedRunSnapshot snapshot)
        {
            const int total = GridSize * GridSize;
            snapshot.score = _currentScore;
            snapshot.comboStreak = _comboStreak;
            snapshot.movesSinceLastClear = _movesSinceLastClear;
            snapshot.cellOccupied = new bool[total];
            snapshot.cellPackedRgba = new int[total];

            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    int idx = y * GridSize + x;
                    CellState cell = _grid[x, y];
                    snapshot.cellOccupied[idx] = cell.IsOccupied;
                    snapshot.cellPackedRgba[idx] =
                        (cell.BlockColor.r << 24) |
                        (cell.BlockColor.g << 16) |
                        (cell.BlockColor.b << 8) |
                        cell.BlockColor.a;
                }
            }
        }

        /// <summary>
        /// Restores an auto-saved 8x8 board state, score, and combo streak cleanly.
        /// </summary>
        public void RestoreSnapshot(SavedRunSnapshot snapshot)
        {
            if (snapshot == null || snapshot.cellOccupied == null || snapshot.cellOccupied.Length != GridSize * GridSize)
            {
                ResetBoard();
                return;
            }

            _occupiedMask = 0UL;
            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    int idx = y * GridSize + x;
                    if (snapshot.cellOccupied[idx])
                    {
                        int packed = snapshot.cellPackedRgba != null && idx < snapshot.cellPackedRgba.Length
                            ? snapshot.cellPackedRgba[idx]
                            : unchecked((int)0x00F5FFFF);
                        var col = new Color32(
                            (byte)((packed >> 24) & 0xFF),
                            (byte)((packed >> 16) & 0xFF),
                            (byte)((packed >> 8) & 0xFF),
                            (byte)(packed & 0xFF));

                        _grid[x, y] = new CellState
                        {
                            IsOccupied = true,
                            BlockColor = col,
                            ColorId = (col.r << 16) | (col.g << 8) | col.b
                        };
                        _occupiedMask |= 1UL << idx;
                    }
                    else
                    {
                        _grid[x, y] = CellState.Empty;
                    }
                }
            }

            _currentScore = Mathf.Max(0, snapshot.score);
            _comboStreak = Mathf.Max(0, snapshot.comboStreak);
            _movesSinceLastClear = Mathf.Max(0, snapshot.movesSinceLastClear);

            OnBoardReset?.Invoke();
            OnScoreChanged?.Invoke(_currentScore, 0);
            OnComboChanged?.Invoke(_comboStreak);
        }

        /// <summary>
        /// Deducts points for Hybrid Casual skills (e.g., Rotate 90° or Reroll Tray).
        /// Returns false without modifying score if the player does not have enough points.
        /// </summary>
        public bool TrySpendPoints(int cost)
        {
            if (cost < 0 || _currentScore < cost)
            {
                return false;
            }

            if (cost == 0)
            {
                return true;
            }

            _currentScore -= cost;
            OnScoreChanged?.Invoke(_currentScore, -cost);
            return true;
        }

        /// <summary>
        /// Deadlock / Game Over detector: returns true if at least one shape in
        /// <paramref name="currentShapes"/> can be placed anywhere on the 8x8 board (at default rotation 0).
        /// Uses bounding-box pruning and zero allocations.
        /// </summary>
        public bool HasAnyValidMove(List<BlockShapeData> currentShapes)
        {
            if (currentShapes == null || currentShapes.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < currentShapes.Count; i++)
            {
                BlockShapeData shape = currentShapes[i];
                if (shape != null && HasValidPlacementForShape(shape, 0))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Rotation-aware deadlock detector used by <c>TrayManager</c> when shapes have been rotated via skill.
        /// Accepts a pre-allocated buffer to remain 0 GC.
        /// </summary>
        public bool HasAnyValidMove(ActiveShapeEntry[] activeEntries, int count)
        {
            if (activeEntries == null || count <= 0)
            {
                return false;
            }

            int clampedCount = Mathf.Min(count, activeEntries.Length);
            for (int i = 0; i < clampedCount; i++)
            {
                ActiveShapeEntry entry = activeEntries[i];
                if (entry.IsValid && HasValidPlacementForShape(entry.Shape, entry.RotationSteps))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Checks whether a single shape (at <paramref name="rotationSteps"/>) has at least one valid origin on the 8x8 grid.
        /// </summary>
        public bool HasValidPlacementForShape(BlockShapeData shape, int rotationSteps = 0)
        {
            if (shape == null || shape.CellCount == 0)
            {
                return false;
            }

            Vector2Int[] cells = shape.GetCellsForRotation(rotationSteps);
            Vector2Int bounds = shape.GetBoundsForRotation(rotationSteps);

            int maxOriginX = GridSize - bounds.x;
            int maxOriginY = GridSize - bounds.y;

            if (maxOriginX < 0 || maxOriginY < 0)
            {
                return false;
            }

            for (int y = 0; y <= maxOriginY; y++)
            {
                for (int x = 0; x <= maxOriginX; x++)
                {
                    if (CanPlaceCells(cells, x, y))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Helper to test bit membership for cell (x, y) inside a 64-bit board mask.
        /// </summary>
        public static bool IsBitSet(ulong mask, int x, int y)
        {
            return ((mask >> (y * GridSize + x)) & 1UL) != 0UL;
        }

        private bool CanPlaceCells(Vector2Int[] cells, int originX, int originY)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                int gx = originX + cells[i].x;
                int gy = originY + cells[i].y;

                if ((uint)gx >= GridSize || (uint)gy >= GridSize || _grid[gx, gy].IsOccupied)
                {
                    return false;
                }
            }

            return true;
        }

        private void ScanGridFullLines(
            out byte fullRowMask,
            out byte fullColMask,
            out ulong clearCellsMask,
            out int rowsCleared,
            out int colsCleared)
        {
            fullRowMask = 0;
            fullColMask = 0;
            clearCellsMask = 0UL;
            rowsCleared = 0;
            colsCleared = 0;

            // Scan all 8 horizontal rows directly from CellState[8, 8].
            for (int row = 0; row < GridSize; row++)
            {
                bool rowFull = true;
                for (int x = 0; x < GridSize; x++)
                {
                    if (!_grid[x, row].IsOccupied)
                    {
                        rowFull = false;
                        break;
                    }
                }

                if (rowFull)
                {
                    fullRowMask |= (byte)(1 << row);
                    clearCellsMask |= Row0Mask << (row * GridSize);
                    rowsCleared++;
                }
            }

            // Scan all 8 vertical columns directly from CellState[8, 8].
            for (int col = 0; col < GridSize; col++)
            {
                bool colFull = true;
                for (int y = 0; y < GridSize; y++)
                {
                    if (!_grid[col, y].IsOccupied)
                    {
                        colFull = false;
                        break;
                    }
                }

                if (colFull)
                {
                    fullColMask |= (byte)(1 << col);
                    clearCellsMask |= Col0Mask << col;
                    colsCleared++;
                }
            }
        }

        private static void ScanFullLines(
            ulong boardMask,
            out byte fullRowMask,
            out byte fullColMask,
            out ulong clearCellsMask,
            out int rowsCleared,
            out int colsCleared)
        {
            fullRowMask = 0;
            fullColMask = 0;
            clearCellsMask = 0UL;
            rowsCleared = 0;
            colsCleared = 0;

            for (int row = 0; row < GridSize; row++)
            {
                int shift = row * GridSize;
                if (((boardMask >> shift) & Row0Mask) == Row0Mask)
                {
                    fullRowMask |= (byte)(1 << row);
                    clearCellsMask |= Row0Mask << shift;
                    rowsCleared++;
                }
            }

            for (int col = 0; col < GridSize; col++)
            {
                if (((boardMask >> col) & Col0Mask) == Col0Mask)
                {
                    fullColMask |= (byte)(1 << col);
                    clearCellsMask |= Col0Mask << col;
                    colsCleared++;
                }
            }
        }

        private void ClearMarkedLines(byte fullRowMask, byte fullColMask)
        {
            for (int row = 0; row < GridSize; row++)
            {
                if ((fullRowMask & (1 << row)) == 0)
                {
                    continue;
                }

                for (int x = 0; x < GridSize; x++)
                {
                    _grid[x, row] = CellState.Empty;
                }
            }

            for (int col = 0; col < GridSize; col++)
            {
                if ((fullColMask & (1 << col)) == 0)
                {
                    continue;
                }

                for (int y = 0; y < GridSize; y++)
                {
                    _grid[col, y] = CellState.Empty;
                }
            }
        }
    }
}
