using System;
using System.Collections.Generic;
using CyberBlockBlast.Core;
using CyberBlockBlast.ScriptableObjects;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CyberBlockBlast.Gameplay
{
    /// <summary>
    /// Handles mouse/touch drag-and-drop for a block in the tray using uGUI event interfaces
    /// (<see cref="IBeginDragHandler"/>, <see cref="IDragHandler"/>, <see cref="IEndDragHandler"/>).
    /// Reuses a fixed pool of child cell <see cref="UnityEngine.UI.Image"/> graphics and dirty-checked
    /// preview evaluation to guarantee strictly 0 GC allocations during dragging.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class DraggableBlock : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        private const int InitialPoolCapacity = 9; // Covers up to 3x3 blocks with zero runtime growth.

        [Header("Visual Pool Settings")]
        [SerializeField] private RectTransform visualRoot;
        [SerializeField] private UnityEngine.UI.Image cellImagePrefab;
        [SerializeField] private Sprite blockCellSprite;
        [SerializeField] private UnityEngine.UI.Image hitAreaImage;

        [Header("Drag & Feel")]
        [SerializeField, Range(0.3f, 1f)] private float trayScale = 0.66f;
        [SerializeField, Range(0.8f, 1.2f)] private float dragScale = 1.0f;
        [SerializeField] private float dragFingerOffsetY = 120f;
        [SerializeField, Min(4f)] private float scaleLerpSpeed = 18f;
        [SerializeField, Min(4f)] private float returnLerpSpeed = 20f;
        [SerializeField, Range(0.2f, 1f)] private float unplaceableAlpha = 0.45f;

        private readonly List<UnityEngine.UI.Image> _cellPool = new List<UnityEngine.UI.Image>(InitialPoolCapacity);
        private readonly List<RectTransform> _cellRectPool = new List<RectTransform>(InitialPoolCapacity);

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;

        private TrayManager _trayManager;
        private GridBoardView _boardView;
        private GridManager _gridManager;
        private RectTransform _homeParent;
        private RectTransform _dragLayer;

        private BlockShapeData _shapeData;
        private int _rotationSteps;
        private int _slotIndex;
        private bool _isInteractable = true;
        private bool _isDragging;
        private bool _isReturningToTray;
        private bool _poolInitialized;

        // Cached local offset of logical origin cell (0, 0) relative to this RectTransform at scale 1.
        private Vector3 _originCellLocalOffset;
        private Vector2 _activeDragOffset;
        private Vector3 _targetVisualScale;

        // Dirty-check preview cache to skip redundant preview evaluation when pointer stays on same grid cell.
        private bool _hasLastPreviewOrigin;
        private Vector2Int _lastPreviewOrigin;
        private PreviewResult _lastPreviewResult;

        public BlockShapeData ShapeData => _shapeData;
        public int RotationSteps => _rotationSteps;
        public int SlotIndex => _slotIndex;
        public bool HasShape => _shapeData != null;
        public bool IsDragging => _isDragging;

        public event Action OnDragStarted;
        public event Action OnInvalidDrop;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            _canvasGroup = GetComponent<CanvasGroup>();
            EnsureVisualRootAndHitArea();
            EnsurePoolCapacity(InitialPoolCapacity);
            _targetVisualScale = new Vector3(trayScale, trayScale, 1f);
        }

        private void OnDisable()
        {
            if (_isDragging)
            {
                CancelDragImmediate();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Smooth scale transition without coroutines (0 GC).
            if (visualRoot != null && (visualRoot.localScale - _targetVisualScale).sqrMagnitude > 0.0001f)
            {
                visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, _targetVisualScale, 1f - Mathf.Exp(-scaleLerpSpeed * dt));
            }
            else if (visualRoot != null)
            {
                visualRoot.localScale = _targetVisualScale;
            }

            // Smooth return-to-tray animation without coroutines (0 GC).
            if (_isReturningToTray)
            {
                _rectTransform.anchoredPosition = Vector2.Lerp(
                    _rectTransform.anchoredPosition,
                    Vector2.zero,
                    1f - Mathf.Exp(-returnLerpSpeed * dt));

                if (_rectTransform.anchoredPosition.sqrMagnitude <= 1f)
                {
                    _rectTransform.anchoredPosition = Vector2.zero;
                    _isReturningToTray = false;
                }
            }
        }

        /// <summary>
        /// Assigns a reusable square jewel tile sprite to pooled block visuals.
        /// </summary>
        public void ConfigureCellSprite(Sprite tileSprite)
        {
            blockCellSprite = tileSprite;
            for (int i = 0; i < _cellPool.Count; i++)
            {
                if (_cellPool[i] != null)
                {
                    _cellPool[i].sprite = tileSprite;
                    _cellPool[i].type = UnityEngine.UI.Image.Type.Simple;
                }
            }
        }

        /// <summary>
        /// Adjusts resting tray scale so blocks fill their tray pods proportionally.
        /// </summary>
        public void ConfigureTrayScale(float newTrayScale)
        {
            trayScale = Mathf.Clamp(newTrayScale, 0.35f, 1f);
            if (_shapeData != null)
            {
                RebuildShapeVisuals();
            }

            if (!_isDragging)
            {
                float s = GetEffectiveTrayScale();
                _targetVisualScale = new Vector3(s, s, 1f);
                if (visualRoot != null)
                {
                    visualRoot.localScale = _targetVisualScale;
                }
            }
        }

        /// <summary>
        /// Binds runtime dependencies once when <see cref="TrayManager"/> initializes its 3 reusable slots.
        /// </summary>
        public void Initialize(
            int slotIndex,
            TrayManager trayManager,
            GridBoardView boardView,
            RectTransform homeParent,
            RectTransform dragLayer)
        {
            _slotIndex = slotIndex;
            _trayManager = trayManager;
            _boardView = boardView;
            _gridManager = boardView != null ? boardView.GridManager : null;
            _homeParent = homeParent != null ? homeParent : (_rectTransform.parent as RectTransform);
            _dragLayer = dragLayer != null ? dragLayer : _homeParent;

            EnsureVisualRootAndHitArea();
            EnsurePoolCapacity(InitialPoolCapacity);
        }

        /// <summary>
        /// Assigns a shape (and optional clockwise rotation) to this slot reusing pooled cell visuals (0 GC).
        /// </summary>
        public void SetShape(BlockShapeData shapeData, int rotationSteps = 0)
        {
            if (_isDragging)
            {
                CancelDragImmediate();
            }

            _shapeData = shapeData;
            _rotationSteps = rotationSteps & 3;
            _isReturningToTray = false;
            _hasLastPreviewOrigin = false;
            _lastPreviewResult = PreviewResult.Invalid;

            if (_homeParent != null && _rectTransform.parent != _homeParent)
            {
                _rectTransform.SetParent(_homeParent, false);
            }

            _rectTransform.anchoredPosition = Vector2.zero;

            if (_shapeData == null || _shapeData.CellCount == 0)
            {
                SetSlotVisible(false);
                return;
            }

            SetSlotVisible(true);
            RebuildShapeVisuals();

            float s = GetEffectiveTrayScale();
            _targetVisualScale = new Vector3(s, s, 1f);
            if (visualRoot != null)
            {
                visualRoot.localScale = _targetVisualScale;
            }
        }

        /// <summary>
        /// Rotates the currently assigned shape 90° clockwise using precomputed coordinates (0 GC).
        /// </summary>
        public bool RotateClockwise90()
        {
            if (_shapeData == null || !_shapeData.HasDistinctRotations)
            {
                return false;
            }

            if (_isDragging)
            {
                CancelDragImmediate();
            }

            _rotationSteps = (_rotationSteps + 1) & 3;
            RebuildShapeVisuals();

            // Tactile pop feedback upon rotation.
            if (visualRoot != null)
            {
                float s = GetEffectiveTrayScale();
                visualRoot.localScale = new Vector3(s * 1.18f, s * 1.18f, 1f);
                _targetVisualScale = new Vector3(s, s, 1f);
            }

            return true;
        }

        /// <summary>
        /// Consumes and hides this block after successful placement on the board without destroying pooled cells.
        /// </summary>
        public void Consume()
        {
            _isDragging = false;
            _isReturningToTray = false;
            _shapeData = null;
            _hasLastPreviewOrigin = false;
            _lastPreviewResult = PreviewResult.Invalid;

            if (_homeParent != null && _rectTransform.parent != _homeParent)
            {
                _rectTransform.SetParent(_homeParent, false);
            }

            _rectTransform.anchoredPosition = Vector2.zero;
            SetSlotVisible(false);
        }

        public void SetInteractable(bool interactable)
        {
            _isInteractable = interactable;
            if (!interactable && _isDragging)
            {
                CancelDragImmediate();
            }
        }

        /// <summary>
        /// Visually dims the block if it currently has no valid placement on the 8x8 board.
        /// </summary>
        public void SetPlaceableVisual(bool isPlaceable)
        {
            if (_canvasGroup == null || _shapeData == null)
            {
                return;
            }

            _canvasGroup.alpha = isPlaceable ? 1f : unplaceableAlpha;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!CanStartDrag())
            {
                return;
            }

            float s = GetEffectiveTrayScale();
            _targetVisualScale = new Vector3(s * 1.08f, s * 1.08f, 1f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isDragging && _shapeData != null)
            {
                float s = GetEffectiveTrayScale();
                _targetVisualScale = new Vector3(s, s, 1f);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!CanStartDrag())
            {
                return;
            }

            _isDragging = true;
            _isReturningToTray = false;
            _hasLastPreviewOrigin = false;
            _lastPreviewResult = PreviewResult.Invalid;

            // Lift block to top-level DragLayer so it renders over the board & tray without causing tray layout rebuilds.
            if (_dragLayer != null && _rectTransform.parent != _dragLayer)
            {
                _rectTransform.SetParent(_dragLayer, true);
                _rectTransform.SetAsLastSibling();
            }

            _canvasGroup.blocksRaycasts = false;
            _targetVisualScale = new Vector3(dragScale, dragScale, 1f);

            // Apply finger lift offset so touch or mouse cursor does not obscure the placed piece.
            _activeDragOffset = new Vector2(0f, dragFingerOffsetY);

            OnDragStarted?.Invoke();
            UpdateDragPositionAndPreview(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_isDragging)
            {
                return;
            }

            UpdateDragPositionAndPreview(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_isDragging)
            {
                return;
            }

            _isDragging = false;
            _canvasGroup.blocksRaycasts = true;

            if (_boardView != null)
            {
                _boardView.ClearPreview();
            }

            if (_hasLastPreviewOrigin &&
                _lastPreviewResult.IsValid &&
                _trayManager != null &&
                _trayManager.TryCommitPlacement(this, _lastPreviewResult.Origin))
            {
                return;
            }

            OnInvalidDrop?.Invoke();
            ReturnToTraySmooth();
        }

        private bool CanStartDrag()
        {
            return _isInteractable && _shapeData != null && _boardView != null && _gridManager != null;
        }

        /// <summary>
        /// Hot path executed every pointer move frame during drag. Strictly 0 GC allocations.
        /// </summary>
        private void UpdateDragPositionAndPreview(PointerEventData eventData)
        {
            RectTransform referenceParent = _dragLayer != null ? _dragLayer : (_rectTransform.parent as RectTransform);
            if (referenceParent != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    referenceParent,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localPoint))
            {
                _rectTransform.anchoredPosition = localPoint + _activeDragOffset;
            }

            // Project logical cell (0, 0) using target dragScale so preview never jitters during scale-up tween.
            Vector3 originWorldPos = _rectTransform.TransformPoint(_originCellLocalOffset * dragScale);

            if (_boardView.TryWorldToGridOrigin(originWorldPos, out Vector2Int candidateOrigin))
            {
                if (_hasLastPreviewOrigin && candidateOrigin == _lastPreviewOrigin)
                {
                    return;
                }

                _hasLastPreviewOrigin = true;
                _lastPreviewOrigin = candidateOrigin;

                _gridManager.EvaluatePreview(_shapeData, candidateOrigin, _rotationSteps, out _lastPreviewResult);
                _boardView.ShowPreview(in _lastPreviewResult, _shapeData.BlockColor);
            }
            else if (_hasLastPreviewOrigin)
            {
                _hasLastPreviewOrigin = false;
                _lastPreviewResult = PreviewResult.Invalid;
                _boardView.ClearPreview();
            }
        }

        private void ReturnToTraySmooth()
        {
            if (_homeParent != null && _rectTransform.parent != _homeParent)
            {
                _rectTransform.SetParent(_homeParent, true);
            }

            float s = GetEffectiveTrayScale();
            _targetVisualScale = new Vector3(s, s, 1f);
            _isReturningToTray = true;
        }

        private void CancelDragImmediate()
        {
            _isDragging = false;
            _isReturningToTray = false;
            _hasLastPreviewOrigin = false;
            _lastPreviewResult = PreviewResult.Invalid;

            if (_canvasGroup != null)
            {
                _canvasGroup.blocksRaycasts = true;
            }

            if (_boardView != null)
            {
                _boardView.ClearPreview();
            }

            if (_homeParent != null && _rectTransform.parent != _homeParent)
            {
                _rectTransform.SetParent(_homeParent, false);
            }

            _rectTransform.anchoredPosition = Vector2.zero;
            float s = GetEffectiveTrayScale();
            _targetVisualScale = new Vector3(s, s, 1f);
            if (visualRoot != null)
            {
                visualRoot.localScale = _targetVisualScale;
            }
        }

        /// <summary>
        /// Keeps wide shapes (e.g., 1x5 Long Bar or 1x4 Bar) cleanly inside their recessed tray pod
        /// while keeping compact shapes chunky at <see cref="trayScale"/>.
        /// </summary>
        private float GetEffectiveTrayScale()
        {
            if (_shapeData == null)
            {
                return trayScale;
            }

            Vector2Int bounds = _shapeData.GetBoundsForRotation(_rotationSteps);
            float cellStep = _boardView != null ? _boardView.CellStep : 118f;
            float shapeW = Mathf.Max(1f, bounds.x * cellStep);
            float shapeH = Mathf.Max(1f, bounds.y * cellStep);

            float maxW = _rectTransform != null && _rectTransform.rect.width > 120f ? _rectTransform.rect.width - 28f : 256f;
            float maxH = _rectTransform != null && _rectTransform.rect.height > 120f ? _rectTransform.rect.height - 28f : 300f;

            return Mathf.Min(trayScale, maxW / shapeW, maxH / shapeH);
        }

        private void RebuildShapeVisuals()
        {
            Vector2Int[] cells = _shapeData.GetCellsForRotation(_rotationSteps);
            Vector2Int bounds = _shapeData.GetBoundsForRotation(_rotationSteps);

            EnsurePoolCapacity(cells.Length);

            float cellSize = _boardView != null ? _boardView.CellSize : 96f;
            float cellStep = _boardView != null ? _boardView.CellStep : 104f;
            Vector2 boundsCenter = new Vector2((bounds.x - 1) * 0.5f, (bounds.y - 1) * 0.5f);

            // Cache logical origin (0, 0) offset for fast 0-GC drag projection.
            _originCellLocalOffset = new Vector3(-boundsCenter.x * cellStep, -boundsCenter.y * cellStep, 0f);

            Color color = _shapeData.BlockColor;

            for (int i = 0; i < _cellPool.Count; i++)
            {
                bool active = i < cells.Length;
                UnityEngine.UI.Image img = _cellPool[i];
                if (img.gameObject.activeSelf != active)
                {
                    img.gameObject.SetActive(active);
                }

                if (!active)
                {
                    continue;
                }

                Vector2Int c = cells[i];
                RectTransform cellRect = _cellRectPool[i];
                cellRect.sizeDelta = new Vector2(cellSize, cellSize);
                cellRect.anchoredPosition = new Vector2(
                    (c.x - boundsCenter.x) * cellStep,
                    (c.y - boundsCenter.y) * cellStep);
                img.color = color;
            }
        }

        private void SetSlotVisible(bool visible)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                _canvasGroup.blocksRaycasts = visible;
                _canvasGroup.interactable = visible;
            }

            if (visualRoot != null && visualRoot.gameObject.activeSelf != visible)
            {
                visualRoot.gameObject.SetActive(visible);
            }
        }

        private void EnsureVisualRootAndHitArea()
        {
            if (hitAreaImage == null)
            {
                hitAreaImage = GetComponent<UnityEngine.UI.Image>();
                if (hitAreaImage == null)
                {
                    hitAreaImage = gameObject.AddComponent<UnityEngine.UI.Image>();
                    hitAreaImage.color = new Color(1f, 1f, 1f, 0f); // Invisible generous grab area.
                }
            }

            hitAreaImage.raycastTarget = true;

            if (visualRoot == null)
            {
                Transform existing = transform.Find("VisualRoot");
                if (existing != null)
                {
                    visualRoot = existing as RectTransform;
                }
                else
                {
                    var rootObj = new GameObject("VisualRoot", typeof(RectTransform));
                    rootObj.transform.SetParent(transform, false);
                    visualRoot = rootObj.GetComponent<RectTransform>();
                    visualRoot.anchorMin = new Vector2(0.5f, 0.5f);
                    visualRoot.anchorMax = new Vector2(0.5f, 0.5f);
                    visualRoot.pivot = new Vector2(0.5f, 0.5f);
                    visualRoot.anchoredPosition = Vector2.zero;
                }
            }
        }

        private void EnsurePoolCapacity(int requiredCount)
        {
            if (!_poolInitialized)
            {
                // Adopt pre-created pooled children if already placed under visualRoot.
                if (visualRoot != null)
                {
                    for (int i = 0; i < visualRoot.childCount; i++)
                    {
                        var img = visualRoot.GetChild(i).GetComponent<UnityEngine.UI.Image>();
                        if (img != null)
                        {
                            img.raycastTarget = false;
                            _cellPool.Add(img);
                            _cellRectPool.Add(img.rectTransform);
                        }
                    }
                }

                _poolInitialized = true;
            }

            while (_cellPool.Count < requiredCount)
            {
                UnityEngine.UI.Image img;
                if (cellImagePrefab != null)
                {
                    img = Instantiate(cellImagePrefab, visualRoot);
                }
                else
                {
                    var obj = new GameObject($"BlockCell_{_cellPool.Count}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    obj.transform.SetParent(visualRoot, false);
                    img = obj.GetComponent<UnityEngine.UI.Image>();
                    img.sprite = blockCellSprite;
                    img.type = UnityEngine.UI.Image.Type.Simple;
                }

                img.raycastTarget = false;
                RectTransform rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                img.gameObject.SetActive(false);

                _cellPool.Add(img);
                _cellRectPool.Add(rt);
            }
        }
    }
}
