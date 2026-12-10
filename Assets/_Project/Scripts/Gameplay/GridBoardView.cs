using System;
using CyberBlockBlast.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CyberBlockBlast.Gameplay
{
    /// <summary>
    /// Unity UI presenter for the 8x8 grid, strictly decoupled from <see cref="GridManager"/> rules.
    /// Pre-allocates and reuses all 64 <see cref="GridCellView"/> cells once on startup for 0 GC allocation
    /// during dragging, Ghost Preview rendering, Line-Clear Anticipation Highlighting, and Bomb 3x3 targeting.
    /// </summary>
    public sealed class GridBoardView : MonoBehaviour,
        IPointerMoveHandler,
        IPointerClickHandler,
        IPointerExitHandler
    {
        private const int GridSize = GridManager.GridSize;
        private const int TotalCells = GridSize * GridSize;

        [Header("References")]
        [SerializeField] private GridManager gridManager;
        [SerializeField] private RectTransform cellsContainer;
        [SerializeField] private GridCellView cellPrefab;
        [SerializeField] private Sprite fallbackCellSprite;

        [Header("8x8 Layout Settings")]
        [SerializeField, Min(16f)] private float cellSize = 96f;
        [SerializeField, Min(0f)] private float cellSpacing = 8f;
        [SerializeField] private Color emptyCellColor = new Color(0.09f, 0.15f, 0.31f, 0.94f);
        [SerializeField] private Color emptyCellAltColor = new Color(0.11f, 0.18f, 0.37f, 0.94f);
        [SerializeField] private Sprite emptySocketSprite;

        // Fixed reusable 64-cell pool (indexed [x, y] and flat [y * 8 + x]).
        private readonly GridCellView[,] _cells = new GridCellView[GridSize, GridSize];
        private readonly GridCellView[] _flatCells = new GridCellView[TotalCells];
        private readonly Color[,] _lastOccupiedColors = new Color[GridSize, GridSize];

        private RectTransform _containerRect;
        private RectTransform _boardFrameRect;
        private UnityEngine.UI.Image _boardFrameImage;
        private Vector2 _boardRestAnchoredPos;
        private bool _boardRestCaptured;
        private Vector2 _firstCellCenter;
        private float _cellStep;
        private bool _isBuilt;

        // Bitmask tracking which cells currently display preview/highlight so updates touch ONLY dirty cells.
        private ulong _activePreviewDirtyMask;
        private ulong _activeClearHighlightMask;
        private bool _hasActiveAnimations;

        // Cyber Bomb 3x3 targeting state.
        private bool _isBombTargetingMode;
        private bool _hasLastBombHover;
        private Vector2Int _lastBombHoverCell;
        private static readonly Color BombPreviewColor = new Color(1f, 0.36f, 0.08f, 1f);

        // Zero-GC damped micro-shake when clearing lines / combos / bombs.
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeMagnitude;

        public GridManager GridManager => gridManager;
        public float CellSize => cellSize;
        public float CellSpacing => cellSpacing;
        public float CellStep => _cellStep > 0f ? _cellStep : cellSize + cellSpacing;
        public bool IsBombTargetingMode => _isBombTargetingMode;

        public event Action<Vector2Int> OnBombCellClicked;

        private void Awake()
        {
            EnsureBoardBuilt();
        }

        private void OnEnable()
        {
            SubscribeGridEvents();
        }

        private void OnDisable()
        {
            UnsubscribeGridEvents();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_hasActiveAnimations)
            {
                bool anyRunning = false;

                for (int i = 0; i < TotalCells; i++)
                {
                    GridCellView cell = _flatCells[i];
                    if (cell != null && cell.IsAnimating && cell.TickAnimation(dt))
                    {
                        anyRunning = true;
                    }
                }

                _hasActiveAnimations = anyRunning;
            }

            // Smooth pulsing energy on rows/columns about to clear (0 GC).
            if (_activeClearHighlightMask != 0UL)
            {
                float pulse01 = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f);
                ulong mask = _activeClearHighlightMask;
                for (int y = 0; y < GridSize; y++)
                {
                    int rowShift = y * GridSize;
                    if (((mask >> rowShift) & 0xFFUL) == 0UL)
                    {
                        continue;
                    }

                    for (int x = 0; x < GridSize; x++)
                    {
                        if ((mask & (1UL << (rowShift + x))) != 0UL)
                        {
                            _cells[x, y].SetClearHighlightPulse(pulse01);
                        }
                    }
                }
            }

            // Crisp damped micro-shake when clearing lines or combos (0 GC).
            if (_shakeTimer > 0f && _boardFrameRect != null)
            {
                _shakeTimer -= dt;
                if (_shakeTimer <= 0f)
                {
                    _shakeTimer = 0f;
                    _boardFrameRect.anchoredPosition = _boardRestAnchoredPos;
                }
                else
                {
                    float progress = _shakeTimer / Mathf.Max(0.01f, _shakeDuration);
                    float amp = _shakeMagnitude * progress;
                    float ox = Mathf.Sin(Time.unscaledTime * 72f) * amp;
                    float oy = Mathf.Cos(Time.unscaledTime * 61f) * amp * 0.7f;
                    _boardFrameRect.anchoredPosition = new Vector2(_boardRestAnchoredPos.x + ox, _boardRestAnchoredPos.y + oy);
                }
            }
        }

        /// <summary>
        /// Updates the 8x8 cell dimensions and repositions all 64 reused cells in-place (0 GC).
        /// Also refreshes the resting board position used by micro-shake effects.
        /// </summary>
        public void ResizeBoardLayout(float newCellSize, float newCellSpacing)
        {
            EnsureBoardBuilt();

            cellSize = Mathf.Max(16f, newCellSize);
            cellSpacing = Mathf.Max(0f, newCellSpacing);
            _cellStep = cellSize + cellSpacing;

            float boardExtent = GridSize * cellSize + (GridSize - 1) * cellSpacing;
            if (_containerRect != null)
            {
                _containerRect.sizeDelta = new Vector2(boardExtent, boardExtent);
                _containerRect.anchoredPosition = Vector2.zero;
            }

            if (_boardFrameRect != null)
            {
                _boardRestAnchoredPos = _boardFrameRect.anchoredPosition;
                _boardRestCaptured = true;
            }

            float halfSpan = (GridSize - 1) * _cellStep * 0.5f;
            _firstCellCenter = new Vector2(-halfSpan, -halfSpan);

            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    GridCellView cell = _cells[x, y];
                    if (cell == null)
                    {
                        continue;
                    }

                    RectTransform cellRect = cell.RectTransform;
                    cellRect.sizeDelta = new Vector2(cellSize, cellSize);
                    cellRect.anchoredPosition = new Vector2(
                        _firstCellCenter.x + x * _cellStep,
                        _firstCellCenter.y + y * _cellStep);
                }
            }
        }

        /// <summary>
        /// Upgrades all 64 cells with glossy jewel blocks, recessed sockets, and 2-tone checkerboard rhythm.
        /// </summary>
        public void ApplyNeonThemeSprites(
            Sprite glossyBlockSprite,
            Sprite socketSprite,
            Color evenEmptyColor,
            Color oddEmptyColor)
        {
            EnsureBoardBuilt();

            if (glossyBlockSprite != null)
            {
                fallbackCellSprite = glossyBlockSprite;
            }

            if (socketSprite != null)
            {
                emptySocketSprite = socketSprite;
            }

            emptyCellColor = evenEmptyColor;
            emptyCellAltColor = oddEmptyColor;

            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    GridCellView cell = _cells[x, y];
                    if (cell != null)
                    {
                        Color socketTint = ((x + y) & 1) == 0 ? emptyCellColor : emptyCellAltColor;
                        cell.ApplyNeonVisualSkin(fallbackCellSprite, emptySocketSprite, socketTint);
                    }
                }
            }
        }

        /// <summary>
        /// Programmatic initializer used by Editor setup tools or runtime bootstrappers.
        /// </summary>
        public void Configure(
            GridManager manager,
            RectTransform container,
            float newCellSize,
            float newCellSpacing,
            GridCellView prefab = null,
            Sprite customCellSprite = null)
        {
            UnsubscribeGridEvents();
            gridManager = manager;
            cellsContainer = container != null ? container : (transform as RectTransform);
            cellSize = Mathf.Max(16f, newCellSize);
            cellSpacing = Mathf.Max(0f, newCellSpacing);
            if (prefab != null)
            {
                cellPrefab = prefab;
            }

            if (customCellSprite != null)
            {
                fallbackCellSprite = customCellSprite;
            }

            SubscribeGridEvents();
            EnsureBoardBuilt();
            SyncAllCellsFromModel();
        }

        /// <summary>
        /// Builds or binds the 64 reusable <see cref="GridCellView"/> instances once.
        /// Uses explicit anchored coordinates (bottom-left = (0,0), top-right = (7,7)) so Unity never
        /// triggers costly GridLayoutGroup rebuilds during gameplay.
        /// </summary>
        public void EnsureBoardBuilt()
        {
            if (_isBuilt)
            {
                return;
            }

            _containerRect = cellsContainer != null ? cellsContainer : (transform as RectTransform);
            _boardFrameRect = transform as RectTransform;
            _boardFrameImage = GetComponent<UnityEngine.UI.Image>();
            if (_boardFrameRect != null && !_boardRestCaptured)
            {
                _boardRestAnchoredPos = _boardFrameRect.anchoredPosition;
                _boardRestCaptured = true;
            }

            _cellStep = cellSize + cellSpacing;

            float boardExtent = GridSize * cellSize + (GridSize - 1) * cellSpacing;
            if (_containerRect != null && _containerRect.rect.width <= 0.1f)
            {
                _containerRect.sizeDelta = new Vector2(boardExtent, boardExtent);
            }

            float halfSpan = (GridSize - 1) * _cellStep * 0.5f;
            _firstCellCenter = new Vector2(-halfSpan, -halfSpan);

            // Reuse existing pre-built children if present (e.g., created by the Quick Setup Editor tool).
            int existingCount = _containerRect != null ? _containerRect.childCount : 0;
            bool reuseExisting = existingCount >= TotalCells;

            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    int index = y * GridSize + x;
                    GridCellView cellView = null;

                    if (reuseExisting)
                    {
                        cellView = _containerRect.GetChild(index).GetComponent<GridCellView>();
                    }

                    if (cellView == null)
                    {
                        cellView = CreateCellInstance(x, y);
                    }

                    RectTransform cellRect = cellView.RectTransform;
                    cellRect.anchorMin = new Vector2(0.5f, 0.5f);
                    cellRect.anchorMax = new Vector2(0.5f, 0.5f);
                    cellRect.pivot = new Vector2(0.5f, 0.5f);
                    cellRect.sizeDelta = new Vector2(cellSize, cellSize);
                    cellRect.anchoredPosition = new Vector2(
                        _firstCellCenter.x + x * _cellStep,
                        _firstCellCenter.y + y * _cellStep);
                    cellRect.localScale = Vector3.one;

                    _cells[x, y] = cellView;
                    _flatCells[index] = cellView;

                    Color socketTint = ((x + y) & 1) == 0 ? emptyCellColor : emptyCellAltColor;
                    cellView.ApplyNeonVisualSkin(fallbackCellSprite, emptySocketSprite, socketTint);
                }
            }

            _isBuilt = true;
            SyncAllCellsFromModel();
        }

        /// <summary>
        /// Converts the world-space center of a dragged block's logical (0, 0) cell into
        /// the nearest candidate (x, y) grid origin. Strictly 0 GC allocations.
        /// Works across Screen Space - Overlay, Camera, and World Space canvases.
        /// </summary>
        public bool TryWorldToGridOrigin(Vector3 originCellWorldPos, out Vector2Int gridOrigin)
        {
            if (!_isBuilt)
            {
                EnsureBoardBuilt();
            }

            Vector3 localPos = _containerRect.InverseTransformPoint(originCellWorldPos);
            int gx = Mathf.RoundToInt((localPos.x - _firstCellCenter.x) / _cellStep);
            int gy = Mathf.RoundToInt((localPos.y - _firstCellCenter.y) / _cellStep);

            gridOrigin = new Vector2Int(gx, gy);

            // Allow a small margin around board edges so multi-cell blocks with offset shapes still check cleanly.
            return gx >= -2 && gx < GridSize + 2 && gy >= -2 && gy < GridSize + 2;
        }

        /// <summary>
        /// Renders Ghost Preview and Line-Clear Anticipation Highlight using bitmask diffing (0 GC).
        /// </summary>
        public void ShowPreview(in PreviewResult preview, Color blockColor)
        {
            if (!_isBuilt)
            {
                EnsureBoardBuilt();
            }

            if (!preview.IsValid)
            {
                ClearPreview();
                return;
            }

            ulong newMask = preview.GhostCellsMask | preview.ClearLinesMask;
            ulong touchedMask = _activePreviewDirtyMask | newMask;

            if (touchedMask == 0UL)
            {
                return;
            }

            for (int y = 0; y < GridSize; y++)
            {
                int rowShift = y * GridSize;
                // Skip entire row if neither old nor new masks touch it.
                if (((touchedMask >> rowShift) & 0xFFUL) == 0UL)
                {
                    continue;
                }

                for (int x = 0; x < GridSize; x++)
                {
                    ulong bit = 1UL << (rowShift + x);
                    if ((touchedMask & bit) == 0UL)
                    {
                        continue;
                    }

                    bool isGhost = (preview.GhostCellsMask & bit) != 0UL;
                    bool isClearHighlighted = (preview.ClearLinesMask & bit) != 0UL;

                    if (isGhost || isClearHighlighted)
                    {
                        _cells[x, y].SetPreviewState(isGhost, blockColor, isClearHighlighted, blockColor);
                    }
                    else
                    {
                        _cells[x, y].ClearPreviewState();
                    }
                }
            }

            _activePreviewDirtyMask = newMask;
            _activeClearHighlightMask = preview.ClearLinesMask;
        }

        /// <summary>
        /// Clears all active Ghost Preview and Line-Clear Highlight states touching only dirty cells (0 GC).
        /// </summary>
        public void ClearPreview()
        {
            _activeClearHighlightMask = 0UL;
            if (_activePreviewDirtyMask == 0UL)
            {
                return;
            }

            ulong mask = _activePreviewDirtyMask;
            for (int y = 0; y < GridSize; y++)
            {
                int rowShift = y * GridSize;
                if (((mask >> rowShift) & 0xFFUL) == 0UL)
                {
                    continue;
                }

                for (int x = 0; x < GridSize; x++)
                {
                    if ((mask & (1UL << (rowShift + x))) != 0UL)
                    {
                        _cells[x, y].ClearPreviewState();
                    }
                }
            }

            _activePreviewDirtyMask = 0UL;
        }

        /// <summary>
        /// Toggles interactive 3x3 Cyber Bomb targeting mode over the 8x8 board.
        /// </summary>
        public void SetBombTargetingMode(bool active)
        {
            _isBombTargetingMode = active;
            _hasLastBombHover = false;

            if (_boardFrameImage == null)
            {
                _boardFrameImage = GetComponent<UnityEngine.UI.Image>();
            }

            if (_boardFrameImage != null)
            {
                _boardFrameImage.raycastTarget = active;
            }

            if (!active)
            {
                ClearPreview();
            }
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (!_isBombTargetingMode || !_isBuilt)
            {
                return;
            }

            if (TryScreenPointToCell(eventData, out Vector2Int cell))
            {
                if (_hasLastBombHover && cell == _lastBombHoverCell)
                {
                    return;
                }

                _hasLastBombHover = true;
                _lastBombHoverCell = cell;

                ulong bombMask = GridManager.ComputeBombPreviewMask(cell);
                var preview = new PreviewResult(true, cell, 0UL, bombMask, 0, 0, 0, 0);
                ShowPreview(in preview, BombPreviewColor);
            }
            else if (_hasLastBombHover)
            {
                _hasLastBombHover = false;
                ClearPreview();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_isBombTargetingMode || !_isBuilt)
            {
                return;
            }

            if (TryScreenPointToCell(eventData, out Vector2Int cell))
            {
                OnBombCellClicked?.Invoke(cell);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isBombTargetingMode && _hasLastBombHover)
            {
                _hasLastBombHover = false;
                ClearPreview();
            }
        }

        public Vector3 GetCellWorldCenter(int x, int y)
        {
            if (!_isBuilt)
            {
                EnsureBoardBuilt();
            }

            int cx = Mathf.Clamp(x, 0, GridSize - 1);
            int cy = Mathf.Clamp(y, 0, GridSize - 1);
            return _cells[cx, cy] != null ? _cells[cx, cy].RectTransform.position : transform.position;
        }

        public Color GetLastClearedCellColor(int x, int y, Color fallback)
        {
            if ((uint)x >= GridSize || (uint)y >= GridSize)
            {
                return fallback;
            }

            Color c = _lastOccupiedColors[x, y];
            return c.a > 0.05f ? c : fallback;
        }

        private bool TryScreenPointToCell(PointerEventData eventData, out Vector2Int cell)
        {
            cell = default;
            if (_containerRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _containerRect,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localPoint))
            {
                return false;
            }

            int gx = Mathf.RoundToInt((localPoint.x - _firstCellCenter.x) / _cellStep);
            int gy = Mathf.RoundToInt((localPoint.y - _firstCellCenter.y) / _cellStep);

            if ((uint)gx >= GridSize || (uint)gy >= GridSize)
            {
                return false;
            }

            cell = new Vector2Int(gx, gy);
            return true;
        }

        /// <summary>
        /// Synchronizes all 64 visual cells with the pure logical <see cref="GridManager"/> array.
        /// </summary>
        public void SyncAllCellsFromModel()
        {
            if (!_isBuilt || gridManager == null)
            {
                return;
            }

            ClearPreview();

            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    CellState state = gridManager.GetCell(x, y);
                    _cells[x, y].SetOccupied(state.IsOccupied, state.BlockColor);
                    if (state.IsOccupied)
                    {
                        _lastOccupiedColors[x, y] = state.BlockColor;
                    }
                }
            }
        }

        /// <summary>
        /// Computes the world-space centroid of all cells marked in <paramref name="cellsMask"/>
        /// so floating combo texts spawn right over cleared lines or placed shapes.
        /// </summary>
        public Vector3 GetMaskCentroidWorldPosition(ulong cellsMask)
        {
            if (!_isBuilt || cellsMask == 0UL)
            {
                return _containerRect != null ? _containerRect.position : transform.position;
            }

            Vector3 sum = Vector3.zero;
            int count = 0;

            for (int y = 0; y < GridSize; y++)
            {
                int rowShift = y * GridSize;
                if (((cellsMask >> rowShift) & 0xFFUL) == 0UL)
                {
                    continue;
                }

                for (int x = 0; x < GridSize; x++)
                {
                    if ((cellsMask & (1UL << (rowShift + x))) != 0UL)
                    {
                        sum += _cells[x, y].RectTransform.position;
                        count++;
                    }
                }
            }

            return count > 0 ? sum / count : _containerRect.position;
        }

        private void HandleBoardReset()
        {
            SyncAllCellsFromModel();
        }

        private void HandleShapePlaced(PlacementResult result)
        {
            if (!_isBuilt || gridManager == null)
            {
                return;
            }

            ClearPreview();

            ulong affectedMask = result.PlacedCellsMask | result.ClearedCellsMask;
            for (int y = 0; y < GridSize; y++)
            {
                int rowShift = y * GridSize;
                if (((affectedMask >> rowShift) & 0xFFUL) == 0UL)
                {
                    continue;
                }

                for (int x = 0; x < GridSize; x++)
                {
                    ulong bit = 1UL << (rowShift + x);
                    if ((affectedMask & bit) == 0UL)
                    {
                        continue;
                    }

                    GridCellView cellView = _cells[x, y];
                    CellState state = gridManager.GetCell(x, y);
                    if (state.IsOccupied)
                    {
                        _lastOccupiedColors[x, y] = state.BlockColor;
                    }
                    else if ((result.PlacedCellsMask & bit) != 0UL)
                    {
                        _lastOccupiedColors[x, y] = result.BlockColor;
                    }

                    cellView.SetOccupied(state.IsOccupied, state.BlockColor);

                    if ((result.ClearedCellsMask & bit) != 0UL)
                    {
                        bool inClearedCol = (result.ClearedColMask & (1 << x)) != 0;
                        bool inClearedRow = (result.ClearedRowMask & (1 << y)) != 0;
                        float waveDelay = (inClearedCol && !inClearedRow)
                            ? y * 0.022f
                            : (inClearedRow && !inClearedCol ? x * 0.022f : (x + y) * 0.012f);

                        cellView.PlayClearFlash(result.BlockColor, waveDelay);
                        _hasActiveAnimations = true;
                    }
                    else if ((result.PlacedCellsMask & bit) != 0UL)
                    {
                        cellView.PlayPlacePop();
                        _hasActiveAnimations = true;
                    }
                }
            }

            if (result.LinesCleared > 0)
            {
                float mag = result.IsAllClear ? 11f : (result.LinesCleared >= 2 || result.ComboStreak >= 2 ? 7.5f : 4f);
                TriggerBoardShake(mag, 0.22f);
            }
        }

        private void HandleBombDetonated(BombBlastResult result)
        {
            if (!_isBuilt || gridManager == null)
            {
                return;
            }

            SetBombTargetingMode(false);

            for (int y = 0; y < GridSize; y++)
            {
                int rowShift = y * GridSize;
                if (((result.DestroyedCellsMask >> rowShift) & 0xFFUL) == 0UL) continue;

                for (int x = 0; x < GridSize; x++)
                {
                    if ((result.DestroyedCellsMask & (1UL << (rowShift + x))) == 0UL) continue;

                    CellState state = gridManager.GetCell(x, y);
                    _cells[x, y].SetOccupied(state.IsOccupied, state.BlockColor);
                    float radialDelay = (Mathf.Abs(x - result.Center.x) + Mathf.Abs(y - result.Center.y)) * 0.025f;
                    _cells[x, y].PlayClearFlash(BombPreviewColor, radialDelay);
                    _hasActiveAnimations = true;
                }
            }

            TriggerBoardShake(10.5f, 0.28f);
        }

        private void TriggerBoardShake(float magnitude, float duration)
        {
            if (_boardFrameRect == null)
            {
                return;
            }

            if (!_boardRestCaptured)
            {
                _boardRestAnchoredPos = _boardFrameRect.anchoredPosition;
                _boardRestCaptured = true;
            }

            _shakeMagnitude = magnitude;
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimer = _shakeDuration;
        }

        private GridCellView CreateCellInstance(int x, int y)
        {
            if (cellPrefab != null)
            {
                GridCellView instance = Instantiate(cellPrefab, _containerRect);
                instance.name = $"Cell_{x}_{y}";
                return instance;
            }

            // Self-bootstrapping fallback if no prefab was assigned in the Inspector.
            var cellObj = new GameObject($"Cell_{x}_{y}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(GridCellView));
            cellObj.transform.SetParent(_containerRect, false);

            var baseImg = cellObj.GetComponent<UnityEngine.UI.Image>();
            baseImg.sprite = fallbackCellSprite;
            baseImg.type = UnityEngine.UI.Image.Type.Simple;
            baseImg.raycastTarget = false;

            var overlayObj = new GameObject("GlowOverlay", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            overlayObj.transform.SetParent(cellObj.transform, false);
            var overlayRect = overlayObj.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            var overlayImg = overlayObj.GetComponent<UnityEngine.UI.Image>();
            overlayImg.sprite = fallbackCellSprite;
            overlayImg.type = UnityEngine.UI.Image.Type.Simple;
            overlayImg.raycastTarget = false;
            overlayImg.enabled = false;

            var view = cellObj.GetComponent<GridCellView>();
            view.ConfigureReferences(baseImg, overlayImg, emptyCellColor);
            return view;
        }

        private void SubscribeGridEvents()
        {
            if (gridManager == null)
            {
                return;
            }

            gridManager.OnBoardReset -= HandleBoardReset;
            gridManager.OnShapePlaced -= HandleShapePlaced;
            gridManager.OnBombDetonated -= HandleBombDetonated;
            gridManager.OnBoardReset += HandleBoardReset;
            gridManager.OnShapePlaced += HandleShapePlaced;
            gridManager.OnBombDetonated += HandleBombDetonated;
        }

        private void UnsubscribeGridEvents()
        {
            if (gridManager == null)
            {
                return;
            }

            gridManager.OnBoardReset -= HandleBoardReset;
            gridManager.OnShapePlaced -= HandleShapePlaced;
            gridManager.OnBombDetonated -= HandleBombDetonated;
        }
    }
}
