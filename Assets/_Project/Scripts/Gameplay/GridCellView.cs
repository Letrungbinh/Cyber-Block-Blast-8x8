using UnityEngine;

namespace CyberBlockBlast.Gameplay
{
    /// <summary>
    /// Reusable visual representation for one cell on the 8x8 UI board.
    /// Managed by <see cref="GridBoardView"/> to guarantee 0 GC allocations during drag previews and clears.
    /// Does not implement its own Update(); animations are ticked centrally only while active.
    /// </summary>
    public sealed class GridCellView : MonoBehaviour
    {
        [Header("Visual Layers (Optional Secondary Glow)")]
        [SerializeField] private UnityEngine.UI.Image baseImage;
        [SerializeField] private UnityEngine.UI.Image overlayImage;
        [SerializeField] private Sprite emptySocketSprite;
        [SerializeField] private Sprite glossyBlockSprite;

        [Header("Cyber Neon Palette Defaults")]
        [SerializeField] private Color emptyColor = new Color(0.09f, 0.15f, 0.31f, 0.94f);
        [SerializeField] private Color clearHighlightTint = new Color(1f, 0.97f, 0.78f, 1f);
        [SerializeField, Range(0.1f, 0.9f)] private float ghostAlpha = 0.50f;
        [SerializeField, Range(0.1f, 1f)] private float highlightOverlayAlpha = 0.55f;

        private RectTransform _rectTransform;
        private bool _isOccupied;
        private Color _occupiedColor;
        private bool _isGhost;
        private Color _ghostColor;
        private bool _isClearHighlighted;
        private Color _highlightAccentColor;
        private float _clearPulse01 = 0.5f;

        // Non-alloc pop / clear-flash animation state.
        private float _animDelay;
        private float _animTimer;
        private float _animDuration;
        private bool _isClearFlashing;
        private Color _flashColor;
        private bool _isAnimating;

        public RectTransform RectTransform
        {
            get
            {
                if (_rectTransform == null)
                {
                    _rectTransform = transform as RectTransform;
                }

                return _rectTransform;
            }
        }

        public bool IsAnimating => _isAnimating;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;

            if (baseImage == null)
            {
                baseImage = GetComponent<UnityEngine.UI.Image>();
            }

            DisableRaycastTargets();
        }

        /// <summary>
        /// Programmatic binder used by quick-setup tools or dynamic grid generation.
        /// </summary>
        public void ConfigureReferences(
            UnityEngine.UI.Image cellBaseImage,
            UnityEngine.UI.Image cellOverlayImage,
            Color customEmptyColor)
        {
            baseImage = cellBaseImage;
            overlayImage = cellOverlayImage;
            emptyColor = customEmptyColor;
            DisableRaycastTargets();
            SetOccupied(false, Color.clear);
        }

        /// <summary>
        /// Applies the vivid Cyber Neon glossy jewel & recessed socket sprites plus checkerboard socket tint.
        /// </summary>
        public void ApplyNeonVisualSkin(Sprite glossySprite, Sprite socketSprite, Color checkerboardEmptyColor)
        {
            if (glossySprite != null)
            {
                glossyBlockSprite = glossySprite;
            }

            if (socketSprite != null)
            {
                emptySocketSprite = socketSprite;
            }

            emptyColor = checkerboardEmptyColor;

            if (overlayImage != null && glossyBlockSprite != null)
            {
                overlayImage.sprite = glossyBlockSprite;
                overlayImage.type = UnityEngine.UI.Image.Type.Simple;
            }

            ApplyVisualState();
        }

        /// <summary>
        /// Drives smooth pulsing energy on rows/columns about to explode (0 GC).
        /// </summary>
        public void SetClearHighlightPulse(float pulse01)
        {
            if (!_isClearHighlighted)
            {
                return;
            }

            _clearPulse01 = pulse01;
            ApplyVisualState();
        }

        public void SetOccupied(bool occupied, Color color)
        {
            _isOccupied = occupied;
            _occupiedColor = color;
            ApplyVisualState();
        }

        /// <summary>
        /// Sets both Ghost Preview and Line-Clear Anticipation Highlight in one call (0 GC).
        /// </summary>
        public void SetPreviewState(bool isGhost, Color ghostColor, bool isClearHighlighted, Color highlightAccent)
        {
            if (_isGhost == isGhost &&
                _isClearHighlighted == isClearHighlighted &&
                (!isGhost || _ghostColor == ghostColor) &&
                (!isClearHighlighted || _highlightAccentColor == highlightAccent))
            {
                return;
            }

            _isGhost = isGhost;
            _ghostColor = ghostColor;
            _isClearHighlighted = isClearHighlighted;
            _highlightAccentColor = highlightAccent;
            ApplyVisualState();
        }

        public void ClearPreviewState()
        {
            if (!_isGhost && !_isClearHighlighted)
            {
                return;
            }

            _isGhost = false;
            _isClearHighlighted = false;
            ApplyVisualState();
        }

