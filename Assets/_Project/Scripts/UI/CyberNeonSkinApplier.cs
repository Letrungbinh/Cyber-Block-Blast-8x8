using CyberBlockBlast.Gameplay;
using TMPro;
using UnityEngine;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Applies the vivid Synthwave Cyber Neon visual theme AND unified 980px arcade column proportions
    /// cleanly to both existing scenes at Play start and Editor-built scenes.
    /// Idempotent: safe to call repeatedly without duplicating child objects or components.
    /// </summary>
    public static class CyberNeonSkinApplier
    {
        public const float ColumnWidth = 980f;
        public const float BoardCellSize = 110f;
        public const float BoardCellSpacing = 8f;
        public const float ChunkyTrayScale = 0.66f;

        private static Sprite _backdropSprite;
        private static Sprite _panelFrameSprite;
        private static Sprite _glossyTileSprite;
        private static Sprite _emptyCellSprite;
        private static Sprite _iconRotateSprite;
        private static Sprite _iconRerollSprite;
        private static Sprite _iconTrophySprite;
        private static Sprite _iconHomeSprite;
        private static Sprite _iconBombSprite;
        private static Sprite _iconSoundOnSprite;
        private static Sprite _iconSoundOffSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _backdropSprite = null;
            _panelFrameSprite = null;
            _glossyTileSprite = null;
            _emptyCellSprite = null;
            _iconRotateSprite = null;
            _iconRerollSprite = null;
            _iconTrophySprite = null;
            _iconHomeSprite = null;
            _iconBombSprite = null;
            _iconSoundOnSprite = null;
            _iconSoundOffSprite = null;
        }

        public static Sprite SoundOnSprite
        {
            get { EnsureSpritesLoaded(); return _iconSoundOnSprite; }
        }

        public static Sprite SoundOffSprite
        {
            get { EnsureSpritesLoaded(); return _iconSoundOffSprite; }
        }

        public static Sprite GlossyTileSprite
        {
            get
            {
                EnsureSpritesLoaded();
                return _glossyTileSprite;
            }
        }

        public static Sprite EmptyCellSprite
        {
            get
            {
                EnsureSpritesLoaded();
                return _emptyCellSprite;
            }
        }

        public static void ApplyToSceneCanvas(Transform canvasRoot)
        {
            if (canvasRoot == null)
            {
                return;
            }

            EnsureSpritesLoaded();

            // 1. Non-stretching square Synthwave Cyber Backdrop (fills 16:9, 21:9, and 9:16 with square grid!)
            Transform backdrop = canvasRoot.Find("Backdrop");
            if (backdrop != null)
            {
                var bgRect = backdrop as RectTransform;
                if (bgRect != null)
                {
                    StretchFull(bgRect);
                }

                var bgImg = backdrop.GetComponent<UnityEngine.UI.Image>();
                if (bgImg != null && _backdropSprite != null)
                {
                    bgImg.sprite = _backdropSprite;
                    bgImg.type = UnityEngine.UI.Image.Type.Simple;
                    bgImg.color = Color.white;
                    bgImg.preserveAspect = false;
                }

                var fitter = backdrop.GetComponent<UnityEngine.UI.AspectRatioFitter>();
                if (fitter == null)
                {
                    fitter = backdrop.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
                }

                fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = 1f;
            }

            // 2. Centered TopHUD Card (980x216 aligned to Board & Tray column on every screen width!)
            Transform topHud = canvasRoot.Find("TopHUD");
            if (topHud != null)
            {
                SetAnchoredRect(
                    topHud as RectTransform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -28f), new Vector2(ColumnWidth, 216f));

                StyleGlassPanel(topHud, CyberThemePalette.TopHudSurface, new Color(0f, 0.96f, 1f, 0.72f), 3f);

                // Bold Arcade Title Header
                Transform titleTransform = topHud.Find("TitleText");
                if (titleTransform != null)
                {
                    SetAnchoredRect(
                        titleTransform as RectTransform,
                        new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-24f, -12f), new Vector2(-110f, 48f));
                    StyleGradientText(titleTransform, CyberThemePalette.TitleGradient, 5f, 32f, TextAlignmentOptions.Center);
                    SetTmpText(titleTransform, CyberStrings.GameTitleInline);
                }

                // Compact Mute / Unmute sound toggle in TopHUD top-right corner
                EnsureTopHudSoundButton(topHud);

                // Subtle Cyan horizontal neon divider between Title & Score Readout
                EnsureNeonDivider(topHud, "HeaderDivider", -66f, ColumnWidth - 72f, new Color(0f, 0.95f, 1f, 0.28f));

                // Compact Home / Lobby button on left edge of TopHUD
                EnsureTopHudHomeButton(topHud);

                // Score column (left-center)
                Transform scoreCaption = topHud.Find("ScoreCaption");
                if (scoreCaption != null)
                {
                    SetNormalizedRect(scoreCaption as RectTransform, new Vector2(0.16f, 0.44f), new Vector2(0.44f, 0.65f));
                    var tmp = scoreCaption.GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.text = CyberStrings.ScoreCaption;
                        tmp.color = CyberThemePalette.NeonIce;
                        tmp.fontSize = 22f;
                        tmp.characterSpacing = 3f;
                        tmp.alignment = TextAlignmentOptions.Center;
                    }
                }

                Transform scoreText = topHud.Find("CurrentScoreText");
                if (scoreText != null)
                {
                    SetNormalizedRect(scoreText as RectTransform, new Vector2(0.16f, 0.06f), new Vector2(0.44f, 0.48f));
                    StyleGradientText(scoreText, CyberThemePalette.ScoreGradient, 1.5f, 60f, TextAlignmentOptions.Center);
                }

                // Best Score column (right-center)
                Transform bestCaption = topHud.Find("BestCaption");
                if (bestCaption != null)
                {
                    SetNormalizedRect(bestCaption as RectTransform, new Vector2(0.44f, 0.44f), new Vector2(0.72f, 0.65f));
                    var tmp = bestCaption.GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.text = CyberStrings.BestCaption;
                        tmp.color = CyberThemePalette.NeonGold;
                        tmp.fontSize = 22f;
                        tmp.characterSpacing = 3f;
                        tmp.alignment = TextAlignmentOptions.Center;
                    }
                }

                Transform bestText = topHud.Find("BestScoreText");
                if (bestText != null)
                {
                    SetNormalizedRect(bestText as RectTransform, new Vector2(0.44f, 0.06f), new Vector2(0.72f, 0.48f));
                    StyleGradientText(bestText, CyberThemePalette.BestGradient, 1.5f, 52f, TextAlignmentOptions.Center);
                }

                // Top 10 Button (right edge)
                Transform top10Btn = topHud.Find("OpenLeaderboardButton");
                if (top10Btn != null)
                {
                    SetAnchoredRect(
                        top10Btn as RectTransform,
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                        new Vector2(-24f, 24f), new Vector2(228f, 94f));

                    SetTmpText(top10Btn.Find("Label"), CyberStrings.Top10Button);
                    StyleInteractiveButton(
                        top10Btn,
                        CyberThemePalette.Top10Normal,
                        CyberThemePalette.Top10Hover,
                        CyberThemePalette.Top10Pressed,
                        CyberThemePalette.RotateDisabled,
                        new Color(1f, 0.84f, 0.04f, 0.90f),
                        _iconTrophySprite,
                        CyberThemePalette.NeonGold,
                        iconSize: 36f,
                        iconLeftOffset: 20f,
                        shiftLabelsRight: 54f,
                        mainLabelFontSize: 26f);
                }
            }

            // 3. Pulsing Combo Badge + 3-Move Combo Energy Bar
            Transform comboBadge = canvasRoot.Find("ComboBadge");
            if (comboBadge != null)
            {
                SetAnchoredRect(
                    comboBadge as RectTransform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -244f), new Vector2(360f, 60f));

                StyleGlassPanel(comboBadge, CyberThemePalette.NeonMagenta, new Color(1f, 0.86f, 0.15f, 0.95f), 3f);
                Transform comboText = comboBadge.Find("ComboText");
                if (comboText != null)
                {
                    var rt = comboText as RectTransform;
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(0f, 0.18f);
                        rt.anchorMax = new Vector2(1f, 1f);
                        rt.offsetMin = Vector2.zero;
                        rt.offsetMax = Vector2.zero;
                    }

                    var tmp = comboText.GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.fontSize = 28f;
                        tmp.characterSpacing = 3f;
                        AddTextShadow(tmp, new Color(0.18f, 0f, 0.2f, 0.85f));
                    }
                }

                EnsureComboEnergyBar(comboBadge);
            }

            // 4. Commanding 980x980 Board Frame + 110px Crisp Square Jewel Cells
            Transform boardFrame = canvasRoot.Find("BoardFrame_8x8");
            if (boardFrame != null)
            {
                SetAnchoredRect(
                    boardFrame as RectTransform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 168f), new Vector2(ColumnWidth, ColumnWidth));

                StyleGlassPanel(boardFrame, CyberThemePalette.BoardFrameSurface, new Color(0f, 0.96f, 1f, 0.82f), 4f);
                var boardView = boardFrame.GetComponent<GridBoardView>();
                if (boardView != null)
                {
                    boardView.ResizeBoardLayout(BoardCellSize, BoardCellSpacing);
                    boardView.ApplyNeonThemeSprites(
                        _glossyTileSprite,
                        _emptyCellSprite,
                        CyberThemePalette.EmptyCellEven,
                        CyberThemePalette.EmptyCellOdd);
                }
            }

            // 5. Hybrid Casual Skills Bar (980x124 — 3 balanced buttons: 314px each + 19px gaps)
            Transform skillsBar = canvasRoot.Find("SkillsBar");
            if (skillsBar != null)
            {
                SetAnchoredRect(
                    skillsBar as RectTransform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -412f), new Vector2(ColumnWidth, 124f));

                Transform rotateBtn = skillsBar.Find("RotateSkillButton");
                if (rotateBtn != null)
                {
                    SetAnchoredRect(
                        rotateBtn as RectTransform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(-333f, 0f), new Vector2(314f, 124f));

                    SetTmpText(rotateBtn.Find("Label"), CyberStrings.RotateSkillLabel);
                    StyleInteractiveButton(
                        rotateBtn,
                        CyberThemePalette.RotateNormal,
                        CyberThemePalette.RotateHover,
                        CyberThemePalette.RotatePressed,
                        CyberThemePalette.RotateDisabled,
                        new Color(0f, 0.96f, 1f, 0.94f),
                        _iconRotateSprite,
                        CyberThemePalette.NeonCyan,
                        iconSize: 42f,
                        iconLeftOffset: 20f,
                        shiftLabelsRight: 66f,
                        mainLabelFontSize: 26f,
                        costLabelFontSize: 22f);
                }

                Transform rerollBtn = skillsBar.Find("RerollSkillButton");
                if (rerollBtn != null)
                {
                    SetAnchoredRect(
                        rerollBtn as RectTransform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(314f, 124f));

                    SetTmpText(rerollBtn.Find("Label"), CyberStrings.RerollSkillLabel);
                    StyleInteractiveButton(
                        rerollBtn,
                        CyberThemePalette.RerollNormal,
                        CyberThemePalette.RerollHover,
                        CyberThemePalette.RerollPressed,
                        CyberThemePalette.RerollDisabled,
                        new Color(1f, 0.25f, 0.65f, 0.94f),
                        _iconRerollSprite,
                        CyberThemePalette.NeonPinkLight,
                        iconSize: 42f,
                        iconLeftOffset: 20f,
                        shiftLabelsRight: 66f,
                        mainLabelFontSize: 26f,
                        costLabelFontSize: 22f);
                }

                EnsureBombSkillButton(skillsBar);
            }

            // 6. Bottom Tray (980x400 with 3 individual recessed slot pods + chunky 0.66x blocks!)
            Transform bottomTray = canvasRoot.Find("BottomTray");
            if (bottomTray != null)
            {
                SetAnchoredRect(
                    bottomTray as RectTransform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 52f), new Vector2(ColumnWidth, 400f));

                StyleGlassPanel(bottomTray, CyberThemePalette.BottomTraySurface, new Color(1f, 0.18f, 0.55f, 0.68f), 3f);

                float[] podOffsetsX = { -308f, 0f, 308f };
                for (int i = 0; i < 3; i++)
                {
                    Transform slotTransform = bottomTray.Find($"TraySlot_{i}");
                    if (slotTransform != null)
                    {
                        SetAnchoredRect(
                            slotTransform as RectTransform,
                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2(podOffsetsX[i], 0f), new Vector2(292f, 344f));

                        EnsureTrayPodBackdrop(slotTransform);
                    }
                }

                DraggableBlock[] draggables = bottomTray.GetComponentsInChildren<DraggableBlock>(true);
                for (int i = 0; i < draggables.Length; i++)
                {
                    var dragRect = draggables[i].transform as RectTransform;
                    if (dragRect != null)
                    {
                        dragRect.sizeDelta = new Vector2(284f, 336f);
                    }

                    if (_glossyTileSprite != null)
                    {
                        draggables[i].ConfigureCellSprite(_glossyTileSprite);
                    }

                    draggables[i].ConfigureTrayScale(ChunkyTrayScale);
                }
            }

            // 7. Reset DragLayer & FloatingTextLayer to clean full-screen overlays
            Transform dragLayer = canvasRoot.Find("DragLayer");
            if (dragLayer != null) StretchFull(dragLayer as RectTransform);

            Transform floatingLayer = canvasRoot.Find("FloatingTextLayer");
            if (floatingLayer != null) StretchFull(floatingLayer as RectTransform);

            // 8. Game Over Panel & Card (aligned to 980px column width)
            Transform gameOverPanel = canvasRoot.Find("GameOverPanel");
            if (gameOverPanel != null)
            {
                var dim = gameOverPanel.GetComponent<UnityEngine.UI.Image>();
                if (dim != null)
                {
                    dim.color = CyberThemePalette.ModalBackdropDim;
                }

                Transform goCard = gameOverPanel.Find("GameOverCard");
                if (goCard != null)
                {
                    SetAnchoredRect(
                        goCard as RectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -72f), new Vector2(ColumnWidth, 640f));

                    StyleGlassPanel(goCard, CyberThemePalette.ModalCardSurface, new Color(1f, 0.20f, 0.58f, 0.88f), 3.5f);
                    SetTmpText(goCard.Find("GameOverTitle"), CyberStrings.GameOverTitle);
                    StyleGradientText(goCard.Find("GameOverTitle"), CyberThemePalette.GameOverGradient, 5f, 62f, TextAlignmentOptions.Center);
                    StyleGradientText(goCard.Find("FinalScoreText"), CyberThemePalette.ScoreGradient, 2f, 84f, TextAlignmentOptions.Center);
                    StyleGradientText(goCard.Find("GameOverBestText"), CyberThemePalette.BestGradient, 2f, 34f, TextAlignmentOptions.Center);

                    Transform newBestObj = goCard.Find("NewBestBadge");
                    if (newBestObj != null) SetTmpText(newBestObj.Find("NewBestLabel"), CyberStrings.NewBestBadge);

                    StyleInputField(goCard.Find("GameOverNameInput"), CyberThemePalette.NeonCyan);
                    SetInputPlaceholder(goCard.Find("GameOverNameInput"), CyberStrings.LobbyNamePlaceholder);

                    Transform submitBtn = goCard.Find("SubmitScoreButton");
                    if (submitBtn != null)
                    {
                        SetTmpText(submitBtn.Find("Label"), CyberStrings.SubmitScoreButton);
                        StyleInteractiveButton(
                            submitBtn,
                            CyberThemePalette.SubmitNormal,
                            CyberThemePalette.SubmitHover,
                            CyberThemePalette.SubmitPressed,
                            CyberThemePalette.RotateDisabled,
                            new Color(0.6f, 0.98f, 1f, 0.9f),
                            null,
                            Color.white);
                    }

                    EnsureGameOverLobbyButton(goCard);

                    Transform playAgainBtn = goCard.Find("PlayAgainButton");
                    if (playAgainBtn != null)
                    {
                        SetAnchoredRect(
                            playAgainBtn as RectTransform,
                            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                            new Vector2(138f, 44f), new Vector2(436f, 96f));

                        SetTmpText(playAgainBtn.Find("Label"), CyberStrings.PlayAgainButton);
                        StyleInteractiveButton(
                            playAgainBtn,
                            CyberThemePalette.PlayAgainNormal,
                            CyberThemePalette.PlayAgainHover,
                            CyberThemePalette.PlayAgainPressed,
                            CyberThemePalette.RotateDisabled,
                            new Color(0.75f, 1f, 0.82f, 0.95f),
                            null,
                            CyberThemePalette.TextDarkOnBright);
                    }
                }
            }

            // 9. Online Top 10 Leaderboard Panel (aligned to 980px column width + Vietnamese labels)
            Transform lbPanel = canvasRoot.Find("LeaderboardPanel");
            if (lbPanel != null)
            {
                SetAnchoredRect(
                    lbPanel as RectTransform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 56f), new Vector2(ColumnWidth, 1090f));

                StyleGlassPanel(lbPanel, CyberThemePalette.LeaderboardSurface, new Color(0f, 0.96f, 1f, 0.85f), 3.5f);
                SetTmpText(lbPanel.Find("LeaderboardTitle"), CyberStrings.LeaderboardTitle);
                StyleGradientText(lbPanel.Find("LeaderboardTitle"), CyberThemePalette.TitleGradient, 2f, 38f, TextAlignmentOptions.MidlineLeft);
                StyleInputField(lbPanel.Find("HudNameInput"), CyberThemePalette.NeonCyan);
                SetInputPlaceholder(lbPanel.Find("HudNameInput"), CyberStrings.LobbyNamePlaceholder);
                SetTmpText(lbPanel.Find("EmptyText"), CyberStrings.EmptyLeaderboardText);

                Transform refreshBtn = lbPanel.Find("RefreshButton");
                if (refreshBtn != null)
                {
                    SetTmpText(refreshBtn.Find("Label"), CyberStrings.RefreshButton);
                    StyleInteractiveButton(
                        refreshBtn,
                        CyberThemePalette.Top10Normal,
                        CyberThemePalette.Top10Hover,
                        CyberThemePalette.Top10Pressed,
                        CyberThemePalette.RotateDisabled,
                        new Color(0f, 0.96f, 1f, 0.78f),
                        null,
                        Color.white);
                }

                Transform closeBtn = lbPanel.Find("CloseButton");
                if (closeBtn != null)
                {
                    StyleInteractiveButton(
                        closeBtn,
                        CyberThemePalette.RerollNormal,
                        CyberThemePalette.RerollHover,
                        CyberThemePalette.RerollPressed,
                        CyberThemePalette.RerollDisabled,
                        new Color(1f, 0.35f, 0.65f, 0.88f),
                        null,
                        Color.white);
                }

                Transform saveNameBtn = lbPanel.Find("SaveNameButton");
                if (saveNameBtn != null)
                {
                    SetTmpText(saveNameBtn.Find("Label"), CyberStrings.SaveNameLongButton);
                    StyleInteractiveButton(
                        saveNameBtn,
                        CyberThemePalette.RotateNormal,
                        CyberThemePalette.RotateHover,
                        CyberThemePalette.RotatePressed,
                        CyberThemePalette.RotateDisabled,
                        new Color(0f, 0.96f, 1f, 0.88f),
                        null,
                        CyberThemePalette.NeonCyan);
                }
            }

            // 10. Apply Vietnamese Dynamic SDF Font across the entire Canvas!
            CyberVietnameseFontProvider.ApplyToHierarchy(canvasRoot);
        }

        private static void EnsureTopHudSoundButton(Transform topHud)
        {
            Transform existing = topHud.Find("SoundButton");
            GameObject btnObj;
            if (existing != null)
            {
                btnObj = existing.gameObject;
            }
            else
            {
                btnObj = new GameObject("SoundButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                btnObj.transform.SetParent(topHud, false);
                var btn = btnObj.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = btnObj.GetComponent<UnityEngine.UI.Image>();
            }

            SetAnchoredRect(
                btnObj.GetComponent<RectTransform>(),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -10f), new Vector2(58f, 46f));

            StyleInteractiveButton(
                btnObj.transform,
                CyberThemePalette.Top10Normal,
                CyberThemePalette.Top10Hover,
                CyberThemePalette.Top10Pressed,
                CyberThemePalette.RotateDisabled,
                new Color(0f, 0.96f, 1f, 0.75f),
                _iconSoundOnSprite,
                CyberThemePalette.NeonCyan,
                iconSize: 30f,
                iconLeftOffset: 14f);
        }

        private static void EnsureComboEnergyBar(Transform comboBadge)
        {
            Transform existingBg = comboBadge.Find("ComboGaugeBg");
            RectTransform bgRect;
            if (existingBg != null)
            {
                bgRect = existingBg as RectTransform;
            }
            else
            {
                var bgObj = new GameObject("ComboGaugeBg", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                bgObj.transform.SetParent(comboBadge, false);
                bgRect = bgObj.GetComponent<RectTransform>();
                var bgImg = bgObj.GetComponent<UnityEngine.UI.Image>();
                bgImg.sprite = _panelFrameSprite;
                bgImg.type = UnityEngine.UI.Image.Type.Sliced;
                bgImg.color = new Color(0.06f, 0.04f, 0.14f, 0.85f);
                bgImg.raycastTarget = false;

                var fillObj = new GameObject("ComboGaugeFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                fillObj.transform.SetParent(bgRect, false);
                StretchFull(fillObj.GetComponent<RectTransform>());
                var fillImg = fillObj.GetComponent<UnityEngine.UI.Image>();
                // Must have a non-null sprite so Image.Type.Filled renders cleanly (game-feel.md).
                fillImg.sprite = _panelFrameSprite;
                fillImg.type = UnityEngine.UI.Image.Type.Filled;
                fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fillImg.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
                fillImg.fillAmount = 1f;
                fillImg.color = CyberThemePalette.NeonGold;
                fillImg.raycastTarget = false;
            }

            if (bgRect != null)
            {
                SetAnchoredRect(
                    bgRect,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 6f), new Vector2(280f, 9f));
            }
        }

        private static void EnsureBombSkillButton(Transform skillsBar)
        {
            Transform existing = skillsBar.Find("BombSkillButton");
            GameObject btnObj;
            if (existing != null)
            {
                btnObj = existing.gameObject;
            }
            else
            {
                btnObj = new GameObject("BombSkillButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                btnObj.transform.SetParent(skillsBar, false);
                var btn = btnObj.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = btnObj.GetComponent<UnityEngine.UI.Image>();

                TMP_FontAsset vnFont = CyberVietnameseFontProvider.GetFont();

                var lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(btnObj.transform, false);
                var lblRect = lblObj.GetComponent<RectTransform>();
                StretchFull(lblRect);
                lblRect.offsetMin = new Vector2(66f, 26f);
                var lblTmp = lblObj.GetComponent<TextMeshProUGUI>();
                if (vnFont != null) lblTmp.font = vnFont;
                lblTmp.text = CyberStrings.BombSkillLabel;
                lblTmp.fontStyle = FontStyles.Bold;
                lblTmp.alignment = TextAlignmentOptions.Center;
                lblTmp.color = new Color(1f, 0.85f, 0.45f, 1f);
                lblTmp.raycastTarget = false;

                var costObj = new GameObject("CostText", typeof(RectTransform), typeof(TextMeshProUGUI));
                costObj.transform.SetParent(btnObj.transform, false);
                var costRect = costObj.GetComponent<RectTransform>();
                costRect.anchorMin = new Vector2(0f, 0f);
                costRect.anchorMax = new Vector2(1f, 0.42f);
                costRect.offsetMin = new Vector2(66f, 0f);
                costRect.offsetMax = Vector2.zero;
                var costTmp = costObj.GetComponent<TextMeshProUGUI>();
                if (vnFont != null) costTmp.font = vnFont;
                costTmp.text = "250 Đ";
                costTmp.fontStyle = FontStyles.Bold;
                costTmp.alignment = TextAlignmentOptions.Center;
                costTmp.color = CyberThemePalette.NeonGold;
                costTmp.raycastTarget = false;
            }

            SetAnchoredRect(
                btnObj.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(333f, 0f), new Vector2(314f, 124f));

            StyleInteractiveButton(
                btnObj.transform,
                CyberThemePalette.Hex("#8A2E06"),
                CyberThemePalette.Hex("#C4440C"),
                CyberThemePalette.Hex("#631E03"),
                CyberThemePalette.Hex("#2E1D1B", 0.72f),
                new Color(1f, 0.54f, 0.12f, 0.95f),
                _iconBombSprite,
                new Color(1f, 0.76f, 0.25f, 1f),
                iconSize: 42f,
                iconLeftOffset: 20f,
                shiftLabelsRight: 66f,
                mainLabelFontSize: 26f,
                costLabelFontSize: 22f);
        }

        private static void EnsureTopHudHomeButton(Transform topHud)
        {
            Transform existing = topHud.Find("HomeButton");
            GameObject btnObj;
            if (existing != null)
            {
                btnObj = existing.gameObject;
            }
            else
            {
                btnObj = new GameObject("HomeButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                btnObj.transform.SetParent(topHud, false);
                var btn = btnObj.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = btnObj.GetComponent<UnityEngine.UI.Image>();
            }

            SetAnchoredRect(
                btnObj.GetComponent<RectTransform>(),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 24f), new Vector2(114f, 94f));

            StyleInteractiveButton(
                btnObj.transform,
                CyberThemePalette.RotateNormal,
                CyberThemePalette.RotateHover,
                CyberThemePalette.RotatePressed,
                CyberThemePalette.RotateDisabled,
                new Color(0f, 0.96f, 1f, 0.88f),
                _iconHomeSprite,
                CyberThemePalette.NeonCyan,
                iconSize: 44f,
                iconLeftOffset: 35f);
        }

        private static void EnsureGameOverLobbyButton(Transform goCard)
        {
            Transform existing = goCard.Find("GameOverLobbyButton");
            GameObject btnObj;
            if (existing != null)
            {
                btnObj = existing.gameObject;
                SetTmpText(btnObj.transform.Find("Label"), CyberStrings.ReturnLobbyButton);
            }
            else
            {
                btnObj = new GameObject("GameOverLobbyButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                btnObj.transform.SetParent(goCard, false);
                var btn = btnObj.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = btnObj.GetComponent<UnityEngine.UI.Image>();

                var labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObj.transform.SetParent(btnObj.transform, false);
                StretchFull(labelObj.GetComponent<RectTransform>());
                var tmp = labelObj.GetComponent<TextMeshProUGUI>();
                TMP_FontAsset vnFont = CyberVietnameseFontProvider.GetFont();
                if (vnFont != null) tmp.font = vnFont;
                tmp.text = CyberStrings.ReturnLobbyButton;
                tmp.fontSize = 28f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = CyberThemePalette.NeonCyan;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
            }

            SetAnchoredRect(
                btnObj.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-232f, 44f), new Vector2(268f, 96f));

            StyleInteractiveButton(
                btnObj.transform,
                CyberThemePalette.Top10Normal,
                CyberThemePalette.Top10Hover,
                CyberThemePalette.Top10Pressed,
                CyberThemePalette.RotateDisabled,
                new Color(0f, 0.96f, 1f, 0.88f),
                _iconHomeSprite,
                CyberThemePalette.NeonCyan,
                iconSize: 38f,
                iconLeftOffset: 26f,
                shiftLabelsRight: 52f,
                mainLabelFontSize: 28f);
        }

        private static void EnsureTrayPodBackdrop(Transform slotTransform)
        {
            Transform existing = slotTransform.Find("SlotPodBg");
            UnityEngine.UI.Image podImg;
            RectTransform podRect;

            if (existing != null)
            {
                podRect = existing as RectTransform;
                podImg = existing.GetComponent<UnityEngine.UI.Image>();
            }
            else
            {
                var podObj = new GameObject("SlotPodBg", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                podObj.transform.SetParent(slotTransform, false);
                podObj.transform.SetAsFirstSibling(); // Always behind DraggableBlock!
                podRect = podObj.GetComponent<RectTransform>();
                podImg = podObj.GetComponent<UnityEngine.UI.Image>();
            }

            if (podRect != null)
            {
                StretchFull(podRect);
            }

            if (podImg != null)
            {
                if (_panelFrameSprite != null)
                {
                    podImg.sprite = _panelFrameSprite;
                    podImg.type = UnityEngine.UI.Image.Type.Sliced;
                }

                podImg.color = new Color(0.05f, 0.08f, 0.21f, 0.72f);
                podImg.raycastTarget = false;
            }
        }

        private static void EnsureNeonDivider(Transform parent, string name, float yFromTop, float width, Color color)
        {
            Transform existing = parent.Find(name);
            RectTransform rect;
            UnityEngine.UI.Image img;

            if (existing != null)
            {
                rect = existing as RectTransform;
                img = existing.GetComponent<UnityEngine.UI.Image>();
            }
            else
            {
                var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                obj.transform.SetParent(parent, false);
                rect = obj.GetComponent<RectTransform>();
                img = obj.GetComponent<UnityEngine.UI.Image>();
            }

            if (rect != null)
            {
                SetAnchoredRect(
                    rect,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, yFromTop), new Vector2(width, 2.5f));
            }

            if (img != null)
            {
                img.color = color;
                img.raycastTarget = false;
            }
        }

        private static void StyleGlassPanel(Transform target, Color fillColor, Color neonRimColor, float rimThickness)
        {
            var img = target.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                if (_panelFrameSprite != null)
                {
                    img.sprite = _panelFrameSprite;
                    img.type = UnityEngine.UI.Image.Type.Sliced;
                }

                img.color = fillColor;
            }

            var outline = target.GetComponent<UnityEngine.UI.Outline>();
            if (outline == null)
            {
                outline = target.gameObject.AddComponent<UnityEngine.UI.Outline>();
            }

            outline.effectColor = neonRimColor;
            outline.effectDistance = new Vector2(rimThickness, -rimThickness);
            outline.useGraphicAlpha = true;

            var shadow = target.GetComponent<UnityEngine.UI.Shadow>();
            if (shadow == null || shadow == outline)
            {
                shadow = target.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            }

            shadow.effectColor = new Color(0f, 0f, 0.06f, 0.55f);
            shadow.effectDistance = new Vector2(0f, -8f);
        }

        private static void StyleInteractiveButton(
            Transform btnTransform,
            Color normal,
            Color hover,
            Color pressed,
            Color disabled,
            Color rimColor,
            Sprite iconSprite,
            Color iconColor,
            float iconSize = 36f,
            float iconLeftOffset = 24f,
            float shiftLabelsRight = 0f,
            float mainLabelFontSize = 0f,
            float costLabelFontSize = 0f)
        {
            var img = btnTransform.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                if (_panelFrameSprite != null)
                {
                    img.sprite = _panelFrameSprite;
                    img.type = UnityEngine.UI.Image.Type.Sliced;
                }

                img.color = Color.white;
            }

            var btn = btnTransform.GetComponent<UnityEngine.UI.Button>();
            if (btn != null)
            {
                btn.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                btn.colors = CyberThemePalette.CreateButtonColorBlock(normal, hover, pressed, disabled);
            }

            var outline = btnTransform.GetComponent<UnityEngine.UI.Outline>();
            if (outline == null)
            {
                outline = btnTransform.gameObject.AddComponent<UnityEngine.UI.Outline>();
            }

            outline.effectColor = rimColor;
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            Transform mainLabel = btnTransform.Find("Label");
            if (mainLabel != null && mainLabelFontSize > 0f)
            {
                var tmp = mainLabel.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.fontSize = mainLabelFontSize;
                    AddTextShadow(tmp, new Color(0.02f, 0.04f, 0.12f, 0.85f));
                }
            }

            Transform costLabel = btnTransform.Find("CostText");
            if (costLabel != null && costLabelFontSize > 0f)
            {
                var tmp = costLabel.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.fontSize = costLabelFontSize;
                    AddTextShadow(tmp, new Color(0.02f, 0.04f, 0.12f, 0.85f));
                }
            }

            if (iconSprite != null)
            {
                Transform existingIcon = btnTransform.Find("NeonIcon");
                RectTransform iconRect;
                UnityEngine.UI.Image iconImg;

                if (existingIcon != null)
                {
                    iconRect = existingIcon as RectTransform;
                    iconImg = existingIcon.GetComponent<UnityEngine.UI.Image>();
                }
                else
                {
                    var iconObj = new GameObject("NeonIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    iconObj.transform.SetParent(btnTransform, false);
                    iconRect = iconObj.GetComponent<RectTransform>();
                    iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
                }

                if (iconRect != null)
                {
                    iconRect.anchorMin = new Vector2(0f, 0.5f);
                    iconRect.anchorMax = new Vector2(0f, 0.5f);
                    iconRect.pivot = new Vector2(0f, 0.5f);
                    iconRect.anchoredPosition = new Vector2(iconLeftOffset, 0f);
                    iconRect.sizeDelta = new Vector2(iconSize, iconSize);
                }

                if (iconImg != null)
                {
                    iconImg.sprite = iconSprite;
                    iconImg.preserveAspect = true;
                    iconImg.color = iconColor;
                    iconImg.raycastTarget = false;
                }

                if (shiftLabelsRight > 0f)
                {
                    SetLabelLeftMargin(mainLabel, shiftLabelsRight);
                    SetLabelLeftMargin(costLabel, shiftLabelsRight);
                }
            }
        }

        private static void SetLabelLeftMargin(Transform labelTransform, float leftMargin)
        {
            if (labelTransform == null)
            {
                return;
            }

            var rt = labelTransform as RectTransform;
            if (rt != null)
            {
                Vector2 offsetMin = rt.offsetMin;
                offsetMin.x = leftMargin;
                rt.offsetMin = offsetMin;
            }
        }

        private static void StyleInputField(Transform inputTransform, Color rimColor)
        {
            if (inputTransform == null)
            {
                return;
            }

            StyleGlassPanel(inputTransform, CyberThemePalette.InputSurface, new Color(rimColor.r, rimColor.g, rimColor.b, 0.60f), 2f);
        }

        private static void StyleGradientText(
            Transform textTransform,
            VertexGradient gradient,
            float charSpacing,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            if (textTransform == null)
            {
                return;
            }

            var tmp = textTransform.GetComponent<TMP_Text>();
            if (tmp == null)
            {
                return;
            }

            tmp.color = Color.white;
            tmp.enableVertexGradient = true;
            tmp.colorGradient = gradient;
            tmp.characterSpacing = charSpacing;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            AddTextShadow(tmp, new Color(0.02f, 0.04f, 0.12f, 0.9f));
        }

        private static void AddTextShadow(TMP_Text tmp, Color shadowColor)
        {
            var shadow = tmp.GetComponent<UnityEngine.UI.Shadow>();
            if (shadow == null)
            {
                shadow = tmp.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            }

            shadow.effectColor = shadowColor;
            shadow.effectDistance = new Vector2(2f, -3f);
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

        private static void SetNormalizedRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
        {
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        private static void SetTmpText(Transform t, string value)
        {
            if (t == null) return;
            var tmp = t.GetComponent<TMP_Text>();
            if (tmp != null) tmp.text = value;
        }

        private static void SetInputPlaceholder(Transform inputTransform, string placeholderText)
        {
            if (inputTransform == null) return;
            var input = inputTransform.GetComponent<TMP_InputField>();
            if (input != null && input.placeholder is TMP_Text ph)
            {
                ph.text = placeholderText;
            }
        }

        private static void EnsureSpritesLoaded()
        {
            if (_backdropSprite == null) _backdropSprite = Resources.Load<Sprite>("CyberArt/CyberBackdrop");
            if (_panelFrameSprite == null) _panelFrameSprite = Resources.Load<Sprite>("CyberArt/CyberPanelFrame");
            if (_glossyTileSprite == null) _glossyTileSprite = Resources.Load<Sprite>("CyberArt/CyberTile");
            if (_emptyCellSprite == null) _emptyCellSprite = Resources.Load<Sprite>("CyberArt/CyberEmptyCell");
            if (_iconRotateSprite == null) _iconRotateSprite = Resources.Load<Sprite>("CyberArt/Icon_Rotate");
            if (_iconRerollSprite == null) _iconRerollSprite = Resources.Load<Sprite>("CyberArt/Icon_Reroll");
            if (_iconTrophySprite == null) _iconTrophySprite = Resources.Load<Sprite>("CyberArt/Icon_Trophy");
            if (_iconHomeSprite == null) _iconHomeSprite = Resources.Load<Sprite>("CyberArt/Icon_Home");
            if (_iconBombSprite == null) _iconBombSprite = Resources.Load<Sprite>("CyberArt/Icon_Bomb");
            if (_iconSoundOnSprite == null) _iconSoundOnSprite = Resources.Load<Sprite>("CyberArt/Icon_SoundOn");
            if (_iconSoundOffSprite == null) _iconSoundOffSprite = Resources.Load<Sprite>("CyberArt/Icon_SoundOff");
        }
    }
}
