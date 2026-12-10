using CyberBlockBlast.Core;
using UnityEngine;

namespace CyberBlockBlast.Gameplay
{
    /// <summary>
    /// Zero-GC pooled uGUI VFX controller for Cyber Block Blast 8x8.
    /// Reuses fixed pools of crystal neon shatter shards (96), horizontal/vertical laser beams (16),
    /// and a milestone screen flash overlay — zero Instantiate/Destroy during gameplay.
    /// </summary>
    public sealed class CyberBoardVfxController : MonoBehaviour
    {
        private const int ShardPoolSize = 96;
        private const int BeamPoolSize = 16;

        private struct ShardParticle
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Image;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Angle;
            public float AngularVelocity;
            public float StartScale;
            public float Lifetime;
            public float Age;
            public Color BaseColor;
            public bool Active;
        }

        private struct LaserBeam
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Image;
            public float Lifetime;
            public float Age;
            public float TargetLength;
            public float BaseThickness;
            public bool IsVertical;
            public Color BaseColor;
            public bool Active;
        }

        private readonly ShardParticle[] _shards = new ShardParticle[ShardPoolSize];
        private readonly LaserBeam[] _beams = new LaserBeam[BeamPoolSize];

        private RectTransform _vfxRoot;
        private UnityEngine.UI.Image _screenFlashImage;
        private Color _flashColor;
        private float _flashAge;
        private float _flashDuration;
        private bool _flashActive;

        private Sprite _shardSprite;
        private Sprite _beamSprite;
        private int _shardCursor;
        private int _beamCursor;
        private bool _hasActiveShards;
        private bool _hasActiveBeams;
        private bool _initialized;

        public void EnsureInitialized(Transform canvasRoot)
        {
            if (_initialized && _vfxRoot != null)
            {
                return;
            }

            if (canvasRoot == null)
            {
                canvasRoot = transform;
            }

            _shardSprite = Resources.Load<Sprite>("CyberArt/VfxShard");
            _beamSprite = Resources.Load<Sprite>("CyberArt/VfxLaserBeam");

            Transform existing = canvasRoot.Find("CyberVfxLayer");
            if (existing != null)
            {
                _vfxRoot = existing as RectTransform;
                // Clear stale children if rebuilt across domain-reload-disabled runs.
                for (int i = _vfxRoot.childCount - 1; i >= 0; i--)
                {
                    Destroy(_vfxRoot.GetChild(i).gameObject);
                }
            }
            else
            {
                var obj = new GameObject("CyberVfxLayer", typeof(RectTransform));
                obj.transform.SetParent(canvasRoot, false);
                _vfxRoot = obj.GetComponent<RectTransform>();
            }

            // Place right below FloatingTextLayer so combo text stays crisp above laser bursts.
            Transform floating = canvasRoot.Find("FloatingTextLayer");
            if (floating != null)
            {
                _vfxRoot.SetSiblingIndex(Mathf.Max(0, floating.GetSiblingIndex()));
            }

            StretchFull(_vfxRoot);

            // 1. Pre-allocate 16 reusable neon laser beams.
            for (int i = 0; i < BeamPoolSize; i++)
            {
                var beamObj = new GameObject($"VfxBeam_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                beamObj.transform.SetParent(_vfxRoot, false);
                var rt = beamObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);

                var img = beamObj.GetComponent<UnityEngine.UI.Image>();
                img.sprite = _beamSprite;
                img.raycastTarget = false;
                beamObj.SetActive(false);

                _beams[i] = new LaserBeam { Rect = rt, Image = img, Active = false };
            }

            // 2. Pre-allocate 96 reusable neon crystal shatter shards.
            for (int i = 0; i < ShardPoolSize; i++)
            {
                var shardObj = new GameObject($"VfxShard_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                shardObj.transform.SetParent(_vfxRoot, false);
                var rt = shardObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);

                var img = shardObj.GetComponent<UnityEngine.UI.Image>();
                img.sprite = _shardSprite;
                img.raycastTarget = false;
                shardObj.SetActive(false);

                _shards[i] = new ShardParticle { Rect = rt, Image = img, Active = false };
            }

            // 3. Full-screen subtle milestone flash overlay (game-feel.md recipe).
            var flashObj = new GameObject("MilestoneScreenFlash", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            flashObj.transform.SetParent(_vfxRoot, false);
            StretchFull(flashObj.GetComponent<RectTransform>());
            _screenFlashImage = flashObj.GetComponent<UnityEngine.UI.Image>();
            _screenFlashImage.raycastTarget = false;
            _screenFlashImage.color = new Color(1f, 1f, 1f, 0f);
            flashObj.SetActive(false);

            _initialized = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_hasActiveBeams)
            {
                bool any = false;
                for (int i = 0; i < BeamPoolSize; i++)
                {
                    if (!_beams[i].Active) continue;

                    _beams[i].Age += dt;
                    float t = Mathf.Clamp01(_beams[i].Age / _beams[i].Lifetime);
                    if (t >= 1f)
                    {
                        _beams[i].Active = false;
                        _beams[i].Rect.gameObject.SetActive(false);
                        continue;
                    }

                    // Fast shoot-out over first 25%, then crisp neon fade & thin-out.
                    float lengthFactor = t < 0.22f ? Mathf.Lerp(0.15f, 1.06f, t / 0.22f) : 1.04f;
                    float thicknessFactor = t < 0.2f ? Mathf.Lerp(1.35f, 1.0f, t / 0.2f) : Mathf.Lerp(1.0f, 0.15f, (t - 0.2f) / 0.8f);
                    float alpha = t < 0.25f ? 1f : 1f - ((t - 0.25f) / 0.75f);

                    float len = _beams[i].TargetLength * lengthFactor;
                    float thick = _beams[i].BaseThickness * thicknessFactor;
                    _beams[i].Rect.sizeDelta = _beams[i].IsVertical ? new Vector2(thick, len) : new Vector2(len, thick);

                    Color c = _beams[i].BaseColor;
                    c.a = alpha;
                    _beams[i].Image.color = c;
                    any = true;
                }

                _hasActiveBeams = any;
            }

            if (_hasActiveShards)
            {
                bool any = false;
                for (int i = 0; i < ShardPoolSize; i++)
                {
                    if (!_shards[i].Active) continue;

                    _shards[i].Age += dt;
                    float t = Mathf.Clamp01(_shards[i].Age / _shards[i].Lifetime);
                    if (t >= 1f)
                    {
                        _shards[i].Active = false;
                        _shards[i].Rect.gameObject.SetActive(false);
                        continue;
                    }

                    _shards[i].Velocity.y -= 920f * dt; // Arcade gravity arc
                    _shards[i].Velocity *= (1f - Mathf.Min(0.9f, 2.2f * dt));
                    _shards[i].Position += _shards[i].Velocity * dt;
                    _shards[i].Angle += _shards[i].AngularVelocity * dt;

                    float scale = _shards[i].StartScale * (1f - t * t);
                    _shards[i].Rect.anchoredPosition = _shards[i].Position;
                    _shards[i].Rect.localRotation = Quaternion.Euler(0f, 0f, _shards[i].Angle);
                    _shards[i].Rect.localScale = new Vector3(scale, scale, 1f);

                    Color c = _shards[i].BaseColor;
                    c.a = 1f - t;
                    _shards[i].Image.color = c;
                    any = true;
                }

                _hasActiveShards = any;
            }

            if (_flashActive && _screenFlashImage != null)
            {
                _flashAge += dt;
                float t = Mathf.Clamp01(_flashAge / _flashDuration);
                if (t >= 1f)
                {
                    _flashActive = false;
                    _screenFlashImage.gameObject.SetActive(false);
                }
                else
                {
                    float easeOut = 1f - (1f - t) * (1f - t) * (1f - t);
                    Color c = _flashColor;
                    c.a = _flashColor.a * (1f - easeOut);
                    _screenFlashImage.color = c;
                }
            }
        }

        /// <summary>
        /// Fires pooled horizontal/vertical neon laser sweeps, crystal shatter shards, and milestone flashes.
        /// </summary>
        public void PlayLineClearVfx(GridBoardView boardView, in PlacementResult result)
        {
            if (!_initialized || boardView == null || result.LinesCleared <= 0)
            {
                return;
            }

            float boardPixelSpan = boardView.CellStep * GridManager.GridSize;
            Color accentColor = result.BlockColor;

            // 1. Fire horizontal laser beams for every cleared row.
            for (int row = 0; row < GridManager.GridSize; row++)
            {
                if ((result.ClearedRowMask & (1 << row)) == 0) continue;

                Vector3 worldMid = (boardView.GetCellWorldCenter(0, row) + boardView.GetCellWorldCenter(GridManager.GridSize - 1, row)) * 0.5f;
                SpawnLaserBeam(WorldToVfxLocal(worldMid), boardPixelSpan, thickness: 48f, isVertical: false, accentColor);
            }

            // 2. Fire vertical laser beams for every cleared column.
            for (int col = 0; col < GridManager.GridSize; col++)
            {
                if ((result.ClearedColMask & (1 << col)) == 0) continue;

                Vector3 worldMid = (boardView.GetCellWorldCenter(col, 0) + boardView.GetCellWorldCenter(col, GridManager.GridSize - 1)) * 0.5f;
                SpawnLaserBeam(WorldToVfxLocal(worldMid), boardPixelSpan, thickness: 48f, isVertical: true, accentColor);
            }

            // 3. Emit pooled neon shatter shards from cleared cells (budget-capped so multi-line stays 0 GC).
            int shardsPerCell = result.LinesCleared >= 3 ? 2 : (result.LinesCleared == 2 ? 3 : 4);
            for (int y = 0; y < GridManager.GridSize; y++)
            {
                int shift = y * GridManager.GridSize;
                if (((result.ClearedCellsMask >> shift) & 0xFFUL) == 0UL) continue;

                for (int x = 0; x < GridManager.GridSize; x++)
                {
                    if ((result.ClearedCellsMask & (1UL << (shift + x))) == 0UL) continue;

                    Vector2 localPos = WorldToVfxLocal(boardView.GetCellWorldCenter(x, y));
                    Color cellTint = boardView.GetLastClearedCellColor(x, y, accentColor);
                    SpawnShatterBurst(localPos, cellTint, shardsPerCell, speedMin: 180f, speedMax: 460f);
                }
            }

            // 4. Subtle milestone screen flash on Cross-Clear, All-Clear, or Multi-Line!
            if (result.IsAllClear)
            {
                TriggerScreenFlash(new Color(1f, 0.25f, 0.72f, 0.28f), 0.24f);
            }
            else if (result.IsCrossClear || result.LinesCleared >= 2)
            {
                Color flash = Color.Lerp(accentColor, Color.white, 0.35f);
                flash.a = 0.20f;
                TriggerScreenFlash(flash, 0.18f);
            }
        }

        /// <summary>
        /// Fires an explosive fiery neon 3x3 blast burst when the Cyber Bomb skill detonates.
        /// </summary>
        public void PlayBombDetonationVfx(GridBoardView boardView, Vector2Int center, ulong destroyedMask)
        {
            if (!_initialized || boardView == null)
            {
                return;
            }

            Color bombOrange = new Color(1f, 0.48f, 0.08f, 1f);
            Color bombGold = new Color(1f, 0.88f, 0.20f, 1f);

            Vector2 centerLocal = WorldToVfxLocal(boardView.GetCellWorldCenter(center.x, center.y));
            float blastSpan = boardView.CellStep * 3.3f;
            SpawnLaserBeam(centerLocal, blastSpan, thickness: 64f, isVertical: false, bombOrange);
            SpawnLaserBeam(centerLocal, blastSpan, thickness: 64f, isVertical: true, bombGold);

            for (int y = 0; y < GridManager.GridSize; y++)
            {
                int shift = y * GridManager.GridSize;
                if (((destroyedMask >> shift) & 0xFFUL) == 0UL) continue;

                for (int x = 0; x < GridManager.GridSize; x++)
                {
                    if ((destroyedMask & (1UL << (shift + x))) == 0UL) continue;

                    Vector2 localPos = WorldToVfxLocal(boardView.GetCellWorldCenter(x, y));
                    Color tint = boardView.GetLastClearedCellColor(x, y, bombOrange);
                    SpawnShatterBurst(localPos, tint, 6, speedMin: 240f, speedMax: 620f);
                }
            }

            TriggerScreenFlash(new Color(1f, 0.55f, 0.10f, 0.26f), 0.22f);
        }

        private void SpawnLaserBeam(Vector2 center, float targetLength, float thickness, bool isVertical, Color tint)
        {
            int idx = _beamCursor;
            _beamCursor = (_beamCursor + 1) % BeamPoolSize;

            ref LaserBeam b = ref _beams[idx];
            b.Active = true;
            b.Age = 0f;
            b.Lifetime = 0.28f;
            b.TargetLength = targetLength;
            b.BaseThickness = thickness;
            b.IsVertical = isVertical;
            b.BaseColor = Color.Lerp(tint, Color.white, 0.35f);

            b.Rect.anchoredPosition = center;
            b.Rect.localRotation = isVertical ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
            b.Rect.sizeDelta = new Vector2(targetLength * 0.2f, thickness);
            b.Image.color = b.BaseColor;
            b.Rect.gameObject.SetActive(true);
            _hasActiveBeams = true;
        }

        private void SpawnShatterBurst(Vector2 origin, Color color, int count, float speedMin, float speedMax)
        {
            Color brightColor = Color.Lerp(color, Color.white, 0.22f);

            for (int i = 0; i < count; i++)
            {
                int idx = _shardCursor;
                _shardCursor = (_shardCursor + 1) % ShardPoolSize;

                float angleRad = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float speed = UnityEngine.Random.Range(speedMin, speedMax);
                Vector2 jitter = new Vector2(UnityEngine.Random.Range(-24f, 24f), UnityEngine.Random.Range(-24f, 24f));

                ref ShardParticle p = ref _shards[idx];
                p.Active = true;
                p.Age = 0f;
                p.Lifetime = UnityEngine.Random.Range(0.38f, 0.62f);
                p.Position = origin + jitter;
                p.Velocity = new Vector2(Mathf.Cos(angleRad) * speed, Mathf.Sin(angleRad) * speed + 160f);
                p.Angle = UnityEngine.Random.Range(0f, 360f);
                p.AngularVelocity = UnityEngine.Random.Range(-420f, 420f);
                p.StartScale = UnityEngine.Random.Range(0.75f, 1.35f);
                p.BaseColor = brightColor;

                p.Rect.anchoredPosition = p.Position;
                p.Rect.sizeDelta = new Vector2(24f, 24f);
                p.Rect.localScale = new Vector3(p.StartScale, p.StartScale, 1f);
                p.Image.color = brightColor;
                p.Rect.gameObject.SetActive(true);
            }

            _hasActiveShards = true;
        }

        private void TriggerScreenFlash(Color color, float duration)
        {
            if (_screenFlashImage == null) return;
            _flashColor = color;
            _flashDuration = Mathf.Max(0.05f, duration);
            _flashAge = 0f;
            _flashActive = true;
            _screenFlashImage.color = color;
            _screenFlashImage.gameObject.SetActive(true);
        }

        private Vector2 WorldToVfxLocal(Vector3 worldPos)
        {
            Vector3 local = _vfxRoot.InverseTransformPoint(worldPos);
            return new Vector2(local.x, local.y);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
