#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using CyberBlockBlast.Audio;
using CyberBlockBlast.Core;
using CyberBlockBlast.Gameplay;
using CyberBlockBlast.ScriptableObjects;
using CyberBlockBlast.Services;
using CyberBlockBlast.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace CyberBlockBlast.Editor
{
    /// <summary>
    /// Unity 6 Editor utility providing one-click generation of the 8 sample <see cref="BlockShapeData"/> assets,
    /// procedural 9-sliced Cyber Neon tile sprite, full 8x8 Canvas UI scene assembly, and UGS define toggle.
    /// </summary>
    public static class CyberBlockBlastSetupEditor
    {
        private const string ShapesFolder = "Assets/_Project/ScriptableObjects/Shapes";
        private const string ArtFolder = "Assets/_Project/Art";
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string TileSpritePath = ArtFolder + "/CyberTile.png";
        private const string MainScenePath = ScenesFolder + "/MainGame.unity";
        private const string UgsDefineSymbol = "UGS_LEADERBOARDS";

        private readonly struct SampleShapeSpec
        {
            public readonly string AssetFileName;
            public readonly string DisplayName;
            public readonly Vector2Int[] Cells;
            public readonly Color Color;
            public readonly int Weight;
            public readonly bool CanRotate;

            public SampleShapeSpec(
                string assetFileName,
                string displayName,
                Vector2Int[] cells,
                string hexColor,
                int weight,
                bool canRotate)
            {
                AssetFileName = assetFileName;
                DisplayName = displayName;
                Cells = cells;
                ColorUtility.TryParseHtmlString(hexColor, out Color);
                Weight = weight;
                CanRotate = canRotate;
            }
        }

        private static readonly SampleShapeSpec[] SampleSpecs =
        {
            new SampleShapeSpec(
                "Shape_01_Single1x1", "Single 1x1",
                new[] { new Vector2Int(0, 0) },
                "#00F5FF", 12, false),

            new SampleShapeSpec(
                "Shape_02_BarH1x3", "Horizontal Bar 1x3",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) },
                "#FF2A85", 14, true),

            new SampleShapeSpec(
                "Shape_03_BarV1x4", "Vertical Bar 1x4",
                new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(0, 3) },
                "#2BFF6E", 10, true),

            new SampleShapeSpec(
                "Shape_04_CornerL3x2", "Corner L 3x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(1, 0) },
                "#FF7A00", 12, true),

            new SampleShapeSpec(
                "Shape_05_Square2x2", "Square 2x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },
                "#FFD60A", 14, false),

            new SampleShapeSpec(
                "Shape_06_Square3x3", "Block 3x3",
                new[]
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0),
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1),
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2)
                },
                "#B54CFF", 6, false),

            new SampleShapeSpec(
                "Shape_07_TShape3x2", "T-Shape 3x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(1, 1) },
                "#2D8CFF", 11, true),

            new SampleShapeSpec(
                "Shape_08_CornerSmall2x2", "Small Corner 2x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) },
                "#FF3B5C", 13, true),

            new SampleShapeSpec(
                "Shape_09_BarH1x2", "Domino 1x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) },
                "#00FFC6", 14, true),

            new SampleShapeSpec(
                "Shape_10_BarH1x5", "Long Bar 1x5",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0), new Vector2Int(4, 0) },
                "#00D4FF", 7, true),

            new SampleShapeSpec(
                "Shape_11_BigL3x3", "Big Corner L 3x3",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1), new Vector2Int(0, 2) },
                "#FFA600", 8, true),

            new SampleShapeSpec(
                "Shape_12_ZShape3x2", "Z-Shape 3x2",
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 0), new Vector2Int(2, 0) },
                "#FF477E", 10, true),

            new SampleShapeSpec(
                "Shape_13_SShape3x2", "S-Shape 3x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(2, 1) },
                "#A3FF12", 10, true),

            new SampleShapeSpec(
                "Shape_14_Rect2x3", "Rect 2x3",
                new[]
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0),
                    new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1)
                },
                "#8B5CF6", 7, true),

            new SampleShapeSpec(
                "Shape_15_Diag2x2", "Diagonal 2x2",
                new[] { new Vector2Int(0, 0), new Vector2Int(1, 1) },
                "#38BDF8", 11, true)
        };

        [MenuItem("Cyber Block Blast/1. Generate 15 Sample BlockShapeData Assets", priority = 1)]
        public static List<BlockShapeData> GenerateSampleShapeAssets()
        {
            EnsureFolderPath(ShapesFolder);

            var assets = new List<BlockShapeData>(SampleSpecs.Length);
            foreach (SampleShapeSpec spec in SampleSpecs)
            {
                string assetPath = $"{ShapesFolder}/{spec.AssetFileName}.asset";
                BlockShapeData asset = AssetDatabase.LoadAssetAtPath<BlockShapeData>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<BlockShapeData>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                asset.Configure(spec.DisplayName, spec.Cells, spec.Color, spec.Weight, spec.CanRotate);
                EditorUtility.SetDirty(asset);
                assets.Add(asset);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[CyberBlockBlast] Generated/verified {assets.Count} BlockShapeData assets in {ShapesFolder}.");
            return assets;
        }

        [MenuItem("Cyber Block Blast/2. Quick Setup 8x8 Scene & UI", priority = 2)]
        public static void QuickSetupScene()
        {
            BuildSceneInternal(isBatch: false);
        }

        /// <summary>
        /// Batch-mode / one-step bootstrapper: imports TMP Essentials, generates the CyberTile 9-slice sprite,
        /// generates 8 BlockShapeData assets, builds and saves Assets/_Project/Scenes/MainGame.unity,
        /// registers it in Build Settings, and runs core logic sanity checks.
        /// </summary>
        public static void BatchSetupAndSaveMainScene()
        {
            EnsureTmpEssentialsImported();
            EnsureFolderPath(ScenesFolder);

            Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Create 2D Main Camera with dark Cyber Navy clear color.
            var camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camObj.tag = "MainCamera";
            camObj.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camObj.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HexColor("#070B16");

            BuildSceneInternal(isBatch: true);

            bool saved = EditorSceneManager.SaveScene(newScene, MainScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {MainScenePath}");
            }

            // Make MainGame.unity Scene 0 in Build Settings.
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            VerifyCoreLogicAndScene();

            Debug.Log($"[CyberBlockBlast VERIFY OK] Saved and verified {MainScenePath}.");
        }

        private static void BuildSceneInternal(bool isBatch)
        {
            EnsureTmpEssentialsImported();
            Sprite tileSprite = EnsureCyberTileSprite();
            List<BlockShapeData> shapes = GenerateSampleShapeAssets();

            // Prevent duplicate root setup.
            GameObject existingRoot = GameObject.Find("CyberBlockBlast_Root");
            if (existingRoot != null)
            {
                if (!isBatch)
                {
                    bool replace = EditorUtility.DisplayDialog(
                        "Cyber Block Blast Quick Setup",
                        "A 'CyberBlockBlast_Root' hierarchy already exists in this scene. Replace it?",
                        "Replace",
                        "Cancel");

                    if (!replace)
                    {
                        return;
                    }
                }

                Undo.DestroyObjectImmediate(existingRoot);
            }

            EnsureEventSystem();

            // 1. Create Systems Root (decoupled from Canvas UI).
            var root = new GameObject("CyberBlockBlast_Root");
            Undo.RegisterCreatedObjectUndo(root, "Create Cyber Block Blast 8x8");

            var systemsObj = new GameObject("Systems");
            systemsObj.transform.SetParent(root.transform, false);

            var gridManager = systemsObj.AddComponent<GridManager>();
            var leaderboardManager = systemsObj.AddComponent<OnlineLeaderboardManager>();
            systemsObj.AddComponent<CyberAudioManager>();
            var gameController = systemsObj.AddComponent<GameController>();

            // 2. Create 1080x1920 Portrait uGUI Canvas.
            var canvasObj = new GameObject(
                "CyberCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster));
            canvasObj.transform.SetParent(root.transform, false);

            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            var scaler = canvasObj.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var hudManager = canvasObj.AddComponent<PuzzleHUDManager>();
            canvasObj.AddComponent<CyberBoardVfxController>();

            // Full-screen Cyber Navy backdrop.
            var bgPanel = CreatePanel(canvasObj.transform, "Backdrop", HexColor("#070B16"), raycastTarget: false);
            StretchFull(bgPanel);

            // 3. Top HUD Bar (Score, Best, Combo, Leaderboard button — centered 980px column).
            var topBar = CreatePanel(canvasObj.transform, "TopHUD", HexColor("#141F48", 0.90f), raycastTarget: false);
            SetAnchoredRect(topBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(980f, 216f));

            CreateLabel(topBar, "TitleText", "CYBER BLOCK BLAST 8x8", 26f, HexColor("#00F0FF"), TextAlignmentOptions.Top,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(0f, 38f));

            CreateLabel(topBar, "ScoreCaption", "SCORE", 22f, HexColor("#8FA3C7"), TextAlignmentOptions.Center,
                new Vector2(0f, 0.5f), new Vector2(0.35f, 0.8f), Vector2.zero, Vector2.zero);
            TMP_Text scoreText = CreateLabel(topBar, "CurrentScoreText", "0", 52f, Color.white, TextAlignmentOptions.Center,
                new Vector2(0f, 0.08f), new Vector2(0.35f, 0.55f), Vector2.zero, Vector2.zero);

            CreateLabel(topBar, "BestCaption", "BEST", 22f, HexColor("#FFE600"), TextAlignmentOptions.Center,
                new Vector2(0.35f, 0.5f), new Vector2(0.68f, 0.8f), Vector2.zero, Vector2.zero);
            TMP_Text bestText = CreateLabel(topBar, "BestScoreText", "0", 46f, HexColor("#FFE600"), TextAlignmentOptions.Center,
                new Vector2(0.35f, 0.08f), new Vector2(0.68f, 0.55f), Vector2.zero, Vector2.zero);

            var openLbBtn = CreateButton(topBar, "OpenLeaderboardButton", "TOP 10", HexColor("#1A294B"), Color.white, 26f, out _);
            SetAnchoredRect(openLbBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, -12f), new Vector2(210f, 84f));

            // Combo badge floating below Top HUD.
            var comboRoot = CreatePanel(canvasObj.transform, "ComboBadge", HexColor("#FF2E93", 0.92f), raycastTarget: false);
            SetAnchoredRect(comboRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(290f, 56f));
            TMP_Text comboText = CreateLabel(comboRoot, "ComboText", "COMBO x2", 30f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            comboRoot.gameObject.SetActive(false);

            // 4. 8x8 Board Frame + GridBoardView (980x980 centered column, 110px square cells).
            var boardFrame = CreatePanel(canvasObj.transform, "BoardFrame_8x8", HexColor("#101A3B"), raycastTarget: false);
            SetAnchoredRect(boardFrame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 168f), new Vector2(980f, 980f));

            var cellsContainer = new GameObject("CellsContainer", typeof(RectTransform)).GetComponent<RectTransform>();
            cellsContainer.SetParent(boardFrame, false);
            cellsContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cellsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cellsContainer.pivot = new Vector2(0.5f, 0.5f);
            cellsContainer.anchoredPosition = Vector2.zero;
            cellsContainer.sizeDelta = new Vector2(936f, 936f);

            var boardView = boardFrame.gameObject.AddComponent<GridBoardView>();
            boardView.Configure(gridManager, cellsContainer, newCellSize: 110f, newCellSpacing: 8f, prefab: null, customCellSprite: tileSprite);

            ApplySlicedSprite(boardFrame, tileSprite);
            ApplySlicedSprite(topBar, tileSprite);
            ApplySlicedSprite(comboRoot, tileSprite);

            // 5. Hybrid Casual Skills Bar (Rotate 90° & New Tray).
            var skillsBar = new GameObject("SkillsBar", typeof(RectTransform)).GetComponent<RectTransform>();
            skillsBar.SetParent(canvasObj.transform, false);
            SetAnchoredRect(skillsBar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -395f), new Vector2(880f, 108f));

            var rotateBtn = CreateButton(skillsBar, "RotateSkillButton", "ROTATE 90°", HexColor("#0E3A53"), HexColor("#00F0FF"), 28f, out TMP_Text rotateLabel, tileSprite);
            SetAnchoredRect(rotateBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(410f, 96f));
            rotateLabel.rectTransform.offsetMin = new Vector2(0f, 26f);
            TMP_Text rotateCostText = CreateLabel(rotateBtn.transform, "CostText", "100 PTS", 22f, HexColor("#FFE600"), TextAlignmentOptions.Center,
                new Vector2(0f, 0f), new Vector2(1f, 0.42f), Vector2.zero, Vector2.zero);

            var rerollBtn = CreateButton(skillsBar, "RerollSkillButton", "NEW TRAY", HexColor("#4A143A"), HexColor("#FF2E93"), 28f, out TMP_Text rerollLabel, tileSprite);
            SetAnchoredRect(rerollBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(410f, 96f));
            rerollLabel.rectTransform.offsetMin = new Vector2(0f, 26f);
            TMP_Text rerollCostText = CreateLabel(rerollBtn.transform, "CostText", "150 PTS", 22f, HexColor("#FFE600"), TextAlignmentOptions.Center,
                new Vector2(0f, 0f), new Vector2(1f, 0.42f), Vector2.zero, Vector2.zero);

            // 6. Bottom Tray (3 Reusable Slots + TrayManager).
            var trayPanel = CreatePanel(canvasObj.transform, "BottomTray", HexColor("#0D1528", 0.94f), raycastTarget: false);
            ApplySlicedSprite(trayPanel, tileSprite);
            SetAnchoredRect(trayPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(960f, 340f));
            var trayManager = trayPanel.gameObject.AddComponent<TrayManager>();

            // 7. Drag Layer & Floating Combo Layer (Full-screen overlays above Tray & Board).
            var dragLayer = new GameObject("DragLayer", typeof(RectTransform)).GetComponent<RectTransform>();
            dragLayer.SetParent(canvasObj.transform, false);
            StretchFull(dragLayer);

            var floatingLayer = new GameObject("FloatingTextLayer", typeof(RectTransform)).GetComponent<RectTransform>();
            floatingLayer.SetParent(canvasObj.transform, false);
            StretchFull(floatingLayer);

            var traySlots = new DraggableBlock[TrayManager.TraySize];
            float[] slotOffsetX = { -300f, 0f, 300f };

            for (int i = 0; i < TrayManager.TraySize; i++)
            {
                var slotHolder = new GameObject($"TraySlot_{i}", typeof(RectTransform)).GetComponent<RectTransform>();
                slotHolder.SetParent(trayPanel, false);
                SetAnchoredRect(slotHolder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(slotOffsetX[i], 0f), new Vector2(280f, 280f));

                var blockObj = new GameObject(
                    $"DraggableBlock_{i}",
                    typeof(RectTransform),
                    typeof(CanvasGroup),
                    typeof(UnityEngine.UI.Image),
                    typeof(DraggableBlock));
                blockObj.transform.SetParent(slotHolder, false);
                var blockRect = blockObj.GetComponent<RectTransform>();
                blockRect.anchorMin = new Vector2(0.5f, 0.5f);
                blockRect.anchorMax = new Vector2(0.5f, 0.5f);
                blockRect.pivot = new Vector2(0.5f, 0.5f);
                blockRect.sizeDelta = new Vector2(260f, 260f);
                blockRect.anchoredPosition = Vector2.zero;

                var hitImg = blockObj.GetComponent<UnityEngine.UI.Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0f);
                hitImg.raycastTarget = true;

                var draggable = blockObj.GetComponent<DraggableBlock>();
                draggable.ConfigureCellSprite(tileSprite);
                traySlots[i] = draggable;
            }

            trayManager.Configure(gridManager, boardView, dragLayer, traySlots, shapes);

            // 8. Game Over Panel (Top half overlay so Top 10 Leaderboard displays cleanly underneath).
            var gameOverDim = CreatePanel(canvasObj.transform, "GameOverPanel", HexColor("#040710", 0.82f), raycastTarget: true);
            StretchFull(gameOverDim);

            var goCard = CreatePanel(gameOverDim, "GameOverCard", HexColor("#121C36"), raycastTarget: false);
            ApplySlicedSprite(goCard, tileSprite);
            SetAnchoredRect(goCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(920f, 620f));

            CreateLabel(goCard, "GameOverTitle", "GAME OVER", 58f, HexColor("#FF2E93"), TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -54f), new Vector2(0f, 70f));

            TMP_Text finalScoreText = CreateLabel(goCard, "FinalScoreText", "0", 78f, Color.white, TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -155f), new Vector2(0f, 92f));

            TMP_Text goBestText = CreateLabel(goCard, "GameOverBestText", "BEST: 0", 30f, HexColor("#FFE600"), TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -225f), new Vector2(0f, 44f));

            var newBestObj = CreatePanel(goCard, "NewBestBadge", HexColor("#FFE600"), raycastTarget: false);
            SetAnchoredRect(newBestObj, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -276f), new Vector2(240f, 44f));
            CreateLabel(newBestObj, "NewBestLabel", "NEW BEST!", 24f, HexColor("#080C18"), TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            newBestObj.gameObject.SetActive(false);

            TMP_InputField goNameInput = CreateTmpInputField(goCard, "GameOverNameInput", "Enter pilot name...", new Vector2(-120f, -365f), new Vector2(540f, 74f));
            var submitScoreBtn = CreateButton(goCard, "SubmitScoreButton", "SUBMIT", HexColor("#00A8B5"), Color.white, 26f, out _);
            SetAnchoredRect(submitScoreBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(280f, -365f), new Vector2(210f, 74f));

            var playAgainBtn = CreateButton(goCard, "PlayAgainButton", "PLAY AGAIN", HexColor("#39FF14"), HexColor("#070B16"), 34f, out _);
            SetAnchoredRect(playAgainBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(440f, 96f));
            gameOverDim.gameObject.SetActive(false);

            // 9. Online Top 10 Leaderboard Panel (Lower half card, non-overlapping with Game Over card).
            var lbPanel = CreatePanel(canvasObj.transform, "LeaderboardPanel", HexColor("#0E172E", 0.98f), raycastTarget: true);
            ApplySlicedSprite(lbPanel, tileSprite);
            SetAnchoredRect(lbPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(920f, 1080f));

            CreateLabel(lbPanel, "LeaderboardTitle", "ONLINE TOP 10", 40f, HexColor("#00F0FF"), TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(18f, -48f), new Vector2(-36f, 54f));

            var refreshLbBtn = CreateButton(lbPanel, "RefreshButton", "SYNC", HexColor("#1D355E"), Color.white, 22f, out _);
            SetAnchoredRect(refreshLbBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, -20f), new Vector2(120f, 54f));

            var closeLbBtn = CreateButton(lbPanel, "CloseButton", "X", HexColor("#4A1934"), Color.white, 26f, out _);
            SetAnchoredRect(closeLbBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(100f, 54f));

            TMP_Text lbStatusTxt = CreateLabel(lbPanel, "StatusText", "Ready", 22f, HexColor("#8FA3C7"), TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -98f), new Vector2(-72f, 34f));

            TMP_InputField hudNameInput = CreateTmpInputField(lbPanel, "HudNameInput", "Your name...", new Vector2(-120f, -132f), new Vector2(540f, 64f));
            var saveNameBtn = CreateButton(lbPanel, "SaveNameButton", "SAVE NAME", HexColor("#0E4A66"), HexColor("#00F0FF"), 22f, out _);
            SetAnchoredRect(saveNameBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(280f, -132f), new Vector2(210f, 64f));

            var rowsContainer = new GameObject(
                "RowsContainer",
                typeof(RectTransform),
                typeof(UnityEngine.UI.VerticalLayoutGroup)).GetComponent<RectTransform>();
            rowsContainer.SetParent(lbPanel, false);
            rowsContainer.anchorMin = new Vector2(0f, 0f);
            rowsContainer.anchorMax = new Vector2(1f, 1f);
            rowsContainer.offsetMin = new Vector2(28f, 28f);
            rowsContainer.offsetMax = new Vector2(-28f, -210f);

            var vlg = rowsContainer.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            TMP_Text emptyLbText = CreateLabel(lbPanel, "EmptyText", "No scores recorded yet. Finish a run to post #1!", 26f, HexColor("#8FA3C7"), TextAlignmentOptions.Center,
                new Vector2(0.08f, 0.25f), new Vector2(0.92f, 0.55f), Vector2.zero, Vector2.zero);

            lbPanel.gameObject.SetActive(false);

            // 10. Wire PuzzleHUDManager and GameController cleanly.
            hudManager.ConfigureReferences(
                scoreTxt: scoreText,
                bestTxt: bestText,
                comboTxt: comboText,
                comboRoot: comboRoot.gameObject,
                rotateBtn: rotateBtn,
                rotateCostTxt: rotateCostText,
                rerollBtn: rerollBtn,
                rerollCostTxt: rerollCostText,
                floatingLayer: floatingLayer,
                lbPanel: lbPanel.gameObject,
                openLbBtn: openLbBtn,
                closeLbBtn: closeLbBtn,
                refreshLbBtn: refreshLbBtn,
                lbRowsContainer: rowsContainer,
                lbStatusTxt: lbStatusTxt,
                emptyLbTxt: emptyLbText,
                hudNameInput: hudNameInput,
                saveNameBtn: saveNameBtn,
                goPanel: gameOverDim.gameObject,
                finalScoreTxt: finalScoreText,
                goBestScoreTxt: goBestText,
                newBestObj: newBestObj.gameObject,
                goNameInput: goNameInput,
                submitBtn: submitScoreBtn,
                restartBtn: playAgainBtn);

            gameController.Configure(gridManager, boardView, trayManager, hudManager, leaderboardManager);
            CyberNeonSkinApplier.ApplyToSceneCanvas(canvasObj.transform);

            EditorUtility.SetDirty(gridManager);
            EditorUtility.SetDirty(boardView);
            EditorUtility.SetDirty(trayManager);
            EditorUtility.SetDirty(hudManager);
            EditorUtility.SetDirty(leaderboardManager);
            EditorUtility.SetDirty(gameController);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            Selection.activeGameObject = root;
            Debug.Log("[CyberBlockBlast] 8x8 Scene & Cyber Neon UI setup complete! Press Play to test immediately.");
        }

        [MenuItem("Cyber Block Blast/4. Apply Vivid Cyber Neon Theme to Open Scene", priority = 3)]
        public static void ApplyVividNeonThemeToOpenScene()
        {
            var hud = UnityEngine.Object.FindAnyObjectByType<PuzzleHUDManager>();
            if (hud == null)
            {
                Debug.LogWarning("[CyberBlockBlast] No PuzzleHUDManager found in active scene. Run Quick Setup first.");
                return;
            }

            AssetDatabase.Refresh();
            CyberNeonSkinApplier.ApplyToSceneCanvas(hud.transform);
            var lobby = hud.GetComponent<LobbyScreenController>();
            if (lobby == null)
            {
                lobby = hud.gameObject.AddComponent<LobbyScreenController>();
            }
            lobby.EnsureBuilt(hud.transform);
            lobby.Show(immediate: true);
            EditorUtility.SetDirty(hud.gameObject);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[CyberBlockBlast] Applied Vivid Cyber Neon Theme & Lobby Screen to active scene! Save scene (Ctrl+S) to keep in Edit Mode.");
        }

        [MenuItem("Cyber Block Blast/3. Toggle UGS_LEADERBOARDS Define Symbol", priority = 20)]
        public static void ToggleUgsDefineSymbol()
        {
            BuildTargetGroup activeGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
            if (activeGroup == BuildTargetGroup.Unknown)
            {
                activeGroup = BuildTargetGroup.Standalone;
            }

            NamedBuildTarget namedTarget = NamedBuildTarget.FromBuildTargetGroup(activeGroup);
            string currentDefines = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
            var list = new List<string>(currentDefines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));

            bool enabledNow;
            if (list.Contains(UgsDefineSymbol))
            {
                list.RemoveAll(d => string.Equals(d, UgsDefineSymbol, StringComparison.Ordinal));
                enabledNow = false;
            }
            else
            {
                list.Add(UgsDefineSymbol);
                enabledNow = true;
            }

            PlayerSettings.SetScriptingDefineSymbols(namedTarget, string.Join(";", list));
            Debug.Log($"[CyberBlockBlast] {UgsDefineSymbol} {(enabledNow ? "ENABLED" : "DISABLED")} for {namedTarget.TargetName}.");
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            var esObj = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
            Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
        }

        private static RectTransform CreatePanel(Transform parent, string name, Color color, bool raycastTarget)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            obj.transform.SetParent(parent, false);
            var img = obj.GetComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = raycastTarget;
            return obj.GetComponent<RectTransform>();
        }

        private static TMP_Text CreateLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);

            var rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var tmp = obj.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset defaultFont = LoadDefaultTmpFont();
            if (defaultFont != null)
            {
                tmp.font = defaultFont;
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TMP_FontAsset _cachedDefaultFont;

        private static TMP_FontAsset LoadDefaultTmpFont()
        {
            if (_cachedDefaultFont != null)
            {
                return _cachedDefaultFont;
            }

            _cachedDefaultFont = TMP_Settings.defaultFontAsset;
            if (_cachedDefaultFont == null)
            {
                _cachedDefaultFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            }

            return _cachedDefaultFont;
        }

        private static UnityEngine.UI.Button CreateButton(
            Transform parent,
            string name,
            string caption,
            Color bgColor,
            Color textColor,
            float fontSize,
            out TMP_Text label,
            Sprite slicedSprite = null)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            obj.transform.SetParent(parent, false);

            var img = obj.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;
            img.raycastTarget = true;
            if (slicedSprite != null)
            {
                img.sprite = slicedSprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }

            var btn = obj.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            label = CreateLabel(obj.transform, "Label", caption, fontSize, textColor, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return btn;
        }

        private static void ApplySlicedSprite(RectTransform panel, Sprite sprite)
        {
            if (panel == null || sprite == null)
            {
                return;
            }

            var img = panel.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                img.sprite = sprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }
        }

        private static void EnsureTmpEssentialsImported()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                return;
            }

            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
            Debug.Log("[CyberBlockBlast] Imported TextMeshPro Essential Resources.");
        }

        private static Sprite EnsureCyberTileSprite()
        {
            EnsureFolderPath(ArtFolder);

            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(TileSpritePath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 128;
            const float radius = 20f;
            const float bevelWidth = 5f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    float alpha = Mathf.Clamp01(0.5f - dist);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    // Subtle cyber bevel shading: bright top/inner highlight, slightly deeper bottom edge.
                    float edgeProximity = Mathf.Clamp01(-dist / bevelWidth);
                    float verticalGrad = Mathf.Lerp(0.84f, 1.0f, (float)y / (size - 1));
                    float bevelBoost = edgeProximity < 1f ? Mathf.Lerp(1.06f, 0.94f, edgeProximity) : 1.0f;
                    float shade = Mathf.Clamp01(verticalGrad * bevelBoost);

                    byte c = (byte)Mathf.RoundToInt(shade * 255f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Application.dataPath, "_Project", "Art", "CyberTile.png");
            File.WriteAllBytes(fullPath, pngBytes);
            AssetDatabase.ImportAsset(TileSpritePath, ImportAssetOptions.ForceSynchronousImport);

            var importer = AssetImporter.GetAtPath(TileSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = new Vector4(24f, 24f, 24f, 24f);
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(TileSpritePath);
        }

        private static void VerifyCoreLogicAndScene()
        {
            var grid = UnityEngine.Object.FindAnyObjectByType<GridManager>();
            var view = UnityEngine.Object.FindAnyObjectByType<GridBoardView>();
            var tray = UnityEngine.Object.FindAnyObjectByType<TrayManager>();
            var hud = UnityEngine.Object.FindAnyObjectByType<PuzzleHUDManager>();
            var lb = UnityEngine.Object.FindAnyObjectByType<OnlineLeaderboardManager>();
            var ctrl = UnityEngine.Object.FindAnyObjectByType<GameController>();

            if (grid == null || view == null || tray == null || hud == null || lb == null || ctrl == null)
            {
                throw new InvalidOperationException("One or more core scene subsystems are missing after setup.");
            }

            if (tray.ShapePool == null || tray.ShapePool.Count < 15)
            {
                throw new InvalidOperationException($"Expected at least 15 BlockShapeData in TrayManager.ShapePool, found {tray.ShapePool?.Count ?? 0}.");
            }

            // Quick Edit-Mode logic sanity test on a temporary GridManager instance (does not touch scene state).
            var tempObj = new GameObject("_TempLogicVerify");
            try
            {
                var testGrid = tempObj.AddComponent<GridManager>();
                testGrid.ResetBoard();

                BlockShapeData single = tray.ShapePool[0]; // 1x1
                BlockShapeData square3x3 = tray.ShapePool[5]; // 3x3

                // 1) Pure vertical column clear test (col 3: y=0..7)
                for (int y = 0; y < 7; y++)
                {
                    if (!testGrid.TryPlaceShape(single, new Vector2Int(3, y), out _))
                    {
                        throw new InvalidOperationException("Failed filling vertical col 3.");
                    }
                }

                testGrid.EvaluatePreview(single, new Vector2Int(3, 7), 0, out PreviewResult colPreview);
                if (!colPreview.IsValid || colPreview.ProjectedColumnClears != 1 || colPreview.ProjectedRowClears != 0)
                {
                    throw new InvalidOperationException($"Vertical column preview failed: cols={colPreview.ProjectedColumnClears}, rows={colPreview.ProjectedRowClears}");
                }

                if (!testGrid.TryPlaceShape(single, new Vector2Int(3, 7), out PlacementResult colResult) ||
                    colResult.ColumnsCleared != 1 ||
                    colResult.RowsCleared != 0 ||
                    colResult.PointsEarned < 110 ||
                    testGrid.OccupiedMask != 0UL)
                {
                    throw new InvalidOperationException($"Vertical column clear failed: cols={colResult.ColumnsCleared}, pts={colResult.PointsEarned}");
                }

                // 2) Simultaneous Horizontal + Vertical Cross-Clear test: row 0 (x=0..6) + col 7 (y=1..7), intersection (7,0)
                testGrid.ResetBoard();
                for (int x = 0; x < 7; x++)
                {
                    if (!testGrid.TryPlaceShape(single, new Vector2Int(x, 0), out _))
                    {
                        throw new InvalidOperationException("Failed filling row 0 during verification.");
                    }
                }

                for (int y = 1; y < 8; y++)
                {
                    if (!testGrid.TryPlaceShape(single, new Vector2Int(7, y), out _))
                    {
                        throw new InvalidOperationException("Failed filling col 7 during verification.");
                    }
                }

                // Preview at (7,0) must project 1 row + 1 vertical column (2 simultaneous line clears).
                testGrid.EvaluatePreview(single, new Vector2Int(7, 0), 0, out PreviewResult preview);
                if (!preview.IsValid || preview.ProjectedRowClears != 1 || preview.ProjectedColumnClears != 1 || preview.ProjectedLineClears != 2)
                {
                    throw new InvalidOperationException($"Cross-clear preview failed: valid={preview.IsValid}, rows={preview.ProjectedRowClears}, cols={preview.ProjectedColumnClears}");
                }

                // Placing at (7,0) must clear both lines simultaneously and award Cross-Clear + All-Clear bonus!
                if (!testGrid.TryPlaceShape(single, new Vector2Int(7, 0), out PlacementResult placed) ||
                    placed.RowsCleared != 1 ||
                    placed.ColumnsCleared != 1 ||
                    !placed.IsCrossClear ||
                    !placed.IsAllClear ||
                    testGrid.OccupiedMask != 0UL)
                {
                    throw new InvalidOperationException($"Simultaneous cross clear failed: rows={placed.RowsCleared}, cols={placed.ColumnsCleared}, cross={placed.IsCrossClear}, allClear={placed.IsAllClear}");
                }

                // Verify HasAnyValidMove deadlock detection on a checkerboard board (no rows/cols auto-clear).
                for (int y = 0; y < 8; y++)
                {
                    for (int x = 0; x < 8; x++)
                    {
                        if (((x + y) & 1) == 0)
                        {
                            testGrid.TryPlaceShape(single, new Vector2Int(x, y), out _);
                        }
                    }
                }

                var onlyBig = new List<BlockShapeData> { square3x3 };
                if (testGrid.HasAnyValidMove(onlyBig))
                {
                    throw new InvalidOperationException("Deadlock detector failed: 3x3 should not fit on checkerboard.");
                }

                var withSingle = new List<BlockShapeData> { square3x3, single };
                if (!testGrid.HasAnyValidMove(withSingle))
                {
                    throw new InvalidOperationException("Deadlock detector false positive: 1x1 should fit on checkerboard.");
                }

                // Verify 3x3 Cyber Bomb detonation & Auto-Save snapshot round-trip.
                if (!testGrid.TryDetonateBomb3x3(new Vector2Int(4, 4), 0, out BombBlastResult blast) || blast.DestroyedCellCount == 0)
                {
                    throw new InvalidOperationException("Cyber Bomb 3x3 detonation verification failed.");
                }

                var snap = new SavedRunSnapshot { hasActiveRun = true };
                testGrid.WriteSnapshot(snap);
                ulong maskBefore = testGrid.OccupiedMask;
                int scoreBefore = testGrid.CurrentScore;
                testGrid.ResetBoard();
                testGrid.RestoreSnapshot(snap);
                if (testGrid.OccupiedMask != maskBefore || testGrid.CurrentScore != scoreBefore)
                {
                    throw new InvalidOperationException("Auto-Save snapshot restore verification failed.");
                }

                Debug.Log("[CyberBlockBlast VERIFY OK] GridManager 8x8 preview, simultaneous 2-line clear, All-Clear, Deadlock, Bomb 3x3, and Snapshot checks PASSED.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempObj);
            }
        }

        private static TMP_InputField CreateTmpInputField(
            Transform parent,
            string name,
            string placeholderText,
            Vector2 anchoredTopOffset,
            Vector2 size)
        {
            var rootObj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(TMP_InputField));
            rootObj.transform.SetParent(parent, false);

            var rootRect = rootObj.GetComponent<RectTransform>();
            SetAnchoredRect(rootRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), anchoredTopOffset, size);

            var bg = rootObj.GetComponent<UnityEngine.UI.Image>();
            bg.color = HexColor("#091020");

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D)).GetComponent<RectTransform>();
            textArea.SetParent(rootRect, false);
            textArea.anchorMin = Vector2.zero;
            textArea.anchorMax = Vector2.one;
            textArea.offsetMin = new Vector2(18f, 8f);
            textArea.offsetMax = new Vector2(-18f, -8f);

            TMP_Text placeholder = CreateLabel(textArea, "Placeholder", placeholderText, 24f, HexColor("#627598"), TextAlignmentOptions.MidlineLeft,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            TMP_Text textComponent = CreateLabel(textArea, "Text", string.Empty, 26f, Color.white, TextAlignmentOptions.MidlineLeft,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var inputField = rootObj.GetComponent<TMP_InputField>();
            inputField.targetGraphic = bg;
            inputField.textViewport = textArea;
            inputField.placeholder = placeholder;
            inputField.textComponent = textComponent;
            inputField.characterLimit = 24;
            return inputField;
        }

        private static void StretchFull(RectTransform rect)
        {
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
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        private static Color HexColor(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }

            return new Color(1f, 1f, 1f, alpha);
        }

        private static void EnsureFolderPath(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
#endif
