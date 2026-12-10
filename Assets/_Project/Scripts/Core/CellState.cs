using System;
using UnityEngine;

namespace CyberBlockBlast.Core
{
    /// <summary>
    /// Represents the pure logical state of a single cell on the 8x8 board.
    /// Value type stored directly inside <c>CellState[8, 8]</c> with zero heap allocation.
    /// </summary>
    [Serializable]
    public struct CellState
    {
        public bool IsOccupied;
        public Color32 BlockColor;
        public int ColorId;

        public static readonly CellState Empty = new CellState
        {
            IsOccupied = false,
            BlockColor = new Color32(0, 0, 0, 0),
            ColorId = 0
        };
    }

    /// <summary>
    /// Lightweight value-type entry pairing a shape asset with its runtime clockwise rotation steps (0..3).
    /// Avoids mutating ScriptableObject assets when players use the Rotate 90° skill.
    /// </summary>
    public readonly struct ActiveShapeEntry
    {
        public readonly ScriptableObjects.BlockShapeData Shape;
        public readonly int RotationSteps;

        public bool IsValid => Shape != null && Shape.CellCount > 0;

        public ActiveShapeEntry(ScriptableObjects.BlockShapeData shape, int rotationSteps = 0)
        {
            Shape = shape;
            RotationSteps = rotationSteps & 3;
        }
    }

    /// <summary>
    /// Zero-GC stack-allocated preview result computed while dragging a block over the 8x8 grid.
    /// Bitmasks encode all 64 cells (bit index = y * 8 + x) with zero array or list allocations.
    /// </summary>
    public readonly struct PreviewResult
    {
        public readonly bool IsValid;
        public readonly Vector2Int Origin;
        public readonly ulong GhostCellsMask;
        public readonly ulong ClearLinesMask;
        public readonly byte ClearedRowMask;
        public readonly byte ClearedColMask;
        public readonly int ProjectedRowClears;
        public readonly int ProjectedColumnClears;
        public readonly int ProjectedLineClears;

        public static readonly PreviewResult Invalid = default;

        public PreviewResult(
            bool isValid,
            Vector2Int origin,
            ulong ghostCellsMask,
            ulong clearLinesMask,
            byte clearedRowMask,
            byte clearedColMask,
            int projectedRowClears,
            int projectedColumnClears)
        {
            IsValid = isValid;
            Origin = origin;
            GhostCellsMask = ghostCellsMask;
            ClearLinesMask = clearLinesMask;
            ClearedRowMask = clearedRowMask;
            ClearedColMask = clearedColMask;
            ProjectedRowClears = projectedRowClears;
            ProjectedColumnClears = projectedColumnClears;
            ProjectedLineClears = projectedRowClears + projectedColumnClears;
        }
    }

    /// <summary>
    /// Immutable summary returned after placing a block on the 8x8 board.
    /// Tracks horizontal row clears, vertical column clears, simultaneous cross clears, and combos.
    /// </summary>
    public readonly struct PlacementResult
    {
        public readonly Vector2Int Origin;
        public readonly int PlacedCellCount;
        public readonly ulong PlacedCellsMask;
        public readonly int RowsCleared;
        public readonly int ColumnsCleared;
        public readonly int LinesCleared;
        public readonly byte ClearedRowMask;
        public readonly byte ClearedColMask;
        public readonly ulong ClearedCellsMask;
        public readonly int ComboStreak;
        public readonly float ComboMultiplier;
        public readonly int PointsEarned;
        public readonly int TotalScore;
        public readonly bool IsCrossClear;
        public readonly bool IsAllClear;
        public readonly Color32 BlockColor;

        public PlacementResult(
            Vector2Int origin,
            int placedCellCount,
            ulong placedCellsMask,
            int rowsCleared,
            int columnsCleared,
            byte clearedRowMask,
            byte clearedColMask,
            ulong clearedCellsMask,
            int comboStreak,
            float comboMultiplier,
            int pointsEarned,
            int totalScore,
            bool isCrossClear,
            bool isAllClear,
            Color32 blockColor)
        {
            Origin = origin;
            PlacedCellCount = placedCellCount;
            PlacedCellsMask = placedCellsMask;
            RowsCleared = rowsCleared;
            ColumnsCleared = columnsCleared;
            LinesCleared = rowsCleared + columnsCleared;
            ClearedRowMask = clearedRowMask;
            ClearedColMask = clearedColMask;
            ClearedCellsMask = clearedCellsMask;
            ComboStreak = comboStreak;
            ComboMultiplier = comboMultiplier;
            PointsEarned = pointsEarned;
            TotalScore = totalScore;
            IsCrossClear = isCrossClear;
            IsAllClear = isAllClear;
            BlockColor = blockColor;
        }
    }

    /// <summary>
    /// Immutable summary returned after detonating the Hybrid Casual Cyber Bomb 3x3 skill.
    /// </summary>
    public readonly struct BombBlastResult
    {
        public readonly Vector2Int Center;
        public readonly ulong DestroyedCellsMask;
        public readonly int DestroyedCellCount;
        public readonly int PointsSpent;
        public readonly int RemainingScore;

        public BombBlastResult(
            Vector2Int center,
            ulong destroyedCellsMask,
            int destroyedCellCount,
            int pointsSpent,
            int remainingScore)
        {
            Center = center;
            DestroyedCellsMask = destroyedCellsMask;
            DestroyedCellCount = destroyedCellCount;
            PointsSpent = pointsSpent;
            RemainingScore = remainingScore;
        }
    }
}
