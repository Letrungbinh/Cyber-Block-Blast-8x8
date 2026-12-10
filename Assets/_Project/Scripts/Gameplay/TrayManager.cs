using System;
using System.Collections.Generic;
using CyberBlockBlast.Core;
using CyberBlockBlast.ScriptableObjects;
using UnityEngine;

namespace CyberBlockBlast.Gameplay
{
    public enum HybridSkillType
    {
        Rotate90,
        RerollTray,
        CyberBomb3x3
    }

    public enum TrayRefillMode
    {
        FillAllSlots,
        RerollOccupiedOnly
    }

    /// <summary>
    /// Manages the 3 bottom block tray slots, automatic refill when empty,
    /// Hybrid Casual score-powered skills (Rotate 90° and Reroll Tray),
    /// and zero-GC Deadlock detection via <see cref="GridManager.HasAnyValidMove"/>.
    /// </summary>
    public sealed class TrayManager : MonoBehaviour
    {
        public const int TraySize = 3;

        [Header("Core References")]
        [SerializeField] private GridManager gridManager;
        [SerializeField] private GridBoardView boardView;
        [SerializeField] private RectTransform dragLayer;
        [SerializeField] private DraggableBlock[] slots = new DraggableBlock[TraySize];

        [Header("Shape Catalog")]
        [SerializeField] private List<BlockShapeData> shapePool = new List<BlockShapeData>();
        [Tooltip("Guarantees at least 1 of the 3 newly spawned shapes can fit on the board if any shape in the pool fits.")]
        [SerializeField] private bool ensureAtLeastOnePlaceableOnRefill = true;

        [Header("Hybrid Casual Skill Costs (Points)")]
        [SerializeField, Min(0)] private int rotateSkillCost = 100;
        [SerializeField, Min(0)] private int rerollSkillCost = 150;
        [SerializeField, Min(0)] private int bombSkillCost = 250;
        [SerializeField] private bool rerollRefillsAllSlots = true;

        // Pre-allocated buffers to keep deadlock checks and spawning 0 GC.
        private readonly ActiveShapeEntry[] _activeEntriesBuffer = new ActiveShapeEntry[TraySize];
        private readonly List<BlockShapeData> _defaultRotationBuffer = new List<BlockShapeData>(TraySize);
        private readonly List<BlockShapeData> _placeableCandidatesBuffer = new List<BlockShapeData>(20);

        private int _remainingInTray;
        private bool _isGameActive;
        private bool _isBombTargeting;
        private bool _expandedPoolInitialized;

        public int RotateSkillCost => rotateSkillCost;
        public int RerollSkillCost => rerollSkillCost;
        public int BombSkillCost => bombSkillCost;
        public int RemainingInTray => _remainingInTray;
        public bool IsBombTargeting => _isBombTargeting;
        public IReadOnlyList<BlockShapeData> ShapePool => shapePool;

        public event Action<PlacementResult> OnBlockPlaced;
        public event Action<BombBlastResult> OnBombSkillDetonated;
        public event Action<bool> OnBombTargetingChanged;
        public event Action OnBlockDragStarted;
        public event Action OnBlockInvalidDrop;
        public event Action OnDeadlockDetected;
        public event Action OnTrayStateChanged;
        public event Action<HybridSkillType, int> OnSkillActivated; // (skillType, pointsSpent)

        private void Awake()
        {
            EnsureExpanded15ShapeCatalog();
            InitializeSlots();
        }

        /// <summary>
        /// Programmatic initializer used by Editor setup tools or runtime bootstrappers.
        /// </summary>
        public void Configure(
            GridManager manager,
            GridBoardView view,
            RectTransform dragOverlay,
            DraggableBlock[] traySlots,
            List<BlockShapeData> shapes)
        {
            gridManager = manager;
            boardView = view;
            dragLayer = dragOverlay;

            if (traySlots != null && traySlots.Length == TraySize)
            {
                slots = traySlots;
            }

            if (shapes != null)
            {
                shapePool = shapes;
            }

            EnsureExpanded15ShapeCatalog();
            InitializeSlots();
        }

        /// <summary>
        /// Starts or restarts the tray for a fresh match.
        /// </summary>
        public void StartNewGame()
        {
            _isGameActive = true;
            CancelBombTargetingMode();
            EnsureExpanded15ShapeCatalog();
            InitializeSlots();
            SetAllSlotsInteractable(true);
            RefillTray(TrayRefillMode.FillAllSlots);
            EvaluateBoardAndDeadlock();
        }