        /// <summary>
        /// Triggers a crisp tactile pop when a block lands on this cell.
        /// </summary>
        public void PlayPlacePop()
        {
            _isClearFlashing = false;
            _animDelay = 0f;
            _animTimer = 0f;
            _animDuration = 0.14f;
            _isAnimating = true;
            RectTransform.localScale = new Vector3(1.12f, 1.12f, 1f);
        }

        /// <summary>
        /// Triggers a Cyber Neon burst flash when a row/column containing this cell clears.
        /// Optional <paramref name="delay"/> creates a directional wave along cleared columns or rows (0 GC).
        /// </summary>
        public void PlayClearFlash(Color burstColor, float delay = 0f)
        {
            _isClearFlashing = true;
            _flashColor = Color.Lerp(burstColor, Color.white, 0.60f);
            _animDelay = Mathf.Max(0f, delay);
            _animTimer = 0f;
            _animDuration = 0.28f;
            _isAnimating = true;
            RectTransform.localScale = new Vector3(1.18f, 1.18f, 1f);

            if (overlayImage != null)
            {
                overlayImage.enabled = true;
                overlayImage.color = _flashColor;
            }
            else if (baseImage != null)
            {
                baseImage.color = _flashColor;
            }
        }

        /// <summary>
        /// Called centrally by <see cref="GridBoardView"/> only while animations are active.
        /// Returns true if animation is still running.
        /// </summary>
        public bool TickAnimation(float deltaTime)
        {
            if (!_isAnimating)
            {
                return false;
            }

            if (_animDelay > 0f)
            {
                _animDelay -= deltaTime;
                return true;
            }

            _animTimer += deltaTime;
            float t = _animDuration > 0f ? Mathf.Clamp01(_animTimer / _animDuration) : 1f;

            if (_isClearFlashing)
            {
                // Quick punch out then shrink back cleanly into empty cell.
                float scale = t < 0.35f
                    ? Mathf.Lerp(1.15f, 0.72f, t / 0.35f)
                    : Mathf.Lerp(0.72f, 1f, (t - 0.35f) / 0.65f);
                RectTransform.localScale = new Vector3(scale, scale, 1f);

                if (overlayImage != null)
                {
                    Color c = _flashColor;
                    c.a = 1f - t;
                    overlayImage.color = c;
                }
                else if (baseImage != null)
                {
                    baseImage.color = Color.Lerp(_flashColor, emptyColor, t);
                }
            }
            else
            {
                float scale = Mathf.Lerp(1.12f, 1f, t);
                RectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            if (t >= 1f)
            {
                _isAnimating = false;
                _isClearFlashing = false;
                RectTransform.localScale = Vector3.one;
                ApplyVisualState();
                return false;
            }

            return true;
        }

        private void ApplyVisualState()
        {
            if (baseImage == null)
            {
                return;
            }

            bool showBlockSprite = _isOccupied || _isGhost;
            Sprite desiredSprite = showBlockSprite
                ? (glossyBlockSprite != null ? glossyBlockSprite : baseImage.sprite)
                : (emptySocketSprite != null ? emptySocketSprite : baseImage.sprite);

            if (desiredSprite != null && (baseImage.sprite != desiredSprite || baseImage.type != UnityEngine.UI.Image.Type.Simple))
            {
                baseImage.sprite = desiredSprite;
                baseImage.type = UnityEngine.UI.Image.Type.Simple;
            }

            if (_isOccupied)
            {
                if (_isClearHighlighted)
                {
                    float glowMix = Mathf.Lerp(0.28f, 0.62f, _clearPulse01);
                    Color glowBase = Color.Lerp(_occupiedColor, _highlightAccentColor, 0.45f);
                    baseImage.color = Color.Lerp(glowBase, clearHighlightTint, glowMix);
                }
                else
                {
                    baseImage.color = _occupiedColor;
                }
            }
            else if (_isGhost)
            {
                Color previewColor = _ghostColor;
                if (_isClearHighlighted)
                {
                    previewColor = Color.Lerp(previewColor, clearHighlightTint, Mathf.Lerp(0.25f, 0.55f, _clearPulse01));
                    previewColor.a = Mathf.Clamp01(ghostAlpha + 0.30f);
                }
                else
                {
                    previewColor.a = ghostAlpha;
                }

                // Blend over emptyColor so ghost stays vivid against deep indigo socket.
                baseImage.color = Color.Lerp(emptyColor, new Color(previewColor.r, previewColor.g, previewColor.b, 1f), previewColor.a);
            }
            else
            {
                baseImage.color = emptyColor;
            }

            if (overlayImage != null && !_isClearFlashing)
            {
                if (_isClearHighlighted)
                {
                    overlayImage.enabled = true;
                    Color overlay = Color.Lerp(_highlightAccentColor, clearHighlightTint, 0.50f);
                    overlay.a = highlightOverlayAlpha * Mathf.Lerp(0.45f, 1.0f, _clearPulse01);
                    overlayImage.color = overlay;
                }
                else
                {
                    overlayImage.enabled = false;
                }
            }
        }

        private void DisableRaycastTargets()
        {
            if (baseImage != null)
            {
                baseImage.raycastTarget = false;
            }

            if (overlayImage != null)
            {
                overlayImage.raycastTarget = false;
            }
        }
    }
}
