using TMPro;
using UnityEngine;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Pooled floating combat/combo popup text animated without coroutines (0 GC allocation).
    /// Driven centrally by <see cref="PuzzleHUDManager"/> only while active.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class FloatingTextItem : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private CanvasGroup canvasGroup;

        private RectTransform _rectTransform;
        private Vector2 _startAnchoredPos;
        private float _riseDistance;
        private float _duration;
        private float _elapsed;
        private bool _isPlaying;

        public bool IsPlaying => _isPlaying;

        private void Awake()
        {
            CacheComponents();
        }

        public void ConfigureReferences(TMP_Text tmpLabel, CanvasGroup group)
        {
            label = tmpLabel;
            canvasGroup = group;
            CacheComponents();
        }

        public void Play(
            Vector2 anchoredStartPos,
            string text,
            Color color,
            float fontSize,
            float riseDistance = 120f,
            float duration = 0.9f)
        {
            CacheComponents();

            _startAnchoredPos = anchoredStartPos;
            _riseDistance = riseDistance;
            _duration = Mathf.Max(0.15f, duration);
            _elapsed = 0f;
            _isPlaying = true;

            _rectTransform.anchoredPosition = anchoredStartPos;
            _rectTransform.localScale = new Vector3(0.65f, 0.65f, 1f);

            if (label != null)
            {
                label.text = text;
                label.color = color;
                label.fontSize = fontSize;
                label.raycastTarget = false;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            gameObject.SetActive(true);
        }

        /// <summary>
        /// Updates floating animation frame-by-frame. Returns true while still playing.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (!_isPlaying)
            {
                return false;
            }

            _elapsed += deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            // Ease-out upward drift.
            float easeOut = 1f - (1f - t) * (1f - t);
            _rectTransform.anchoredPosition = new Vector2(
                _startAnchoredPos.x,
                _startAnchoredPos.y + _riseDistance * easeOut);

            // Elastic pop-in over first 20%, then settle to 1.0.
            float scale;
            if (t < 0.18f)
            {
                scale = Mathf.Lerp(0.65f, 1.2f, t / 0.18f);
            }
            else if (t < 0.35f)
            {
                scale = Mathf.Lerp(1.2f, 1.0f, (t - 0.18f) / 0.17f);
            }
            else
            {
                scale = 1.0f;
            }

            _rectTransform.localScale = new Vector3(scale, scale, 1f);

            // Fade out cleanly over the last 35%.
            if (canvasGroup != null)
            {
                canvasGroup.alpha = t > 0.65f ? 1f - (t - 0.65f) / 0.35f : 1f;
            }

            if (t >= 1f)
            {
                StopImmediate();
                return false;
            }

            return true;
        }

        public void StopImmediate()
        {
            _isPlaying = false;
            gameObject.SetActive(false);
        }

        private void CacheComponents()
        {
            if (_rectTransform == null)
            {
                _rectTransform = transform as RectTransform;
            }

            if (label == null)
            {
                label = GetComponentInChildren<TMP_Text>(true);
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            if (label != null)
            {
                label.raycastTarget = false;
            }
        }
    }
}