        /// <summary>
        /// Restores an auto-saved tray snapshot cleanly so the player resumes with the exact remaining shapes.
        /// </summary>
        public bool RestoreFromSnapshot(SavedRunSnapshot snapshot)
        {
            if (snapshot == null || snapshot.trayShapeNames == null || snapshot.trayShapeNames.Length != TraySize)
            {
                return false;
            }

            _isGameActive = true;
            CancelBombTargetingMode();
            EnsureExpanded15ShapeCatalog();
            InitializeSlots();
            SetAllSlotsInteractable(true);

            _remainingInTray = 0;
            for (int i = 0; i < slots.Length && i < TraySize; i++)
            {
                DraggableBlock slot = slots[i];
                if (slot == null) continue;

                string savedName = snapshot.trayShapeNames[i];
                int savedRot = snapshot.trayRotations != null && i < snapshot.trayRotations.Length
                    ? snapshot.trayRotations[i]
                    : 0;

                if (string.IsNullOrEmpty(savedName))
                {
                    slot.Consume();
                    continue;
                }

                BlockShapeData shape = FindShapeByName(savedName);
                if (shape != null)
                {
                    slot.SetShape(shape, savedRot);
                    _remainingInTray++;
                }
                else
                {
                    slot.Consume();
                }
            }

            if (_remainingInTray == 0)
            {
                RefillTray(TrayRefillMode.FillAllSlots);
            }

            EvaluateBoardAndDeadlock();
            return true;
        }

        /// <summary>
        /// Writes the 3 tray slots into <paramref name="snapshot"/> for Auto-Save persistence.
        /// </summary>
        public void WriteTraySnapshot(SavedRunSnapshot snapshot)
        {
            snapshot.trayShapeNames = new string[TraySize];
            snapshot.trayRotations = new int[TraySize];

            for (int i = 0; i < TraySize && i < slots.Length; i++)
            {
                DraggableBlock slot = slots[i];
                if (slot != null && slot.HasShape)
                {
                    snapshot.trayShapeNames[i] = slot.ShapeData.ShapeName;
                    snapshot.trayRotations[i] = slot.RotationSteps;
                }
                else
                {
                    snapshot.trayShapeNames[i] = string.Empty;
                    snapshot.trayRotations[i] = 0;
                }
            }
        }

        /// <summary>
        /// Locks all tray interactions (called when Game Over or Lobby activates).
        /// </summary>
        public void LockTray()
        {
            _isGameActive = false;
            CancelBombTargetingMode();
            SetAllSlotsInteractable(false);
            OnTrayStateChanged?.Invoke();
        }

        /// <summary>
        /// Invoked by <see cref="DraggableBlock"/> when dropped over a valid preview cell.
        /// </summary>
        public bool TryCommitPlacement(DraggableBlock block, Vector2Int origin)
        {
            if (!_isGameActive || block == null || !block.HasShape || gridManager == null)
            {
                return false;
            }

            if (!gridManager.TryPlaceShape(block.ShapeData, origin, out PlacementResult result, block.RotationSteps))
            {
                return false;
            }

            block.Consume();
            _remainingInTray = Mathf.Max(0, _remainingInTray - 1);

            OnBlockPlaced?.Invoke(result);

            if (_remainingInTray == 0)
            {
                RefillTray(TrayRefillMode.FillAllSlots);
            }

            EvaluateBoardAndDeadlock();
            return true;
        }

        /// <summary>
        /// Returns true if the player has enough points and at least one rotatable shape in the tray.
        /// </summary>
        public bool CanUseRotateSkill(int targetSlotIndex = -1)
        {
            if (!_isGameActive || gridManager == null || gridManager.CurrentScore < rotateSkillCost)
            {
                return false;
            }

            if (targetSlotIndex >= 0 && targetSlotIndex < slots.Length)
            {
                DraggableBlock slot = slots[targetSlotIndex];
                return slot != null && slot.HasShape && slot.ShapeData.HasDistinctRotations;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                DraggableBlock slot = slots[i];
                if (slot != null && slot.HasShape && slot.ShapeData.HasDistinctRotations)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Hybrid Casual Skill #1: Spends score points to rotate rotatable blocks in the tray 90° clockwise.
        /// Pass <paramref name="targetSlotIndex"/> = -1 to rotate all active rotatable blocks in one tap.
        /// </summary>
        public bool TryUseRotateSkill(int targetSlotIndex = -1)
        {
            if (!CanUseRotateSkill(targetSlotIndex))
            {
                return false;
            }

            if (!gridManager.TrySpendPoints(rotateSkillCost))
            {
                return false;
            }

            bool rotatedAny = false;

            if (targetSlotIndex >= 0 && targetSlotIndex < slots.Length)
            {
                rotatedAny = slots[targetSlotIndex].RotateClockwise90();
            }
            else
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] != null && slots[i].HasShape && slots[i].RotateClockwise90())
                    {
                        rotatedAny = true;
                    }
                }
            }

