using System;
using TMPro;
using UnityEngine;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Self-contained Cyber Arcade Lobby / Main Menu screen controller.
    /// Auto-builds its full Synthwave Neon hierarchy under the main Canvas if not yet present,
    /// displays Personal Best, editable Pilot Name, animated jewel logo, pulsing PLAY NOW button,
    /// Online Top 10 shortcut, and a How To Play modal — all with 0-GC Update() motion.
    /// </summary>
    public sealed class LobbyScreenController : MonoBehaviour
    {
        private const float ColumnWidth = CyberNeonSkinApplier.ColumnWidth;
        private const float FadeDuration = 0.22f;

        [SerializeField] private GameObject lobbyPanelRoot;
        [SerializeField] private CanvasGroup lobbyCanvasGroup;
        [SerializeField] private RectTransform floatingEmblem;
        [SerializeField] private RectTransform playButtonRect;
        [SerializeField] private UnityEngine.UI.Button continueButton;
        [SerializeField] private TMP_Text continueButtonLabel;
        [SerializeField] private UnityEngine.UI.Button playButton;
        [SerializeField] private TMP_Text playButtonLabel;
        [SerializeField] private UnityEngine.UI.Button leaderboardButton;
        [SerializeField] private UnityEngine.UI.Button howToPlayButton;
        [SerializeField] private UnityEngine.UI.Button closeHowToPlayButton;
        [SerializeField] private UnityEngine.UI.Button soundToggleButton;
        [SerializeField] private UnityEngine.UI.Image soundToggleIcon;
        [SerializeField] private GameObject howToPlayModal;
        [SerializeField] private TMP_Text bestScoreValueText;
        [SerializeField] private TMP_Text onlineStatusText;
        [SerializeField] private TMP_InputField pilotNameInput;
        [SerializeField] private UnityEngine.UI.Button saveNameButton;

        private readonly char[] _scoreCharBuffer = new char[32];

        private Vector2 _emblemRestPos;
        private bool _isVisible;
        private bool _isFading;
        private float _fadeTarget;
        private bool _isBuilt;

        public bool IsVisible => _isVisible;

        public event Action OnContinueClicked;
        public event Action OnPlayClicked;
        public event Action OnLeaderboardClicked;
        public event Action OnSoundToggleClicked;
        public event Action<string> OnPlayerNameSaved;

        private void OnDestroy()
        {
            UnbindButtons();
        }

        private void Update()
        {
            if (lobbyPanelRoot == null || !lobbyPanelRoot.activeSelf)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;

            // Smooth non-alloc CanvasGroup fade transition.
            if (_isFading && lobbyCanvasGroup != null)
            {
                float step = dt / FadeDuration;
                lobbyCanvasGroup.alpha = Mathf.MoveTowards(lobbyCanvasGroup.alpha, _fadeTarget, step);

                if (Mathf.Approximately(lobbyCanvasGroup.alpha, _fadeTarget))
                {
                    _isFading = false;
                    if (_fadeTarget <= 0f)
                    {
                        lobbyPanelRoot.SetActive(false);
                    }
                    else
                    {
                        lobbyCanvasGroup.interactable = true;
                        lobbyCanvasGroup.blocksRaycasts = true;
                    }
                }
            }

            // Gentle floating emblem hover & tilt (0 GC).
            float t = Time.unscaledTime;
            if (floatingEmblem != null)
            {
                float bobY = Mathf.Sin(t * 2.4f) * 10f;
                float tiltZ = Mathf.Sin(t * 1.5f) * 3.2f;
                floatingEmblem.anchoredPosition = new Vector2(_emblemRestPos.x, _emblemRestPos.y + bobY);
                floatingEmblem.localRotation = Quaternion.Euler(0f, 0f, tiltZ);
            }

            // Subtle breathing pulse on PLAY NOW primary CTA (0 GC).
            if (playButtonRect != null && _isVisible)
            {
                float pulse = 1f + 0.028f * Mathf.Sin(t * 3.8f);
                playButtonRect.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        /// <summary>
        /// Ensures the Cyber Arcade Lobby UI exists under <paramref name="canvasRoot"/>,
        /// layered above Gameplay/Tray and cleanly underneath LeaderboardPanel so Top 10 opens over the Lobby.
        /// </summary>
        public void EnsureBuilt(Transform canvasRoot)
        {
            if (_isBuilt && lobbyPanelRoot != null)
            {
                return;
            }

            if (canvasRoot == null)
            {
                canvasRoot = transform;
            }

            Transform existing = canvasRoot.Find("LobbyPanel");
            if (existing != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            BuildLobbyHierarchy(canvasRoot);
            BindButtons();
            _isBuilt = true;
        }

        public void Show(bool immediate = false)
        {
            EnsureBuilt(transform);

            _isVisible = true;
            if (howToPlayModal != null)
            {
                howToPlayModal.SetActive(false);
            }

            if (lobbyPanelRoot != null)
            {
                lobbyPanelRoot.SetActive(true);
            }

            if (lobbyCanvasGroup != null)
            {
                if (immediate)
                {
                    _isFading = false;
                    lobbyCanvasGroup.alpha = 1f;
                    lobbyCanvasGroup.interactable = true;
                    lobbyCanvasGroup.blocksRaycasts = true;
                }
                else
                {
                    lobbyCanvasGroup.alpha = 0f;
                    lobbyCanvasGroup.interactable = false;
                    lobbyCanvasGroup.blocksRaycasts = true;
                    _fadeTarget = 1f;
                    _isFading = true;
                }
            }
        }

        public void Hide(bool immediate = false)
        {
            _isVisible = false;
            if (howToPlayModal != null)
            {
                howToPlayModal.SetActive(false);
            }

            if (lobbyPanelRoot == null)
            {
                return;
            }

            if (immediate || lobbyCanvasGroup == null || !lobbyPanelRoot.activeSelf)
            {
                _isFading = false;
                if (lobbyCanvasGroup != null)
                {
                    lobbyCanvasGroup.alpha = 0f;
                    lobbyCanvasGroup.interactable = false;
                    lobbyCanvasGroup.blocksRaycasts = false;
                }

                lobbyPanelRoot.SetActive(false);
            }
            else
            {
                lobbyCanvasGroup.interactable = false;
                lobbyCanvasGroup.blocksRaycasts = false;
                _fadeTarget = 0f;
                _isFading = true;
            }
        }

        public void SetBestScore(int bestScore)
        {
            if (bestScoreValueText != null)
            {
                SetGroupedNumber(bestScoreValueText, Mathf.Max(0, bestScore), _scoreCharBuffer);
            }
        }

        public void SetPlayerName(string playerName)
        {
            if (pilotNameInput != null && pilotNameInput.text != playerName)
            {
                pilotNameInput.SetTextWithoutNotify(playerName ?? string.Empty);
            }
        }

        public void SetOnlineStatus(string status)
        {
            if (onlineStatusText != null)
            {
                onlineStatusText.text = string.IsNullOrEmpty(status) ? CyberStrings.StatusReady : status.ToUpperInvariant();
            }
        }

        public void SetSavedRunState(bool hasSavedRun, int savedScore)
        {
            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(hasSavedRun);
            }

            if (hasSavedRun && continueButtonLabel != null)
            {
                continueButtonLabel.text = string.Format(CyberStrings.ContinueButtonFormat, savedScore.ToString("N0"));
            }

            if (playButtonLabel != null)
            {
                playButtonLabel.text = hasSavedRun ? CyberStrings.NewGameButton : CyberStrings.PlayNowButton;
            }

            if (playButtonRect != null && continueButton != null)
            {
                if (hasSavedRun)
                {
                    SetAnchoredRect(continueButton.GetComponent<RectTransform>(),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, -182f), new Vector2(760f, 122f));
                    SetAnchoredRect(playButtonRect,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, -318f), new Vector2(760f, 96f));
                }
                else
                {
                    SetAnchoredRect(playButtonRect,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, -218f), new Vector2(760f, 140f));
                }
            }
        }

        public void SetSoundMutedVisual(bool muted)
        {
            if (soundToggleIcon == null) return;
            Sprite icon = muted ? CyberNeonSkinApplier.SoundOffSprite : CyberNeonSkinApplier.SoundOnSprite;
            if (icon != null) soundToggleIcon.sprite = icon;
            soundToggleIcon.color = muted ? new Color(1f, 0.42f, 0.55f, 1f) : CyberThemePalette.NeonCyan;
        }

        private void BuildLobbyHierarchy(Transform canvasRoot)
        {
            Sprite panelFrame = Resources.Load<Sprite>("CyberArt/CyberPanelFrame");
            Sprite jewelTile = Resources.Load<Sprite>("CyberArt/CyberTile");
            Sprite playIcon = Resources.Load<Sprite>("CyberArt/Icon_Play");
            Sprite trophyIcon = Resources.Load<Sprite>("CyberArt/Icon_Trophy");
            Sprite rotateIcon = Resources.Load<Sprite>("CyberArt/Icon_Rotate");
            Sprite soundOnIcon = Resources.Load<Sprite>("CyberArt/Icon_SoundOn");
            TMP_FontAsset font = CyberVietnameseFontProvider.GetFont();

            // Root full-screen overlay with translucent cosmic veil letting CyberBackdrop shine through!
            var rootObj = new GameObject(
                "LobbyPanel",
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(UnityEngine.UI.Image));
            rootObj.transform.SetParent(canvasRoot, false);

            // Position cleanly underneath LeaderboardPanel so Top 10 opens above Lobby!
            Transform lbPanel = canvasRoot.Find("LeaderboardPanel");
            if (lbPanel != null)
            {
                rootObj.transform.SetSiblingIndex(Mathf.Max(0, lbPanel.GetSiblingIndex()));
            }

            var rootRect = rootObj.GetComponent<RectTransform>();
            StretchFull(rootRect);

            var rootBg = rootObj.GetComponent<UnityEngine.UI.Image>();
            rootBg.color = new Color(0.03f, 0.05f, 0.14f, 0.80f);
            rootBg.raycastTarget = true;

            lobbyPanelRoot = rootObj;
            lobbyCanvasGroup = rootObj.GetComponent<CanvasGroup>();

            // Centered 980px column container for cohesive proportions across 16:9, 21:9, and 9:16.
            var column = new GameObject("LobbyColumn", typeof(RectTransform)).GetComponent<RectTransform>();
            column.SetParent(rootRect, false);
            SetAnchoredRect(column, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ColumnWidth, 1920f));

            // Top-right Sound Mute toggle in Lobby
            soundToggleButton = CreateNeonButton(
                column, "LobbySoundButton", string.Empty, font, panelFrame,
                CyberThemePalette.Top10Normal, CyberThemePalette.Top10Hover, CyberThemePalette.Top10Pressed, CyberThemePalette.RotateDisabled,
                CyberThemePalette.NeonCyan, Color.white, 20f,
                soundOnIcon, CyberThemePalette.NeonCyan, iconSize: 40f, iconLeft: 18f);
            SetAnchoredRect(soundToggleButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -44f), new Vector2(76f, 76f));
            Transform sIcon = soundToggleButton.transform.Find("NeonIcon");
            if (sIcon != null) soundToggleIcon = sIcon.GetComponent<UnityEngine.UI.Image>();

            // 1. Animated Floating Neon Jewel Cluster Emblem (5 crisp beveled blocks!)
            floatingEmblem = new GameObject("FloatingEmblem", typeof(RectTransform)).GetComponent<RectTransform>();
            floatingEmblem.SetParent(column, false);
            _emblemRestPos = new Vector2(0f, 695f);
            SetAnchoredRect(floatingEmblem, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), _emblemRestPos, new Vector2(220f, 220f));
            BuildEmblemTiles(floatingEmblem, jewelTile);

            // 2. Hero Arcade Title Block
            TMP_Text titleTop = CreateText(column, "TitleCyber", "CYBER", 82f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(titleTop.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 505f), new Vector2(920f, 96f));
            titleTop.enableVertexGradient = true;
            titleTop.colorGradient = CyberThemePalette.ScoreGradient;
            titleTop.characterSpacing = 14f;
            AddShadow(titleTop.gameObject, new Color(0f, 0.35f, 0.55f, 0.9f), new Vector2(0f, -6f));

            TMP_Text titleMain = CreateText(column, "TitleBlockBlast", "BLOCK BLAST", 96f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(titleMain.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 404f), new Vector2(960f, 110f));
            titleMain.enableVertexGradient = true;
            titleMain.colorGradient = new VertexGradient(
                CyberThemePalette.NeonCyan,
                CyberThemePalette.NeonGold,
                CyberThemePalette.NeonMagenta,
                CyberThemePalette.NeonViolet);
            titleMain.characterSpacing = 6f;
            AddShadow(titleMain.gameObject, new Color(0.06f, 0.01f, 0.14f, 0.95f), new Vector2(0f, -7f));

            // Subtitle Badge Pill
            RectTransform pill = CreateGlassPanel(column, "EditionPill", panelFrame, new Color(0.08f, 0.16f, 0.38f, 0.92f), CyberThemePalette.NeonCyan, 2.5f);
            SetAnchoredRect(pill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 304f), new Vector2(520f, 54f));
            TMP_Text pillTxt = CreateText(pill, "PillLabel", CyberStrings.LobbyEditionPill, 24f, font, TextAlignmentOptions.Center);
            StretchFull(pillTxt.rectTransform);
            pillTxt.color = CyberThemePalette.NeonIce;
            pillTxt.characterSpacing = 4f;

            // 3. Pilot Profile & Best Score Card (920 x 296)
            RectTransform profileCard = CreateGlassPanel(column, "ProfileCard", panelFrame, CyberThemePalette.TopHudSurface, new Color(0f, 0.96f, 1f, 0.78f), 3.5f);
            SetAnchoredRect(profileCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 65f), new Vector2(920f, 296f));

            // Best Score top row inside ProfileCard
            CreateIcon(profileCard, "BestTrophyIcon", trophyIcon, CyberThemePalette.NeonGold,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(46f, -44f), new Vector2(64f, 64f));

            TMP_Text bestCap = CreateText(profileCard, "BestCaption", CyberStrings.LobbyBestCaption, 22f, font, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(bestCap.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(132f, -32f), new Vector2(360f, 34f));
            bestCap.color = CyberThemePalette.NeonGold;
            bestCap.characterSpacing = 3f;

            bestScoreValueText = CreateText(profileCard, "BestValue", "0", 62f, font, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(bestScoreValueText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(132f, -66f), new Vector2(420f, 76f));
            bestScoreValueText.enableVertexGradient = true;
            bestScoreValueText.colorGradient = CyberThemePalette.BestGradient;
            AddShadow(bestScoreValueText.gameObject, new Color(0.05f, 0.03f, 0.12f, 0.9f), new Vector2(2f, -3f));

            // Online status pill on upper right of ProfileCard
            RectTransform statusBadge = CreateGlassPanel(profileCard, "StatusBadge", panelFrame, new Color(0.05f, 0.11f, 0.27f, 0.95f), new Color(0f, 0.95f, 1f, 0.45f), 2f);
            SetAnchoredRect(statusBadge, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -54f), new Vector2(320f, 54f));
            onlineStatusText = CreateText(statusBadge, "OnlineStatusText", CyberStrings.StatusReady, 20f, font, TextAlignmentOptions.Center);
            StretchFull(onlineStatusText.rectTransform);
            onlineStatusText.color = CyberThemePalette.NeonCyan;
            onlineStatusText.characterSpacing = 2f;

            // Divider inside ProfileCard
            var divObj = new GameObject("ProfileDivider", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            divObj.transform.SetParent(profileCard, false);
            SetAnchoredRect(divObj.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(848f, 2f));
            var divImg = divObj.GetComponent<UnityEngine.UI.Image>();
            divImg.color = new Color(0f, 0.95f, 1f, 0.25f);
            divImg.raycastTarget = false;

            // Pilot Name input + Save button on lower row
            TMP_Text nameCap = CreateText(profileCard, "NameCaption", CyberStrings.LobbyNameCaption, 20f, font, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(nameCap.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(38f, 96f), new Vector2(280f, 28f));
            nameCap.color = CyberThemePalette.NeonIce;
            nameCap.characterSpacing = 3f;

            pilotNameInput = CreateInputField(profileCard, "LobbyNameInput", CyberStrings.LobbyNamePlaceholder, font, panelFrame,
                new Vector2(36f, 22f), new Vector2(616f, 68f));

            saveNameButton = CreateNeonButton(
                profileCard, "LobbySaveNameBtn", CyberStrings.SaveButton, font, panelFrame,
                CyberThemePalette.RotateNormal, CyberThemePalette.RotateHover, CyberThemePalette.RotatePressed, CyberThemePalette.RotateDisabled,
                CyberThemePalette.NeonCyan, CyberThemePalette.NeonCyan, 26f, null, Color.white);
            SetAnchoredRect(saveNameButton.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 22f), new Vector2(212f, 68f));

            // 4A. Continue Saved Run Button (visible automatically when an auto-saved match exists!)
            continueButton = CreateNeonButton(
                column, "ContinueRunButton", "TIẾP TỤC", font, panelFrame,
                CyberThemePalette.PlayAgainNormal, CyberThemePalette.PlayAgainHover, CyberThemePalette.PlayAgainPressed, CyberThemePalette.RotateDisabled,
                new Color(0.75f, 1f, 0.85f, 0.98f), CyberThemePalette.TextDarkOnBright, 38f,
                playIcon, CyberThemePalette.TextDarkOnBright, iconSize: 46f, iconLeft: 92f, labelLeftShift: 48f);
            SetAnchoredRect(continueButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -182f), new Vector2(760f, 122f));
            continueButtonLabel = continueButton.transform.Find("Label")?.GetComponent<TMP_Text>();
            continueButton.gameObject.SetActive(false);

            // 4B. Primary PLAY NOW / NEW GAME Button
            playButton = CreateNeonButton(
                column, "PlayNowButton", CyberStrings.PlayNowButton, font, panelFrame,
                CyberThemePalette.SubmitNormal, CyberThemePalette.SubmitHover, CyberThemePalette.SubmitPressed, CyberThemePalette.RotateDisabled,
                new Color(0.70f, 0.98f, 1f, 0.96f), CyberThemePalette.TextDarkOnBright, 42f,
                playIcon, CyberThemePalette.TextDarkOnBright, iconSize: 48f, iconLeft: 160f, labelLeftShift: 48f);
            playButtonRect = playButton.GetComponent<RectTransform>();
            playButtonLabel = playButton.transform.Find("Label")?.GetComponent<TMP_Text>();
            SetAnchoredRect(playButtonRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -218f), new Vector2(760f, 140f));

            // 5. Secondary Buttons Row: TOP 10 + HƯỚNG DẪN
            leaderboardButton = CreateNeonButton(
                column, "LobbyLeaderboardButton", CyberStrings.Top10Button, font, panelFrame,
                CyberThemePalette.Top10Normal, CyberThemePalette.Top10Hover, CyberThemePalette.Top10Pressed, CyberThemePalette.RotateDisabled,
                CyberThemePalette.NeonGold, Color.white, 30f,
                trophyIcon, CyberThemePalette.NeonGold, iconSize: 42f, iconLeft: 48f, labelLeftShift: 44f);
            SetAnchoredRect(leaderboardButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-197f, -438f), new Vector2(366f, 102f));

            howToPlayButton = CreateNeonButton(
                column, "HowToPlayButton", CyberStrings.HowToPlayButton, font, panelFrame,
                CyberThemePalette.RerollNormal, CyberThemePalette.RerollHover, CyberThemePalette.RerollPressed, CyberThemePalette.RerollDisabled,
                CyberThemePalette.NeonMagenta, Color.white, 28f,
                rotateIcon, CyberThemePalette.NeonPinkLight, iconSize: 38f, iconLeft: 28f, labelLeftShift: 44f);
            SetAnchoredRect(howToPlayButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(197f, -438f), new Vector2(366f, 102f));

            // 6. 3 Compact Arcade Feature Chips at Bottom
            BuildFeatureChip(column, "Chip1", CyberStrings.Chip1Title, CyberStrings.Chip1Sub, CyberThemePalette.NeonCyan, panelFrame, font, new Vector2(-308f, -612f));
            BuildFeatureChip(column, "Chip2", CyberStrings.Chip2Title, CyberStrings.Chip2Sub, CyberThemePalette.NeonGold, panelFrame, font, new Vector2(0f, -612f));
            BuildFeatureChip(column, "Chip3", CyberStrings.Chip3Title, CyberStrings.Chip3Sub, CyberThemePalette.NeonMagenta, panelFrame, font, new Vector2(308f, -612f));

            // Footer
            TMP_Text footer = CreateText(column, "FooterText", CyberStrings.FooterText, 22f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(900f, 36f));
            footer.color = new Color(0.58f, 0.72f, 0.94f, 0.72f);
            footer.characterSpacing = 3f;

            // 7. How To Play Modal Overlay (hidden by default)
            BuildHowToPlayModal(rootRect, panelFrame, font);
        }

        private void BuildEmblemTiles(RectTransform parent, Sprite jewelSprite)
        {
            // Asymmetric glowing 5-tile Cyber L/Plus cluster showcase
            Vector2[] coords =
            {
                new Vector2(-64f, -44f),
                new Vector2(0f, -44f),
                new Vector2(64f, -44f),
                new Vector2(0f, 20f),
                new Vector2(64f, 20f)
            };

            Color[] colors =
            {
                CyberThemePalette.NeonCyan,
                CyberThemePalette.NeonBlue,
                CyberThemePalette.NeonViolet,
                CyberThemePalette.NeonGold,
                CyberThemePalette.NeonMagenta
            };

            for (int i = 0; i < coords.Length; i++)
            {
                var tileObj = new GameObject($"EmblemTile_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                tileObj.transform.SetParent(parent, false);
                var rt = tileObj.GetComponent<RectTransform>();
                SetAnchoredRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), coords[i], new Vector2(58f, 58f));
                var img = tileObj.GetComponent<UnityEngine.UI.Image>();
                img.sprite = jewelSprite;
                img.type = UnityEngine.UI.Image.Type.Simple;
                img.color = colors[i];
                img.raycastTarget = false;

                var shadow = tileObj.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectColor = new Color(colors[i].r, colors[i].g, colors[i].b, 0.45f);
                shadow.effectDistance = new Vector2(0f, -6f);
            }
        }

        private void BuildFeatureChip(
            RectTransform parent,
            string name,
            string title,
            string subtitle,
            Color accent,
            Sprite panelFrame,
            TMP_FontAsset font,
            Vector2 anchoredPos)
        {
            RectTransform chip = CreateGlassPanel(parent, name, panelFrame, new Color(0.08f, 0.12f, 0.28f, 0.90f), new Color(accent.r, accent.g, accent.b, 0.65f), 2.5f);
            SetAnchoredRect(chip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, new Vector2(288f, 118f));

            TMP_Text t1 = CreateText(chip, "Title", title, 25f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(t1.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(-16f, 0f));
            t1.color = accent;
            t1.characterSpacing = 2f;

            TMP_Text t2 = CreateText(chip, "Sub", subtitle, 21f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(t2.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(-16f, 0f));
            t2.color = CyberThemePalette.TextSecondary;
        }

        private void BuildHowToPlayModal(RectTransform rootRect, Sprite panelFrame, TMP_FontAsset font)
        {
            var dimObj = new GameObject("HowToPlayModal", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            dimObj.transform.SetParent(rootRect, false);
            StretchFull(dimObj.GetComponent<RectTransform>());
            var dimImg = dimObj.GetComponent<UnityEngine.UI.Image>();
            dimImg.color = new Color(0.02f, 0.04f, 0.10f, 0.86f);
            dimImg.raycastTarget = true;

            RectTransform card = CreateGlassPanel(dimObj.transform, "RulesCard", panelFrame, CyberThemePalette.ModalCardSurface, CyberThemePalette.NeonCyan, 3.5f);
            SetAnchoredRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 820f));

            TMP_Text header = CreateText(card, "RulesTitle", CyberStrings.RulesTitle, 46f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(-40f, 64f));
            header.enableVertexGradient = true;
            header.colorGradient = CyberThemePalette.TitleGradient;
            header.characterSpacing = 4f;

            AddRuleRow(card, "Rule1", "01", CyberStrings.Rule1Title, CyberStrings.Rule1Desc, CyberThemePalette.NeonCyan, panelFrame, font, -130f);
            AddRuleRow(card, "Rule2", "02", CyberStrings.Rule2Title, CyberStrings.Rule2Desc, CyberThemePalette.NeonGold, panelFrame, font, -304f);
            AddRuleRow(card, "Rule3", "03", CyberStrings.Rule3Title, CyberStrings.Rule3Desc, CyberThemePalette.NeonMagenta, panelFrame, font, -478f);

            closeHowToPlayButton = CreateNeonButton(
                card, "CloseRulesButton", CyberStrings.RulesCloseButton, font, panelFrame,
                CyberThemePalette.PlayAgainNormal, CyberThemePalette.PlayAgainHover, CyberThemePalette.PlayAgainPressed, CyberThemePalette.RotateDisabled,
                new Color(0.75f, 1f, 0.85f, 0.95f), CyberThemePalette.TextDarkOnBright, 34f, null, Color.white);
            SetAnchoredRect(closeHowToPlayButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(360f, 94f));

            howToPlayModal = dimObj;
            howToPlayModal.SetActive(false);
        }

        private static void AddRuleRow(
            RectTransform parent,
            string name,
            string num,
            string title,
            string desc,
            Color accent,
            Sprite panelFrame,
            TMP_FontAsset font,
            float yTop)
        {
            RectTransform row = CreateGlassPanel(parent, name, panelFrame, new Color(0.06f, 0.10f, 0.24f, 0.92f), new Color(accent.r, accent.g, accent.b, 0.55f), 2f);
            SetAnchoredRect(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, yTop), new Vector2(820f, 154f));

            TMP_Text numTxt = CreateText(row, "Num", num, 42f, font, TextAlignmentOptions.Center);
            SetAnchoredRect(numTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(86f, 86f));
            numTxt.color = accent;

            TMP_Text titleTxt = CreateText(row, "RuleTitle", title, 28f, font, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(titleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(124f, -18f), new Vector2(-148f, 40f));
            titleTxt.color = Color.white;

            TMP_Text descTxt = CreateText(row, "RuleDesc", desc, 22f, font, TextAlignmentOptions.TopLeft);
            SetAnchoredRect(descTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(124f, -62f), new Vector2(-148f, -74f));
            descTxt.fontStyle = FontStyles.Normal;
            descTxt.color = CyberThemePalette.TextSecondary;
            descTxt.textWrappingMode = TextWrappingModes.Normal;
        }

        private void BindButtons()
        {
            UnbindButtons();
            if (continueButton != null) continueButton.onClick.AddListener(HandleContinueClicked);
            if (playButton != null) playButton.onClick.AddListener(HandlePlayClicked);
            if (leaderboardButton != null) leaderboardButton.onClick.AddListener(HandleLeaderboardClicked);
            if (howToPlayButton != null) howToPlayButton.onClick.AddListener(HandleOpenHowToPlay);
            if (closeHowToPlayButton != null) closeHowToPlayButton.onClick.AddListener(HandleCloseHowToPlay);
            if (saveNameButton != null) saveNameButton.onClick.AddListener(HandleSaveNameClicked);
            if (soundToggleButton != null) soundToggleButton.onClick.AddListener(HandleSoundToggleClicked);
        }

        private void UnbindButtons()
        {
            if (continueButton != null) continueButton.onClick.RemoveListener(HandleContinueClicked);
            if (playButton != null) playButton.onClick.RemoveListener(HandlePlayClicked);
            if (leaderboardButton != null) leaderboardButton.onClick.RemoveListener(HandleLeaderboardClicked);
            if (howToPlayButton != null) howToPlayButton.onClick.RemoveListener(HandleOpenHowToPlay);
            if (closeHowToPlayButton != null) closeHowToPlayButton.onClick.RemoveListener(HandleCloseHowToPlay);
            if (saveNameButton != null) saveNameButton.onClick.RemoveListener(HandleSaveNameClicked);
            if (soundToggleButton != null) soundToggleButton.onClick.RemoveListener(HandleSoundToggleClicked);
        }

        private void HandleContinueClicked() => OnContinueClicked?.Invoke();
        private void HandlePlayClicked() => OnPlayClicked?.Invoke();
        private void HandleLeaderboardClicked() => OnLeaderboardClicked?.Invoke();
        private void HandleSoundToggleClicked() => OnSoundToggleClicked?.Invoke();
        private void HandleOpenHowToPlay() { if (howToPlayModal != null) howToPlayModal.SetActive(true); }
        private void HandleCloseHowToPlay() { if (howToPlayModal != null) howToPlayModal.SetActive(false); }

        private void HandleSaveNameClicked()
        {
            string rawName = pilotNameInput != null ? pilotNameInput.text : string.Empty;
            OnPlayerNameSaved?.Invoke(rawName);
        }

        private static RectTransform CreateGlassPanel(Transform parent, string name, Sprite frameSprite, Color fill, Color rim, float rimWidth)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            obj.transform.SetParent(parent, false);
            var img = obj.GetComponent<UnityEngine.UI.Image>();
            if (frameSprite != null)
            {
                img.sprite = frameSprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }

            img.color = fill;
            img.raycastTarget = false;

            var outline = obj.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = rim;
            outline.effectDistance = new Vector2(rimWidth, -rimWidth);

            AddShadow(obj, new Color(0f, 0f, 0.06f, 0.55f), new Vector2(0f, -8f));
            return obj.GetComponent<RectTransform>();
        }

        private static UnityEngine.UI.Button CreateNeonButton(
            Transform parent,
            string name,
            string caption,
            TMP_FontAsset font,
            Sprite frameSprite,
            Color normal,
            Color hover,
            Color pressed,
            Color disabled,
            Color rimColor,
            Color textColor,
            float fontSize,
            Sprite iconSprite,
            Color iconColor,
            float iconSize = 40f,
            float iconLeft = 24f,
            float labelLeftShift = 0f)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            obj.transform.SetParent(parent, false);

            var img = obj.GetComponent<UnityEngine.UI.Image>();
            if (frameSprite != null)
            {
                img.sprite = frameSprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }

            img.color = Color.white;
            img.raycastTarget = true;

            var btn = obj.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
            btn.colors = CyberThemePalette.CreateButtonColorBlock(normal, hover, pressed, disabled);

            var outline = obj.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = rimColor;
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            if (iconSprite != null)
            {
                CreateIcon(obj.transform, "NeonIcon", iconSprite, iconColor,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(iconLeft, 0f), new Vector2(iconSize, iconSize));
            }

            TMP_Text lbl = CreateText(obj.transform, "Label", caption, fontSize, font, TextAlignmentOptions.Center);
            StretchFull(lbl.rectTransform);
            if (labelLeftShift > 0f)
            {
                lbl.rectTransform.offsetMin = new Vector2(labelLeftShift, 0f);
            }

            lbl.color = textColor;
            lbl.characterSpacing = 3f;
            return btn;
        }

        private static TMP_InputField CreateInputField(
            Transform parent,
            string name,
            string placeholder,
            TMP_FontAsset font,
            Sprite frameSprite,
            Vector2 posFromBottomLeft,
            Vector2 size)
        {
            var rootObj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(TMP_InputField));
            rootObj.transform.SetParent(parent, false);
            var rootRect = rootObj.GetComponent<RectTransform>();
            SetAnchoredRect(rootRect, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), posFromBottomLeft, size);

            var bg = rootObj.GetComponent<UnityEngine.UI.Image>();
            if (frameSprite != null)
            {
                bg.sprite = frameSprite;
                bg.type = UnityEngine.UI.Image.Type.Sliced;
            }

            bg.color = CyberThemePalette.InputSurface;
            var outline = rootObj.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0f, 0.95f, 1f, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D)).GetComponent<RectTransform>();
            textArea.SetParent(rootRect, false);
            textArea.anchorMin = Vector2.zero;
            textArea.anchorMax = Vector2.one;
            textArea.offsetMin = new Vector2(20f, 8f);
            textArea.offsetMax = new Vector2(-20f, -8f);

            TMP_Text ph = CreateText(textArea, "Placeholder", placeholder, 26f, font, TextAlignmentOptions.MidlineLeft);
            StretchFull(ph.rectTransform);
            ph.color = new Color(0.45f, 0.56f, 0.78f, 0.85f);
            ph.fontStyle = FontStyles.Normal;

            TMP_Text txt = CreateText(textArea, "Text", string.Empty, 28f, font, TextAlignmentOptions.MidlineLeft);
            StretchFull(txt.rectTransform);
            txt.color = Color.white;

            var input = rootObj.GetComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = textArea;
            input.placeholder = ph;
            input.textComponent = txt;
            input.characterLimit = 24;
            return input;
        }

        private static void CreateIcon(
            Transform parent,
            string name,
            Sprite sprite,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size)
        {
            if (sprite == null) return;
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            obj.transform.SetParent(parent, false);
            SetAnchoredRect(obj.GetComponent<RectTransform>(), anchorMin, anchorMax, pivot, anchoredPos, size);
            var img = obj.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = color;
            img.raycastTarget = false;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            TMP_FontAsset font,
            TextAlignmentOptions alignment)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var tmp = obj.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void AddShadow(GameObject obj, Color color, Vector2 dist)
        {
            var shadow = obj.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = dist;
        }

        private static TMP_FontAsset LoadDefaultFont()
        {
            if (TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size)
        {
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
        }

        private static void SetGroupedNumber(TMP_Text target, long value, char[] buffer)
        {
            bool negative = value < 0;
            ulong abs = negative ? (ulong)(-(value + 1)) + 1UL : (ulong)value;

            int pos = buffer.Length;
            int group = 0;

            do
            {
                if (group == 3)
                {
                    buffer[--pos] = ',';
                    group = 0;
                }

                buffer[--pos] = (char)('0' + (abs % 10UL));
                abs /= 10UL;
                group++;
            }
            while (abs > 0UL && pos > 1);

            if (negative && pos > 0)
            {
                buffer[--pos] = '-';
            }

            target.SetCharArray(buffer, pos, buffer.Length - pos);
        }
    }
}
