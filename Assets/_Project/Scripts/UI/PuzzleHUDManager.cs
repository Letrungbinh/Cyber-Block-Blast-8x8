using System;
using System.Collections.Generic;
using CyberBlockBlast.Core;
using CyberBlockBlast.Services;
using TMPro;
using UnityEngine;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Manages the Cyber Block Blast HUD: live score, <see cref="PlayerPrefs"/> personal best,
    /// Hybrid Casual skill buttons, pooled zero-GC floating combo texts, Top 10 Online Leaderboard,
    /// and the Game Over screen with Play Again flow.
    /// </summary>
    public sealed class PuzzleHUDManager : MonoBehaviour
    {
        private const string BestScorePrefKey = "CyberBlockBlast_BestScore";
        private const int MaxLeaderboardRows = 10;
        private const int FloatingTextPoolSize = 8;

        [Header("Top Score HUD")]
        [SerializeField] private TMP_Text currentScoreText;
        [SerializeField] private TMP_Text bestScoreText;
        [SerializeField] private TMP_Text comboBadgeText;
        [SerializeField] private GameObject comboBadgeRoot;
        [SerializeField] private UnityEngine.UI.Image comboGaugeFill;
        [SerializeField] private UnityEngine.UI.Button hudSoundButton;
        [SerializeField] private UnityEngine.UI.Image hudSoundIcon;

        [Header("Hybrid Casual Skill Buttons")]
        [SerializeField] private UnityEngine.UI.Button rotateSkillButton;
        [SerializeField] private TMP_Text rotateCostText;
        [SerializeField] private UnityEngine.UI.Button rerollSkillButton;
        [SerializeField] private TMP_Text rerollCostText;
        [SerializeField] private UnityEngine.UI.Button bombSkillButton;
        [SerializeField] private TMP_Text bombSkillLabel;
        [SerializeField] private TMP_Text bombCostText;

        [Header("Floating Combo Text Pool")]
        [SerializeField] private RectTransform floatingTextLayer;
        [SerializeField] private FloatingTextItem floatingTextPrefab;
        [SerializeField] private Color normalScorePopupColor = new Color(0f, 0.94f, 1f, 1f);
        [SerializeField] private Color multiLinePopupColor = new Color(0.22f, 1f, 0.45f, 1f);
        [SerializeField] private Color comboPopupColor = new Color(1f, 0.86f, 0.15f, 1f);
        [SerializeField] private Color megaComboPopupColor = new Color(1f, 0.22f, 0.62f, 1f);
        [SerializeField] private Color skillSpentPopupColor = new Color(0.76f, 0.52f, 1f, 1f);

        [Header("Online Leaderboard Panel")]
        [SerializeField] private GameObject leaderboardPanel;
        [SerializeField] private UnityEngine.UI.Button openLeaderboardButton;
        [SerializeField] private UnityEngine.UI.Button closeLeaderboardButton;
        [SerializeField] private UnityEngine.UI.Button refreshLeaderboardButton;
        [SerializeField] private RectTransform leaderboardRowsContainer;
        [SerializeField] private LeaderboardRowView leaderboardRowPrefab;
        [SerializeField] private TMP_Text leaderboardStatusText;
        [SerializeField] private TMP_Text emptyLeaderboardText;
        [SerializeField] private TMP_InputField hudPlayerNameInput;
        [SerializeField] private UnityEngine.UI.Button saveNameButton;

        [Header("Game Over Panel")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMP_Text finalScoreText;
        [SerializeField] private TMP_Text gameOverBestScoreText;
        [SerializeField] private GameObject newBestBadge;
        [SerializeField] private TMP_InputField gameOverNameInput;
        [SerializeField] private UnityEngine.UI.Button submitScoreButton;
        [SerializeField] private UnityEngine.UI.Button playAgainButton;

        [Header("Lobby Screen")]
        [SerializeField] private LobbyScreenController lobbyScreen;
        [SerializeField] private UnityEngine.UI.Button hudHomeButton;
        [SerializeField] private UnityEngine.UI.Button gameOverLobbyButton;

        [Header("Animation & Theme")]
        [SerializeField, Min(1f)] private float scoreRollSpeed = 12f;
        [SerializeField] private bool applyVividCyberThemeOnAwake = true;

        private readonly List<FloatingTextItem> _floatingPool = new List<FloatingTextItem>(FloatingTextPoolSize);
        private readonly List<LeaderboardRowView> _leaderboardRows = new List<LeaderboardRowView>(MaxLeaderboardRows);
        private readonly char[] _numberFormatBuffer = new char[40];

        private int _targetScore;
        private float _displayedScore;
        private int _lastRenderedScore = -1;
        private int _bestScore;
        private int _nextFloatingCursor;
        private bool _hasActiveFloatingTexts;
        private bool _poolsInitialized;
        private float _scorePunchTimer;
        private float _bestPunchTimer;
        private float _targetComboFill;
        private bool _isBombTargetingVisual;
        private bool _isAudioMutedVisual;
        private UnityEngine.UI.CanvasScaler _canvasScaler;
        private int _lastScreenWidth;
        private int _lastScreenHeight;

        public int BestScore => _bestScore;

        public event Action OnRotateSkillClicked;
        public event Action OnRerollSkillClicked;
        public event Action OnBombSkillClicked;
        public event Action OnPlayAgainClicked;
        public event Action OnPlayFromLobbyClicked;
        public event Action OnContinueFromLobbyClicked;
        public event Action OnReturnToLobbyClicked;
        public event Action OnSoundToggleClicked;
        public event Action<string> OnPlayerNameSubmitted;
        public event Action<string> OnGameOverSubmitScoreClicked;
        public event Action OnRefreshLeaderboardClicked;

        private void Awake()
        {
            _canvasScaler = GetComponent<UnityEngine.UI.CanvasScaler>();
            UpdateResponsiveCanvasScaler();

            if (applyVividCyberThemeOnAwake)
            {
                CyberNeonSkinApplier.ApplyToSceneCanvas(transform);
            }

            DiscoverAutoCreatedNavigationButtons();
            EnsureLobbyInitialized();

            LoadBestScore();
            EnsurePoolsInitialized();
            BindButtons();
            HideGameOver();
            SetLeaderboardVisible(false);
            UpdateComboBadge(0);
            RefreshScoreTextImmediate(0);
            RefreshBestScoreText();
        }

        private void OnDestroy()
        {
            UnbindButtons();
            UnbindLobbyEvents();
        }

        private void Update()
        {
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                UpdateResponsiveCanvasScaler();
            }

            float dt = Time.deltaTime;

            // Smooth animated score roll-up using zero-GC TMP_Text.SetText.
            int currentRounded = Mathf.RoundToInt(_displayedScore);
            if (currentRounded != _targetScore)
            {
                _displayedScore = Mathf.MoveTowards(
                    _displayedScore,
                    _targetScore,
                    Mathf.Max(30f, Mathf.Abs(_targetScore - _displayedScore) * scoreRollSpeed) * dt);

                int nextRendered = Mathf.RoundToInt(_displayedScore);
                if (nextRendered != _lastRenderedScore)
                {
                    _lastRenderedScore = nextRendered;
                    if (currentScoreText != null)
                    {
                        SetGroupedNumber(currentScoreText, nextRendered, null, _numberFormatBuffer);
                    }
                }
            }

            // Centrally tick pooled floating texts only while at least one is active (0 GC).
            if (_hasActiveFloatingTexts)
            {
                bool anyStillPlaying = false;
                for (int i = 0; i < _floatingPool.Count; i++)
                {
                    if (_floatingPool[i].IsPlaying && _floatingPool[i].Tick(dt))
                    {
                        anyStillPlaying = true;
                    }
                }

                _hasActiveFloatingTexts = anyStillPlaying;
            }

            // Crisp scale punch on score / best score updates (0 GC).
            if (_scorePunchTimer > 0f && currentScoreText != null)
            {
                _scorePunchTimer = Mathf.Max(0f, _scorePunchTimer - dt);
                float scale = 1f + (_scorePunchTimer / 0.18f) * 0.22f;
                currentScoreText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            if (_bestPunchTimer > 0f && bestScoreText != null)
            {
                _bestPunchTimer = Mathf.Max(0f, _bestPunchTimer - dt);
                float scale = 1f + (_bestPunchTimer / 0.24f) * 0.26f;
                bestScoreText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            // Rhythmic neon pulse on active Combo badge + smooth Combo Energy Fill Bar (0 GC).
            if (comboBadgeRoot != null && comboBadgeRoot.activeSelf)
            {
                float pulse = 1f + 0.055f * Mathf.Sin(Time.unscaledTime * 8.5f);
                comboBadgeRoot.transform.localScale = new Vector3(pulse, pulse, 1f);
            }

            if (comboGaugeFill != null)
            {
                comboGaugeFill.fillAmount = Mathf.MoveTowards(comboGaugeFill.fillAmount, _targetComboFill, dt * 5.5f);
                comboGaugeFill.color = _targetComboFill <= 0.36f
                    ? new Color(1f, 0.36f, 0.16f, 1f)
                    : CyberThemePalette.NeonGold;
            }

            if (_isBombTargetingVisual && bombSkillButton != null)
            {
                float bombPulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 9.5f);
                bombSkillButton.transform.localScale = new Vector3(bombPulse, bombPulse, 1f);
            }
        }

        /// <summary>
        /// Programmatic reference wiring used by the Quick Setup Editor tool.
        /// </summary>
        public void ConfigureReferences(
            TMP_Text scoreTxt,
            TMP_Text bestTxt,
            TMP_Text comboTxt,
            GameObject comboRoot,
            UnityEngine.UI.Button rotateBtn,
            TMP_Text rotateCostTxt,
            UnityEngine.UI.Button rerollBtn,
            TMP_Text rerollCostTxt,
            RectTransform floatingLayer,
            GameObject lbPanel,
            UnityEngine.UI.Button openLbBtn,
            UnityEngine.UI.Button closeLbBtn,
            UnityEngine.UI.Button refreshLbBtn,
            RectTransform lbRowsContainer,
            TMP_Text lbStatusTxt,
            TMP_Text emptyLbTxt,
            TMP_InputField hudNameInput,
            UnityEngine.UI.Button saveNameBtn,
            GameObject goPanel,
            TMP_Text finalScoreTxt,
            TMP_Text goBestScoreTxt,
            GameObject newBestObj,
            TMP_InputField goNameInput,
            UnityEngine.UI.Button submitBtn,
            UnityEngine.UI.Button restartBtn)
        {
            UnbindButtons();

            currentScoreText = scoreTxt;
            bestScoreText = bestTxt;
            comboBadgeText = comboTxt;
            comboBadgeRoot = comboRoot;
            rotateSkillButton = rotateBtn;
            rotateCostText = rotateCostTxt;
            rerollSkillButton = rerollBtn;
            rerollCostText = rerollCostTxt;
            floatingTextLayer = floatingLayer;

            leaderboardPanel = lbPanel;
            openLeaderboardButton = openLbBtn;
            closeLeaderboardButton = closeLbBtn;
            refreshLeaderboardButton = refreshLbBtn;
            leaderboardRowsContainer = lbRowsContainer;
            leaderboardStatusText = lbStatusTxt;
            emptyLeaderboardText = emptyLbTxt;
            hudPlayerNameInput = hudNameInput;
            saveNameButton = saveNameBtn;

            gameOverPanel = goPanel;
            finalScoreText = finalScoreTxt;
            gameOverBestScoreText = goBestScoreTxt;
            newBestBadge = newBestObj;
            gameOverNameInput = goNameInput;
            submitScoreButton = submitBtn;
            playAgainButton = restartBtn;

            BindButtons();
        }

        public void SetScore(int score)
        {
            int nextScore = Mathf.Max(0, score);
            if (nextScore > _targetScore)
            {
                _scorePunchTimer = 0.18f;
            }

            _targetScore = nextScore;

            if (_targetScore > _bestScore)
            {
                _bestScore = _targetScore;
                _bestPunchTimer = 0.24f;
                PlayerPrefs.SetInt(BestScorePrefKey, _bestScore);
                PlayerPrefs.Save();
                RefreshBestScoreText();
            }
        }

        public void ResetForNewGame()
        {
            HideLobby(immediate: false);
            HideGameOver();
            SetLeaderboardVisible(false);
            StopAllFloatingTexts();
            RefreshScoreTextImmediate(0);
            UpdateComboBadge(0, 0, 3);
        }

        public void SyncRestoredScore(int restoredScore)
        {
            HideLobby(immediate: false);
            HideGameOver();
            SetLeaderboardVisible(false);
            StopAllFloatingTexts();
            RefreshScoreTextImmediate(Mathf.Max(0, restoredScore));
        }

        public void SetLobbySavedRunState(bool hasSavedRun, int savedScore)
        {
            EnsureLobbyInitialized();
            if (lobbyScreen != null)
            {
                lobbyScreen.SetSavedRunState(hasSavedRun, savedScore);
            }
        }

        public void SetSoundMutedVisual(bool muted)
        {
            _isAudioMutedVisual = muted;

            if (hudSoundIcon != null)
            {
                Sprite icon = muted ? CyberNeonSkinApplier.SoundOffSprite : CyberNeonSkinApplier.SoundOnSprite;
                if (icon != null)
                {
                    hudSoundIcon.sprite = icon;
                }

                hudSoundIcon.color = muted ? new Color(1f, 0.42f, 0.55f, 1f) : CyberThemePalette.NeonCyan;
            }

            if (lobbyScreen != null)
            {
                lobbyScreen.SetSoundMutedVisual(muted);
            }
        }

        public void ShowLobby(bool immediate = false)
        {
            EnsureLobbyInitialized();
            HideGameOver();
            SetLeaderboardVisible(false);
            StopAllFloatingTexts();

            if (lobbyScreen != null)
            {
                lobbyScreen.SetBestScore(_bestScore);
                lobbyScreen.SetSoundMutedVisual(_isAudioMutedVisual);
                lobbyScreen.Show(immediate);
            }
        }

        public void HideLobby(bool immediate = false)
        {
            if (lobbyScreen != null)
            {
                lobbyScreen.Hide(immediate);
            }
        }

        public void UpdateComboBadge(int comboStreak, int movesRemaining = 0, int maxMoves = 3)
        {
            bool visible = comboStreak >= 1 && movesRemaining > 0;
            if (comboBadgeRoot != null && comboBadgeRoot.activeSelf != visible)
            {
                comboBadgeRoot.SetActive(visible);
            }

            _targetComboFill = visible && maxMoves > 0
                ? Mathf.Clamp01((float)movesRemaining / maxMoves)
                : 0f;

            if (!visible && comboGaugeFill != null)
            {
                comboGaugeFill.fillAmount = 0f;
            }

            if (comboBadgeText != null)
            {
                if (visible)
                {
                    comboBadgeText.SetText(CyberStrings.ComboBadgeFormat, comboStreak);
                }
                else
                {
                    comboBadgeText.text = string.Empty;
                }
            }
        }

        public void UpdateSkillButtons(
            bool canRotate,
            int rotateCost,
            bool canReroll,
            int rerollCost,
            bool canBomb = false,
            int bombCost = 250,
            bool isBombTargeting = false)
        {
            if (rotateSkillButton != null)
            {
                rotateSkillButton.interactable = canRotate;
            }

            if (rotateCostText != null)
            {
                rotateCostText.SetText(CyberStrings.PointsSuffix, rotateCost);
            }

            if (rerollSkillButton != null)
            {
                rerollSkillButton.interactable = canReroll;
            }

            if (rerollCostText != null)
            {
                rerollCostText.SetText(CyberStrings.PointsSuffix, rerollCost);
            }

            if (bombSkillButton != null)
            {
                bombSkillButton.interactable = canBomb || isBombTargeting;
                if (!isBombTargeting)
                {
                    bombSkillButton.transform.localScale = Vector3.one;
                }
            }

            if (bombSkillLabel != null)
            {
                bombSkillLabel.text = isBombTargeting ? CyberStrings.BombCancelLabel : CyberStrings.BombSkillLabel;
            }

            if (bombCostText != null)
            {
                bombCostText.SetText(CyberStrings.PointsSuffix, bombCost);
            }

            _isBombTargetingVisual = isBombTargeting;
        }

        public void SetPlayerNameDisplay(string playerName)
        {
            if (hudPlayerNameInput != null && hudPlayerNameInput.text != playerName)
            {
                hudPlayerNameInput.SetTextWithoutNotify(playerName);
            }

            if (gameOverNameInput != null && gameOverNameInput.text != playerName)
            {
                gameOverNameInput.SetTextWithoutNotify(playerName);
            }

            if (lobbyScreen != null)
            {
                lobbyScreen.SetPlayerName(playerName);
            }
        }

        /// <summary>
        /// Spawns pooled floating texts for placement points, multi-line clears, combos, and All-Clear bonuses.
        /// </summary>
        public void ShowPlacementFeedback(in PlacementResult result, Vector3 worldPosition)
        {
            EnsurePoolsInitialized();
            if (floatingTextLayer == null)
            {
                return;
            }

            Vector2 localAnchor = WorldToFloatingLayerAnchoredPos(worldPosition);

            // Always show points gained.
            Color ptsColor = result.LinesCleared > 0 ? multiLinePopupColor : normalScorePopupColor;
            float ptsSize = result.LinesCleared > 0 ? 48f : 36f;
            SpawnFloatingText(localAnchor, $"+{result.PointsEarned}", ptsColor, ptsSize, 105f, 0.85f);

            // Show unmistakable Vietnamese clear headlines for Vertical Columns, Horizontal Rows, Cross Clears, and Combos.
            if (result.IsAllClear)
            {
                SpawnFloatingText(
                    localAnchor + new Vector2(0f, 64f),
                    CyberStrings.AllClear,
                    megaComboPopupColor,
                    56f,
                    145f,
                    1.2f);
            }
            else if (result.ComboStreak >= 2)
            {
                Color c = result.ComboStreak >= 4 ? megaComboPopupColor : comboPopupColor;
                string headline = result.IsCrossClear
                    ? string.Format(CyberStrings.ComboCrossFormat, result.ComboStreak)
                    : (result.ColumnsCleared > 0 && result.RowsCleared == 0
                        ? string.Format(CyberStrings.ComboColFormat, result.ComboStreak)
                        : string.Format(CyberStrings.ComboRowFormat, result.ComboStreak));

                SpawnFloatingText(localAnchor + new Vector2(0f, 58f), headline, c, 48f, 140f, 1.15f);
            }
            else if (result.IsCrossClear)
            {
                SpawnFloatingText(
                    localAnchor + new Vector2(0f, 58f),
                    string.Format(CyberStrings.CrossClearFormat, result.LinesCleared),
                    comboPopupColor,
                    48f,
                    138f,
                    1.1f);
            }
            else if (result.ColumnsCleared > 0)
            {
                string colLabel = result.ColumnsCleared switch
                {
                    1 => CyberStrings.ColClear1,
                    2 => CyberStrings.ColClear2,
                    3 => CyberStrings.ColClear3,
                    _ => $"ĂN {result.ColumnsCleared} CỘT DỌC!"
                };
                SpawnFloatingText(localAnchor + new Vector2(0f, 54f), colLabel, normalScorePopupColor, 48f, 132f, 1.05f);
            }
            else if (result.RowsCleared > 0)
            {
                string rowLabel = result.RowsCleared switch
                {
                    1 => CyberStrings.RowClear1,
                    2 => CyberStrings.RowClear2,
                    3 => CyberStrings.RowClear3,
                    _ => $"ĂN {result.RowsCleared} HÀNG NGANG!"
                };
                SpawnFloatingText(localAnchor + new Vector2(0f, 54f), rowLabel, multiLinePopupColor, 48f, 132f, 1.05f);
            }
        }

        /// <summary>
        /// Spawns a floating feedback popup when spending points on a Hybrid Casual skill.
        /// </summary>
        public void ShowSkillFeedback(string label, int pointsSpent)
        {
            EnsurePoolsInitialized();
            if (floatingTextLayer == null)
            {
                return;
            }

            SpawnFloatingText(
                new Vector2(0f, -120f),
                $"{label} (-{pointsSpent} Đ)",
                skillSpentPopupColor,
                40f,
                95f,
                0.85f);
        }

        public void ShowBombPromptFeedback()
        {
            EnsurePoolsInitialized();
            if (floatingTextLayer == null)
            {
                return;
            }

            SpawnFloatingText(
                new Vector2(0f, -310f),
                CyberStrings.BombPrompt,
                new Color(1f, 0.72f, 0.16f, 1f),
                38f,
                65f,
                1.35f);
        }

        public void ShowBombDetonatedFeedback(Vector3 worldPosition, int pointsSpent)
        {
            EnsurePoolsInitialized();
            if (floatingTextLayer == null)
            {
                return;
            }

            Vector2 localAnchor = WorldToFloatingLayerAnchoredPos(worldPosition);
            SpawnFloatingText(localAnchor + new Vector2(0f, 44f), CyberStrings.BombBlastFeedback, new Color(1f, 0.56f, 0.12f, 1f), 50f, 135f, 1.05f);
            SpawnFloatingText(localAnchor + new Vector2(0f, -18f), $"-{pointsSpent} Đ", skillSpentPopupColor, 36f, 90f, 0.85f);
        }

        public void ShowGameOver(int finalScore, bool isNewBest, string currentPlayerName)
        {
            if (finalScore > _bestScore)
            {
                _bestScore = finalScore;
                PlayerPrefs.SetInt(BestScorePrefKey, _bestScore);
                PlayerPrefs.Save();
                RefreshBestScoreText();
            }

            if (finalScoreText != null)
            {
                SetGroupedNumber(finalScoreText, finalScore, null, _numberFormatBuffer);
            }

            if (gameOverBestScoreText != null)
            {
                SetGroupedNumber(gameOverBestScoreText, _bestScore, CyberStrings.GameOverBestPrefix, _numberFormatBuffer);
            }

            if (newBestBadge != null)
            {
                newBestBadge.SetActive(isNewBest);
            }

            SetPlayerNameDisplay(currentPlayerName);

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }

            if (leaderboardPanel != null)
            {
                leaderboardPanel.SetActive(true);
            }
        }

        public void HideGameOver()
        {
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
            }
        }

        public void SetLeaderboardVisible(bool visible)
        {
            if (leaderboardPanel != null)
            {
                if (visible)
                {
                    leaderboardPanel.transform.SetAsLastSibling();
                }

                leaderboardPanel.SetActive(visible);
            }
        }

        public void SetLeaderboardStatus(string statusMessage)
        {
            if (leaderboardStatusText != null)
            {
                leaderboardStatusText.text = statusMessage ?? string.Empty;
            }

            if (lobbyScreen != null)
            {
                lobbyScreen.SetOnlineStatus(statusMessage);
            }
        }

        /// <summary>
        /// Updates the Top 10 Online Leaderboard rows in-place using pre-created pooled rows.
        /// </summary>
        public void RenderLeaderboard(IReadOnlyList<LeaderboardEntryData> entries)
        {
            EnsurePoolsInitialized();

            int count = entries != null ? Mathf.Min(entries.Count, _leaderboardRows.Count) : 0;

            for (int i = 0; i < _leaderboardRows.Count; i++)
            {
                if (i < count)
                {
                    LeaderboardEntryData entry = entries[i];
                    _leaderboardRows[i].Bind(in entry, i);
                }
                else
                {
                    _leaderboardRows[i].Hide();
                }
            }

            if (emptyLeaderboardText != null)
            {
                emptyLeaderboardText.gameObject.SetActive(count == 0);
            }
        }

        private void SpawnFloatingText(
            Vector2 anchoredPos,
            string text,
            Color color,
            float fontSize,
            float riseDistance,
            float duration)
        {
            if (_floatingPool.Count == 0)
            {
                return;
            }

            FloatingTextItem item = _floatingPool[_nextFloatingCursor];
            _nextFloatingCursor = (_nextFloatingCursor + 1) % _floatingPool.Count;
            item.Play(anchoredPos, text, color, fontSize, riseDistance, duration);
            _hasActiveFloatingTexts = true;
        }

        private Vector2 WorldToFloatingLayerAnchoredPos(Vector3 worldPos)
        {
            Vector3 local = floatingTextLayer.InverseTransformPoint(worldPos);
            return new Vector2(local.x, local.y);
        }

        private void RefreshScoreTextImmediate(int score)
        {
            _targetScore = score;
            _displayedScore = score;
            _lastRenderedScore = score;
            if (currentScoreText != null)
            {
                SetGroupedNumber(currentScoreText, score, null, _numberFormatBuffer);
            }
        }

        private void RefreshBestScoreText()
        {
            if (bestScoreText != null)
            {
                SetGroupedNumber(bestScoreText, _bestScore, null, _numberFormatBuffer);
            }

            if (lobbyScreen != null)
            {
                lobbyScreen.SetBestScore(_bestScore);
            }
        }

        /// <summary>
        /// Formats an integer with thousands commas directly into a reusable char buffer via
        /// <see cref="TMP_Text.SetCharArray"/> (strictly 0 GC allocation; avoids unsupported N0 specifier in TMP SetText).
        /// </summary>
        private static void SetGroupedNumber(TMP_Text target, long value, string prefix, char[] buffer)
        {
            bool negative = value < 0;
            ulong abs = negative ? (ulong)(-(value + 1)) + 1UL : (ulong)value;

            int pos = buffer.Length;
            int digitGroupCount = 0;

            do
            {
                if (digitGroupCount == 3)
                {
                    buffer[--pos] = ',';
                    digitGroupCount = 0;
                }

                buffer[--pos] = (char)('0' + (abs % 10UL));
                abs /= 10UL;
                digitGroupCount++;
            }
            while (abs > 0UL && pos > 1);

            if (negative && pos > 0)
            {
                buffer[--pos] = '-';
            }

            if (!string.IsNullOrEmpty(prefix))
            {
                for (int i = prefix.Length - 1; i >= 0 && pos > 0; i--)
                {
                    buffer[--pos] = prefix[i];
                }
            }

            target.SetCharArray(buffer, pos, buffer.Length - pos);
        }

        private void LoadBestScore()
        {
            _bestScore = Mathf.Max(0, PlayerPrefs.GetInt(BestScorePrefKey, 0));
        }

        /// <summary>
        /// Ensures all 8 vertical rows + HUD + Tray stay 100% visible across both 16:9 desktop/WebGL
        /// and 9:16 / 9:20 mobile aspect ratios without clipping the top or bottom row.
        /// </summary>
        private void UpdateResponsiveCanvasScaler()
        {
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            if (_canvasScaler == null || _lastScreenHeight <= 0)
            {
                return;
            }

            Vector2 refRes = _canvasScaler.referenceResolution;
            float refAspect = refRes.y > 0f ? refRes.x / refRes.y : (9f / 16f);
            float currentAspect = (float)_lastScreenWidth / _lastScreenHeight;

            // Wider than portrait reference -> match Height (1f) so vertical 8x8 board never clips.
            // Narrower than portrait reference -> match Width (0f) so horizontal edges never clip.
            _canvasScaler.matchWidthOrHeight = currentAspect > refAspect ? 1f : 0f;
        }

        private void StopAllFloatingTexts()
        {
            for (int i = 0; i < _floatingPool.Count; i++)
            {
                _floatingPool[i].StopImmediate();
            }

            _hasActiveFloatingTexts = false;
        }

        private void EnsurePoolsInitialized()
        {
            if (_poolsInitialized)
            {
                return;
            }

            // 1. Pre-populate floating text pool.
            if (floatingTextLayer != null)
            {
                for (int i = 0; i < FloatingTextPoolSize; i++)
                {
                    FloatingTextItem item = CreateFloatingTextItem(i);
                    item.StopImmediate();
                    _floatingPool.Add(item);
                }
            }

            // 2. Pre-populate or adopt 10 leaderboard rows.
            if (leaderboardRowsContainer != null)
            {
                for (int i = 0; i < leaderboardRowsContainer.childCount && _leaderboardRows.Count < MaxLeaderboardRows; i++)
                {
                    var existing = leaderboardRowsContainer.GetChild(i).GetComponent<LeaderboardRowView>();
                    if (existing != null)
                    {
                        existing.Hide();
                        _leaderboardRows.Add(existing);
                    }
                }

                while (_leaderboardRows.Count < MaxLeaderboardRows)
                {
                    LeaderboardRowView row = CreateLeaderboardRow(_leaderboardRows.Count);
                    row.Hide();
                    _leaderboardRows.Add(row);
                }
            }

            _poolsInitialized = true;
        }

        private FloatingTextItem CreateFloatingTextItem(int index)
        {
            if (floatingTextPrefab != null)
            {
                FloatingTextItem inst = Instantiate(floatingTextPrefab, floatingTextLayer);
                inst.name = $"FloatingCombo_{index}";
                return inst;
            }

            var obj = new GameObject(
                $"FloatingCombo_{index}",
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(TextMeshProUGUI),
                typeof(FloatingTextItem));
            obj.transform.SetParent(floatingTextLayer, false);

            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(560f, 90f);

            var tmp = obj.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset vnFont = CyberVietnameseFontProvider.GetFont();
            if (vnFont != null) tmp.font = vnFont;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            var shadow = obj.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0.03f, 0.04f, 0.12f, 0.92f);
            shadow.effectDistance = new Vector2(3f, -4f);

            var group = obj.GetComponent<CanvasGroup>();
            var item = obj.GetComponent<FloatingTextItem>();
            item.ConfigureReferences(tmp, group);
            return item;
        }

        private LeaderboardRowView CreateLeaderboardRow(int index)
        {
            if (leaderboardRowPrefab != null)
            {
                LeaderboardRowView inst = Instantiate(leaderboardRowPrefab, leaderboardRowsContainer);
                inst.name = $"LeaderboardRow_{index + 1}";
                return inst;
            }

            var rowObj = new GameObject(
                $"LeaderboardRow_{index + 1}",
                typeof(RectTransform),
                typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.LayoutElement),
                typeof(LeaderboardRowView));
            rowObj.transform.SetParent(leaderboardRowsContainer, false);

            var layout = rowObj.GetComponent<UnityEngine.UI.LayoutElement>();
            layout.preferredHeight = 46f;
            layout.flexibleWidth = 1f;

            var bg = rowObj.GetComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = false;

            TMP_Text rankTxt = CreateRowTextChild(rowObj.transform, "RankText", new Vector2(0f, 0f), new Vector2(0.18f, 1f), TextAlignmentOptions.MidlineLeft, 14f);
            TMP_Text nameTxt = CreateRowTextChild(rowObj.transform, "NameText", new Vector2(0.18f, 0f), new Vector2(0.68f, 1f), TextAlignmentOptions.MidlineLeft, 6f);
            TMP_Text scoreTxt = CreateRowTextChild(rowObj.transform, "ScoreText", new Vector2(0.68f, 0f), new Vector2(1f, 1f), TextAlignmentOptions.MidlineRight, 14f);

            var rowView = rowObj.GetComponent<LeaderboardRowView>();
            rowView.ConfigureReferences(bg, rankTxt, nameTxt, scoreTxt);
            return rowView;
        }

        private static TMP_Text CreateRowTextChild(
            Transform parent,
            string childName,
            Vector2 anchorMin,
            Vector2 anchorMax,
            TextAlignmentOptions alignment,
            float horizontalPadding)
        {
            var obj = new GameObject(childName, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);

            var rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(horizontalPadding, 0f);
            rt.offsetMax = new Vector2(-horizontalPadding, 0f);

            var tmp = obj.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset vnFont = CyberVietnameseFontProvider.GetFont();
            if (vnFont != null) tmp.font = vnFont;
            tmp.alignment = alignment;
            tmp.fontSize = 24f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void BindButtons()
        {
            UnbindButtons();
            if (rotateSkillButton != null) rotateSkillButton.onClick.AddListener(HandleRotateClicked);
            if (rerollSkillButton != null) rerollSkillButton.onClick.AddListener(HandleRerollClicked);
            if (bombSkillButton != null) bombSkillButton.onClick.AddListener(HandleBombClicked);
            if (hudSoundButton != null) hudSoundButton.onClick.AddListener(HandleSoundToggleClicked);
            if (playAgainButton != null) playAgainButton.onClick.AddListener(HandlePlayAgainClicked);
            if (openLeaderboardButton != null) openLeaderboardButton.onClick.AddListener(HandleOpenLeaderboardClicked);
            if (closeLeaderboardButton != null) closeLeaderboardButton.onClick.AddListener(HandleCloseLeaderboardClicked);
            if (refreshLeaderboardButton != null) refreshLeaderboardButton.onClick.AddListener(HandleRefreshLeaderboardClicked);
            if (saveNameButton != null) saveNameButton.onClick.AddListener(HandleSaveHudNameClicked);
            if (submitScoreButton != null) submitScoreButton.onClick.AddListener(HandleSubmitScoreClicked);
            if (hudHomeButton != null) hudHomeButton.onClick.AddListener(HandleReturnToLobbyClicked);
            if (gameOverLobbyButton != null) gameOverLobbyButton.onClick.AddListener(HandleReturnToLobbyClicked);
        }

        private void UnbindButtons()
        {
            if (rotateSkillButton != null) rotateSkillButton.onClick.RemoveListener(HandleRotateClicked);
            if (rerollSkillButton != null) rerollSkillButton.onClick.RemoveListener(HandleRerollClicked);
            if (bombSkillButton != null) bombSkillButton.onClick.RemoveListener(HandleBombClicked);
            if (hudSoundButton != null) hudSoundButton.onClick.RemoveListener(HandleSoundToggleClicked);
            if (playAgainButton != null) playAgainButton.onClick.RemoveListener(HandlePlayAgainClicked);
            if (openLeaderboardButton != null) openLeaderboardButton.onClick.RemoveListener(HandleOpenLeaderboardClicked);
            if (closeLeaderboardButton != null) closeLeaderboardButton.onClick.RemoveListener(HandleCloseLeaderboardClicked);
            if (refreshLeaderboardButton != null) refreshLeaderboardButton.onClick.RemoveListener(HandleRefreshLeaderboardClicked);
            if (saveNameButton != null) saveNameButton.onClick.RemoveListener(HandleSaveHudNameClicked);
            if (submitScoreButton != null) submitScoreButton.onClick.RemoveListener(HandleSubmitScoreClicked);
            if (hudHomeButton != null) hudHomeButton.onClick.RemoveListener(HandleReturnToLobbyClicked);
            if (gameOverLobbyButton != null) gameOverLobbyButton.onClick.RemoveListener(HandleReturnToLobbyClicked);
        }

        private void DiscoverAutoCreatedNavigationButtons()
        {
            Transform topHud = transform.Find("TopHUD");
            if (topHud != null)
            {
                if (hudHomeButton == null)
                {
                    Transform homeBtn = topHud.Find("HomeButton");
                    if (homeBtn != null)
                    {
                        hudHomeButton = homeBtn.GetComponent<UnityEngine.UI.Button>();
                    }
                }

                if (hudSoundButton == null)
                {
                    Transform soundBtn = topHud.Find("SoundButton");
                    if (soundBtn != null)
                    {
                        hudSoundButton = soundBtn.GetComponent<UnityEngine.UI.Button>();
                        Transform sIcon = soundBtn.Find("NeonIcon");
                        if (sIcon != null)
                        {
                            hudSoundIcon = sIcon.GetComponent<UnityEngine.UI.Image>();
                        }
                    }
                }
            }

            if (comboGaugeFill == null && comboBadgeRoot != null)
            {
                Transform gaugeFill = comboBadgeRoot.transform.Find("ComboGaugeBg/ComboGaugeFill");
                if (gaugeFill != null)
                {
                    comboGaugeFill = gaugeFill.GetComponent<UnityEngine.UI.Image>();
                }
            }

            Transform skillsBar = transform.Find("SkillsBar");
            if (skillsBar != null && bombSkillButton == null)
            {
                Transform bombBtn = skillsBar.Find("BombSkillButton");
                if (bombBtn != null)
                {
                    bombSkillButton = bombBtn.GetComponent<UnityEngine.UI.Button>();
                    Transform lbl = bombBtn.Find("Label");
                    if (lbl != null) bombSkillLabel = lbl.GetComponent<TMP_Text>();
                    Transform cost = bombBtn.Find("CostText");
                    if (cost != null) bombCostText = cost.GetComponent<TMP_Text>();
                }
            }

            if (gameOverLobbyButton == null && gameOverPanel != null)
            {
                Transform goCard = gameOverPanel.transform.Find("GameOverCard");
                Transform lobbyBtn = goCard != null ? goCard.Find("GameOverLobbyButton") : null;
                if (lobbyBtn != null)
                {
                    gameOverLobbyButton = lobbyBtn.GetComponent<UnityEngine.UI.Button>();
                }
            }
        }

        private void EnsureLobbyInitialized()
        {
            if (lobbyScreen == null)
            {
                lobbyScreen = GetComponent<LobbyScreenController>();
                if (lobbyScreen == null)
                {
                    lobbyScreen = gameObject.AddComponent<LobbyScreenController>();
                }
            }

            lobbyScreen.EnsureBuilt(transform);
            lobbyScreen.SetSoundMutedVisual(_isAudioMutedVisual);
            UnbindLobbyEvents();
            lobbyScreen.OnContinueClicked += HandleContinueFromLobbyClicked;
            lobbyScreen.OnPlayClicked += HandlePlayFromLobbyClicked;
            lobbyScreen.OnLeaderboardClicked += HandleOpenLeaderboardClicked;
            lobbyScreen.OnSoundToggleClicked += HandleSoundToggleClicked;
            lobbyScreen.OnPlayerNameSaved += HandleLobbyNameSaved;
        }

        private void UnbindLobbyEvents()
        {
            if (lobbyScreen == null) return;
            lobbyScreen.OnContinueClicked -= HandleContinueFromLobbyClicked;
            lobbyScreen.OnPlayClicked -= HandlePlayFromLobbyClicked;
            lobbyScreen.OnLeaderboardClicked -= HandleOpenLeaderboardClicked;
            lobbyScreen.OnSoundToggleClicked -= HandleSoundToggleClicked;
            lobbyScreen.OnPlayerNameSaved -= HandleLobbyNameSaved;
        }

        private void HandleRotateClicked() => OnRotateSkillClicked?.Invoke();
        private void HandleRerollClicked() => OnRerollSkillClicked?.Invoke();
        private void HandleBombClicked() => OnBombSkillClicked?.Invoke();
        private void HandlePlayAgainClicked() => OnPlayAgainClicked?.Invoke();
        private void HandlePlayFromLobbyClicked() => OnPlayFromLobbyClicked?.Invoke();
        private void HandleContinueFromLobbyClicked() => OnContinueFromLobbyClicked?.Invoke();
        private void HandleReturnToLobbyClicked() => OnReturnToLobbyClicked?.Invoke();
        private void HandleSoundToggleClicked() => OnSoundToggleClicked?.Invoke();
        private void HandleLobbyNameSaved(string rawName) => OnPlayerNameSubmitted?.Invoke(rawName);

        private void HandleOpenLeaderboardClicked()
        {
            SetLeaderboardVisible(true);
            OnRefreshLeaderboardClicked?.Invoke();
        }

        private void HandleCloseLeaderboardClicked()
        {
            SetLeaderboardVisible(false);
        }

        private void HandleRefreshLeaderboardClicked()
        {
            OnRefreshLeaderboardClicked?.Invoke();
        }

        private void HandleSaveHudNameClicked()
        {
            string input = hudPlayerNameInput != null ? hudPlayerNameInput.text : string.Empty;
            OnPlayerNameSubmitted?.Invoke(input);
        }

        private void HandleSubmitScoreClicked()
        {
            string input = gameOverNameInput != null
                ? gameOverNameInput.text
                : (hudPlayerNameInput != null ? hudPlayerNameInput.text : string.Empty);
            OnGameOverSubmitScoreClicked?.Invoke(input);
        }
    }
}