            if (rotatedAny)
            {
                OnSkillActivated?.Invoke(HybridSkillType.Rotate90, rotateSkillCost);
                EvaluateBoardAndDeadlock();
            }

            return rotatedAny;
        }

        /// <summary>
        /// Returns true if the player has enough points to swap the current tray for new blocks.
        /// </summary>
        public bool CanUseRerollSkill()
        {
            return _isGameActive &&
                   gridManager != null &&
                   gridManager.CurrentScore >= rerollSkillCost &&
                   shapePool != null &&
                   shapePool.Count > 0 &&
                   _remainingInTray > 0;
        }

        /// <summary>
        /// Hybrid Casual Skill #2: Spends score points to replace tray blocks with a fresh set.
        /// </summary>
        public bool TryUseRerollSkill()
        {
            if (!CanUseRerollSkill())
            {
                return false;
            }

            if (!gridManager.TrySpendPoints(rerollSkillCost))
            {
                return false;
            }

            RefillTray(rerollRefillsAllSlots ? TrayRefillMode.FillAllSlots : TrayRefillMode.RerollOccupiedOnly);
            OnSkillActivated?.Invoke(HybridSkillType.RerollTray, rerollSkillCost);
            EvaluateBoardAndDeadlock();
            return true;
        }

        /// <summary>
        /// Returns true if the player has enough points and the board has occupied cells for Cyber Bomb 3x3.
        /// </summary>
        public bool CanUseBombSkill()
        {
            return _isGameActive &&
                   gridManager != null &&
                   gridManager.CurrentScore >= bombSkillCost &&
                   gridManager.HasAnyOccupiedCell;
        }

        /// <summary>
        /// Toggles interactive 3x3 Bomb targeting mode on the board (clicking again cancels without cost).
        /// </summary>
        public bool ToggleBombTargetingMode()
        {
            if (_isBombTargeting)
            {
                CancelBombTargetingMode();
                return false;
            }

            if (!CanUseBombSkill())
            {
                return false;
            }

            _isBombTargeting = true;
            SetAllSlotsInteractable(false);
            if (boardView != null)
            {
                boardView.SetBombTargetingMode(true);
            }

            OnBombTargetingChanged?.Invoke(true);
            OnTrayStateChanged?.Invoke();
            return true;
        }

        public void CancelBombTargetingMode()
        {
            if (!_isBombTargeting)
            {
                return;
            }

            _isBombTargeting = false;
            if (boardView != null)
            {
                boardView.SetBombTargetingMode(false);
            }

            if (_isGameActive)
            {
                SetAllSlotsInteractable(true);
            }

            OnBombTargetingChanged?.Invoke(false);
            OnTrayStateChanged?.Invoke();
        }

        /// <summary>
        /// Hybrid Casual Skill #3: Detonates the 3x3 Cyber Bomb centered at <paramref name="center"/>.
        /// </summary>
        public bool TryDetonateBombAt(Vector2Int center)
        {
            if (!_isBombTargeting || !_isGameActive || gridManager == null)
            {
                return false;
            }

            if (!gridManager.TryDetonateBomb3x3(center, bombSkillCost, out BombBlastResult blast))
            {
                return false;
            }

            _isBombTargeting = false;
            if (boardView != null)
            {
                boardView.SetBombTargetingMode(false);
            }

            SetAllSlotsInteractable(true);
            OnBombTargetingChanged?.Invoke(false);
            OnBombSkillDetonated?.Invoke(blast);
            OnSkillActivated?.Invoke(HybridSkillType.CyberBomb3x3, bombSkillCost);
            EvaluateBoardAndDeadlock();
            return true;
        }

        /// <summary>
        /// Generates new shapes for the tray (either all 3 slots or only currently occupied slots).
        /// </summary>
        public void RefillTray(TrayRefillMode refillMode = TrayRefillMode.FillAllSlots)
        {
            if (shapePool == null || shapePool.Count == 0 || slots == null)
            {
                Debug.LogWarning("[TrayManager] ShapePool is empty. Assign BlockShapeData assets in the Inspector.");
                return;
            }

            _remainingInTray = 0;
            bool anyPlaceable = false;
            int firstOccupiedIndex = -1;

            for (int i = 0; i < slots.Length; i++)
            {
                DraggableBlock slot = slots[i];
                if (slot == null)
                {
                    continue;
                }

                if (refillMode == TrayRefillMode.RerollOccupiedOnly && !slot.HasShape)
                {
                    continue;
                }

                BlockShapeData picked = PickWeightedRandomShape(avoidShape: slot.ShapeData);
                int randomRotation = (picked != null && picked.HasDistinctRotations)
                    ? UnityEngine.Random.Range(0, 4)
                    : 0;

                slot.SetShape(picked, randomRotation);
                if (picked != null)
                {
                    if (firstOccupiedIndex < 0)
                    {
                        firstOccupiedIndex = i;
                    }

                    _remainingInTray++;
                    if (gridManager != null && gridManager.HasValidPlacementForShape(picked, randomRotation))
                    {
                        anyPlaceable = true;
                    }
                }
            }

            // Anti-frustration safeguard: ensure at least 1 piece fits if the board still has room for any shape.
            if (ensureAtLeastOnePlaceableOnRefill &&
                !anyPlaceable &&
                gridManager != null &&
                firstOccupiedIndex >= 0 &&
                slots[firstOccupiedIndex] != null)
            {
                BlockShapeData guaranteed = FindRandomPlaceableShape(out int validRotation);
                if (guaranteed != null)
                {
                    slots[firstOccupiedIndex].SetShape(guaranteed, validRotation);
                }
            }

            OnTrayStateChanged?.Invoke();
        }

        private void EvaluateBoardAndDeadlock()
        {
            if (gridManager == null)
            {
                return;
            }

            int activeCount = 0;
            bool allDefaultRotation = true;
            _defaultRotationBuffer.Clear();

            for (int i = 0; i < slots.Length; i++)
            {
                DraggableBlock slot = slots[i];
                if (slot == null || !slot.HasShape)
                {
                    continue;
                }

                bool canPlaceSlot = gridManager.HasValidPlacementForShape(slot.ShapeData, slot.RotationSteps);
                slot.SetPlaceableVisual(canPlaceSlot);

                _activeEntriesBuffer[activeCount++] = new ActiveShapeEntry(slot.ShapeData, slot.RotationSteps);
                _defaultRotationBuffer.Add(slot.ShapeData);

                if (slot.RotationSteps != 0)
                {
                    allDefaultRotation = false;
                }
            }

            OnTrayStateChanged?.Invoke();

            if (activeCount == 0)
            {
                return;
            }

            bool hasValidMove = allDefaultRotation
                ? gridManager.HasAnyValidMove(_defaultRotationBuffer)
                : gridManager.HasAnyValidMove(_activeEntriesBuffer, activeCount);

            if (!hasValidMove)
            {
                LockTray();
                OnDeadlockDetected?.Invoke();
            }
        }

        private BlockShapeData PickWeightedRandomShape(BlockShapeData avoidShape)
        {
            if (shapePool.Count == 1)
            {
                return shapePool[0];
            }

            int score = gridManager != null ? gridManager.CurrentScore : 0;
            int dynamicTotal = 0;
            for (int i = 0; i < shapePool.Count; i++)
            {
                if (shapePool[i] != null)
                {
                    dynamicTotal += GetDynamicWeight(shapePool[i], score);
                }
            }

            // Try up to 3 rolls to avoid repeating the exact same shape on a Reroll.
            BlockShapeData chosen = shapePool[0];
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int roll = UnityEngine.Random.Range(0, Mathf.Max(1, dynamicTotal));
                int cumulative = 0;

                for (int i = 0; i < shapePool.Count; i++)
                {
                    BlockShapeData candidate = shapePool[i];
                    if (candidate == null) continue;

                    cumulative += GetDynamicWeight(candidate, score);
                    if (roll < cumulative)
                    {
                        chosen = candidate;
                        break;
                    }
                }

                if (chosen != avoidShape)
                {
                    break;
                }
            }

            return chosen;
        }

        /// <summary>
        /// Progressive difficulty scaling: early game favors smaller 1-4 cell shapes;
        /// high scores (>1200) gradually boost large strategic shapes (5-9 cells).
        /// </summary>
        private static int GetDynamicWeight(BlockShapeData shape, int currentScore)
        {
            int baseWeight = shape.SpawnWeight;
            int cells = shape.CellCount;

            if (currentScore < 600)
            {
                if (cells >= 6) return Mathf.Max(2, baseWeight / 2);
                if (cells <= 3) return baseWeight + 4;
            }
            else if (currentScore >= 1800)
            {
                if (cells >= 5) return baseWeight + 5;
                if (cells == 1) return Mathf.Max(4, baseWeight - 4);
            }

            return baseWeight;
        }

        /// <summary>
        /// Automatically supplements the 7 extended Block Blast shapes if an existing scene only holds the original 8.
        /// Ensures instant 15-shape gameplay with zero manual Inspector reassignment.
        /// </summary>
        private void EnsureExpanded15ShapeCatalog()
        {
            if (_expandedPoolInitialized || shapePool == null)
            {
                return;
            }

            _expandedPoolInitialized = true;
            if (shapePool.Count >= 15)
            {
                return;
            }

            TryAddRuntimeShape("Domino 1x2", new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) }, "#00FFC6", 13, true);
            TryAddRuntimeShape("Long Bar 1x5", new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0), new Vector2Int(4, 0) }, "#00D4FF", 7, true);
            TryAddRuntimeShape("Big Corner L 3x3", new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0), new Vector2Int(2, 0) }, "#FFA600", 7, true);
            TryAddRuntimeShape("Z-Shape 3x2", new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 0), new Vector2Int(2, 0) }, "#FF477E", 9, true);
            TryAddRuntimeShape("S-Shape 3x2", new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(2, 1) }, "#A3FF12", 9, true);
            TryAddRuntimeShape("Rect 2x3", new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(0, 2), new Vector2Int(1, 2) }, "#8B5CF6", 7, true);
            TryAddRuntimeShape("Diagonal 2x2", new[] { new Vector2Int(0, 0), new Vector2Int(1, 1) }, "#38BDF8", 8, true);
        }

        private void TryAddRuntimeShape(string shapeName, Vector2Int[] cells, string hexColor, int weight, bool canRotate)
        {
            if (FindShapeByName(shapeName) != null)
            {
                return;
            }

            var data = ScriptableObject.CreateInstance<BlockShapeData>();
            data.name = shapeName;
            ColorUtility.TryParseHtmlString(hexColor, out Color color);
            data.Configure(shapeName, cells, color, weight, canRotate);
            shapePool.Add(data);
        }

        private BlockShapeData FindShapeByName(string shapeName)
        {
            if (shapePool == null || string.IsNullOrEmpty(shapeName))
            {
                return null;
            }

            for (int i = 0; i < shapePool.Count; i++)
            {
                if (shapePool[i] != null && string.Equals(shapePool[i].ShapeName, shapeName, StringComparison.Ordinal))
                {
                    return shapePool[i];
                }
            }

            return null;
        }

        private BlockShapeData FindRandomPlaceableShape(out int validRotation)
        {
            validRotation = 0;
            _placeableCandidatesBuffer.Clear();

            for (int i = 0; i < shapePool.Count; i++)
            {
                BlockShapeData candidate = shapePool[i];
                if (candidate == null)
                {
                    continue;
                }

                if (gridManager.HasValidPlacementForShape(candidate, 0))
                {
                    _placeableCandidatesBuffer.Add(candidate);
                }
            }

            if (_placeableCandidatesBuffer.Count > 0)
            {
                int pick = UnityEngine.Random.Range(0, _placeableCandidatesBuffer.Count);
                return _placeableCandidatesBuffer[pick];
            }

            // Fallback: check rotated variants of rotatable shapes.
            for (int i = 0; i < shapePool.Count; i++)
            {
                BlockShapeData candidate = shapePool[i];
                if (candidate == null || !candidate.HasDistinctRotations)
                {
                    continue;
                }

                for (int rot = 1; rot < 4; rot++)
                {
                    if (gridManager.HasValidPlacementForShape(candidate, rot))
                    {
                        validRotation = rot;
                        return candidate;
                    }
                }
            }

            return null;
        }

        private void InitializeSlots()
        {
            if (slots == null)
            {
                return;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null)
                {
                    continue;
                }

                RectTransform homeParent = slots[i].transform.parent as RectTransform;
                slots[i].Initialize(i, this, boardView, homeParent, dragLayer);
                slots[i].OnDragStarted -= HandleSlotDragStarted;
                slots[i].OnInvalidDrop -= HandleSlotInvalidDrop;
                slots[i].OnDragStarted += HandleSlotDragStarted;
                slots[i].OnInvalidDrop += HandleSlotInvalidDrop;
            }
        }

        private void HandleSlotDragStarted() => OnBlockDragStarted?.Invoke();
        private void HandleSlotInvalidDrop() => OnBlockInvalidDrop?.Invoke();

        private void SetAllSlotsInteractable(bool interactable)
        {
            if (slots == null)
            {
                return;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null)
                {
                    slots[i].SetInteractable(interactable);
                }
            }
        }
    }
}
