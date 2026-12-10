using System;
using System.Collections.Generic;
using CyberBlockBlast.Audio;
using CyberBlockBlast.Core;
using CyberBlockBlast.Services;
using CyberBlockBlast.UI;
using UnityEngine;

namespace CyberBlockBlast.Gameplay
{
    /// <summary>
    /// Top-level match coordinator wiring decoupled subsystems via events:
    /// <see cref="GridManager"/> (pure 8x8 logic + Auto-Save + Bomb 3x3), <see cref="GridBoardView"/> (visual grid),
    /// <see cref="TrayManager"/> (3-slot tray, 15 shapes, 3 Hybrid Casual skills), <see cref="PuzzleHUDManager"/> (Vietnamese HUD/Lobby/GameOver),
    /// <see cref="CyberAudioManager"/> (procedural Synthwave SFX/BGM), <see cref="CyberBoardVfxController"/> (0-GC pooled VFX),
    /// and <see cref="OnlineLeaderboardManager"/> (WebGL-safe async Top 10 leaderboard).
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        [Header("Scene Subsystems")]
        [SerializeField] private GridManager gridManager;
        [SerializeField] private GridBoardView boardView;
        [SerializeField] private TrayManager trayManager;
        [SerializeField] private PuzzleHUDManager hudManager;
        [SerializeField] private OnlineLeaderboardManager leaderboardManager;
        [SerializeField] private CyberAudioManager audioManager;
        [SerializeField] private CyberBoardVfxController vfxController;

        [Header("Match Settings")]
        [SerializeField] private bool showLobbyOnStart = true;
        [SerializeField] private bool autoStartOnStart = true;
        [SerializeField] private bool autoSubmitScoreOnGameOver = true;

        private int _matchStartBestScore;
        private int _lastGameOverScore;
        private bool _isGameOver;
        private bool _isInLobby;

        private void Awake()
        {
            EnsurePolishSubsystems();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveCurrentRunSnapshot();
            }
        }

        private void OnApplicationQuit()
        {
            SaveCurrentRunSnapshot();
        }

        private void Start()
        {
            EnsurePolishSubsystems();

            if (hudManager != null)
            {
                hudManager.SetSoundMutedVisual(audioManager != null && audioManager.IsMuted);
                RefreshLobbySavedRunState();

                if (leaderboardManager != null)
                {
                    hudManager.SetPlayerNameDisplay(leaderboardManager.PlayerName);
                    hudManager.RenderLeaderboard(leaderboardManager.CachedTopScores);
                }
            }

            if (showLobbyOnStart && hudManager != null)
            {
                EnterLobby(immediate: true);
            }
            else if (autoStartOnStart)
            {
                StartNewGame();
            }
        }

        /// <summary>
        /// Programmatic binder used by the Quick Setup Editor tool.
        /// </summary>
        public void Configure(
            GridManager grid,
            GridBoardView view,
            TrayManager tray,
            PuzzleHUDManager hud,
            OnlineLeaderboardManager leaderboard)
        {
            UnsubscribeEvents();
            gridManager = grid;
            boardView = view;
            trayManager = tray;
            hudManager = hud;
            leaderboardManager = leaderboard;
            SubscribeEvents();
        }

        public void EnterLobby(bool immediate = false)
        {
            // Persist any active in-progress match so the player can tap "TIẾP TỤC" seamlessly!
            if (!_isInLobby && !_isGameOver)
            {
                SaveCurrentRunSnapshot();
            }

            _isInLobby = true;
            _isGameOver = false;

            if (trayManager != null)
            {
                trayManager.CancelBombTargetingMode();
                trayManager.LockTray();
            }

            if (gridManager != null)
            {
                gridManager.ResetBoard();
            }

            if (hudManager != null)
            {
                RefreshLobbySavedRunState();
                hudManager.ShowLobby(immediate);
            }

            RefreshSkillButtonsUI();
        }

        public void ContinueSavedGame()
        {
            if (!GameSaveManager.TryLoad(out SavedRunSnapshot snapshot) || gridManager == null || trayManager == null)
            {
                StartNewGame();
                return;
            }

            _isInLobby = false;
            _isGameOver = false;
            _lastGameOverScore = 0;
            _matchStartBestScore = hudManager != null ? hudManager.BestScore : 0;

            audioManager?.PlayUiClick();
            gridManager.RestoreSnapshot(snapshot);

            if (hudManager != null)
            {
                hudManager.SyncRestoredScore(gridManager.CurrentScore);
                hudManager.UpdateComboBadge(
                    gridManager.ComboStreak,
                    gridManager.ComboMovesRemaining,
                    gridManager.ComboMaxWindowMoves);
            }

            if (!trayManager.RestoreFromSnapshot(snapshot))
            {
                trayManager.StartNewGame();
            }

            RefreshSkillButtonsUI();
        }

        public void StartNewGame()
        {
            _isInLobby = false;
            _isGameOver = false;
            _lastGameOverScore = 0;
            _matchStartBestScore = hudManager != null ? hudManager.BestScore : 0;

            GameSaveManager.Clear();
            RefreshLobbySavedRunState();

            if (gridManager != null)
            {
                gridManager.ResetBoard();
            }

            if (hudManager != null)
            {
                hudManager.ResetForNewGame();
            }

            if (trayManager != null)
            {
                trayManager.StartNewGame();
            }

            RefreshSkillButtonsUI();
        }

        private void HandleBlockPlaced(PlacementResult result)
        {
            audioManager?.PlayPlace(result.PlacedCellCount);

            if (result.LinesCleared > 0)
            {
                audioManager?.PlayLineClear(result.LinesCleared, result.ComboStreak, result.IsCrossClear, result.IsAllClear);
                vfxController?.PlayLineClearVfx(boardView, in result);
            }

            if (hudManager != null && boardView != null)
            {
                ulong focusMask = result.ClearedCellsMask != 0UL ? result.ClearedCellsMask : result.PlacedCellsMask;
                Vector3 worldAnchor = boardView.GetMaskCentroidWorldPosition(focusMask);
                hudManager.ShowPlacementFeedback(in result, worldAnchor);
            }
        }

        private void HandleScoreChanged(int newScore, int delta)
        {
            if (hudManager != null)
            {
                hudManager.SetScore(newScore);
            }

            RefreshSkillButtonsUI();
        }

        private void HandleComboChanged(int newCombo)
        {
            if (hudManager != null)
            {
                int remaining = gridManager != null ? gridManager.ComboMovesRemaining : 0;
                int maxWindow = gridManager != null ? gridManager.ComboMaxWindowMoves : 3;
                hudManager.UpdateComboBadge(newCombo, remaining, maxWindow);
            }
        }

        private void HandleTrayStateChanged()
        {
            if (trayManager == null || !trayManager.IsBombTargeting)
            {
                SaveCurrentRunSnapshot();
            }

            RefreshSkillButtonsUI();
        }

        private void HandleSkillActivated(HybridSkillType skillType, int pointsSpent)
        {
            if (skillType == HybridSkillType.Rotate90)
            {
                audioManager?.PlayRotateSkill();
                hudManager?.ShowSkillFeedback(CyberStrings.RotateFeedback, pointsSpent);
            }
            else if (skillType == HybridSkillType.RerollTray)
            {
                audioManager?.PlayRerollSkill();
                hudManager?.ShowSkillFeedback(CyberStrings.RerollFeedback, pointsSpent);
            }

            RefreshSkillButtonsUI();
        }

        private void HandleBombSkillDetonated(BombBlastResult blast)
        {
            audioManager?.PlayBombDetonate();
            vfxController?.PlayBombDetonationVfx(boardView, blast.Center, blast.DestroyedCellsMask);

            if (hudManager != null && boardView != null)
            {
                Vector3 worldPos = boardView.GetCellWorldCenter(blast.Center.x, blast.Center.y);
                hudManager.ShowBombDetonatedFeedback(worldPos, blast.PointsSpent);
            }

            RefreshSkillButtonsUI();
        }

        private void HandleBombTargetingChanged(bool isTargeting)
        {
            if (isTargeting)
            {
                hudManager?.ShowBombPromptFeedback();
            }

            RefreshSkillButtonsUI();
        }

        private void HandleBombCellClicked(Vector2Int cell)
        {
            if (!_isInLobby && !_isGameOver && trayManager != null)
            {
                trayManager.TryDetonateBombAt(cell);
            }
        }

        private void HandleBlockDragStarted()
        {
            audioManager?.PlayPickup();
        }

        private void HandleBlockInvalidDrop()
        {
            audioManager?.PlayInvalidDrop();
        }

        private void HandleDeadlockDetected()
        {
            if (_isGameOver)
            {
                return;
            }

            _isGameOver = true;
            _lastGameOverScore = gridManager != null ? gridManager.CurrentScore : 0;
            bool beatBest = _lastGameOverScore > _matchStartBestScore && _lastGameOverScore > 0;

            GameSaveManager.Clear();
            RefreshLobbySavedRunState();
            audioManager?.PlayGameOver();

            if (hudManager != null)
            {
                string currentName = leaderboardManager != null ? leaderboardManager.PlayerName : "CyberPilot";
                hudManager.ShowGameOver(_lastGameOverScore, beatBest, currentName);
            }

            RefreshSkillButtonsUI();

            if (autoSubmitScoreOnGameOver && leaderboardManager != null)
            {
                SubmitScoreSafeAsync(_lastGameOverScore, null);
            }
        }

        private void HandleRotateSkillClicked()
        {
            if (!_isInLobby && !_isGameOver && trayManager != null)
            {
                trayManager.TryUseRotateSkill();
            }
        }

        private void HandleRerollSkillClicked()
        {
            if (!_isInLobby && !_isGameOver && trayManager != null)
            {
                trayManager.TryUseRerollSkill();
            }
        }

        private void HandleBombSkillClicked()
        {
            if (!_isInLobby && !_isGameOver && trayManager != null)
            {
                audioManager?.PlayUiClick();
                trayManager.ToggleBombTargetingMode();
            }
        }

        private void HandlePlayClickedWithSfx()
        {
            audioManager?.PlayUiClick();
            StartNewGame();
        }

        private void HandleReturnToLobbyClicked()
        {
            audioManager?.PlayUiClick();
            EnterLobby(immediate: false);
        }

        private void HandleSoundToggleClicked()
        {
            EnsurePolishSubsystems();
            if (audioManager == null)
            {
                return;
            }

            audioManager.ToggleMute();
            hudManager?.SetSoundMutedVisual(audioManager.IsMuted);
            if (!audioManager.IsMuted)
            {
                audioManager.PlayUiClick();
            }
        }

        private void HandlePlayerNameSubmitted(string rawName)
        {
            if (leaderboardManager != null)
            {
                UpdatePlayerNameSafeAsync(rawName);
            }
        }

        private void HandleGameOverSubmitScoreClicked(string rawName)
        {
            if (leaderboardManager != null)
            {
                SubmitScoreSafeAsync(_lastGameOverScore, rawName);
            }
        }

        private void HandleRefreshLeaderboardClicked()
        {
            if (leaderboardManager != null)
            {
                RefreshLeaderboardSafeAsync();
            }
        }

        private void HandleLeaderboardUpdated(IReadOnlyList<LeaderboardEntryData> entries)
        {
            if (hudManager != null)
            {
                hudManager.RenderLeaderboard(entries);
            }
        }

        private void HandleLeaderboardStatusChanged(string status)
        {
            if (hudManager != null)
            {
                hudManager.SetLeaderboardStatus(status);
            }
        }

        private void HandlePlayerNameChanged(string sanitizedName)
        {
            if (hudManager != null)
            {
                hudManager.SetPlayerNameDisplay(sanitizedName);
            }
        }

        private async void UpdatePlayerNameSafeAsync(string rawName)
        {
            try
            {
                await leaderboardManager.SetPlayerNameAsync(rawName, destroyCancellationToken);
                await leaderboardManager.FetchTopScoresAsync(OnlineLeaderboardManager.DefaultTopLimit, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Ignored on destroy.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameController] Name update failed: {ex.Message}");
            }
        }

        private async void SubmitScoreSafeAsync(int score, string playerNameOverride)
        {
            try
            {
                await leaderboardManager.SubmitScoreAsync(
                    score,
                    playerNameOverride,
                    refreshTopAfterSubmit: true,
                    ct: destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Ignored on destroy.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameController] Score submission failed: {ex.Message}");
            }
        }

        private async void RefreshLeaderboardSafeAsync()
        {
            try
            {
                await leaderboardManager.FetchTopScoresAsync(
                    OnlineLeaderboardManager.DefaultTopLimit,
                    destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Ignored on destroy.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameController] Leaderboard refresh failed: {ex.Message}");
            }
        }

        private void EnsurePolishSubsystems()
        {
            if (audioManager == null)
            {
                audioManager = GetComponent<CyberAudioManager>();
                if (audioManager == null)
                {
                    audioManager = gameObject.AddComponent<CyberAudioManager>();
                }
            }

            audioManager.EnsureInitialized();

            if (vfxController == null)
            {
                GameObject host = hudManager != null ? hudManager.gameObject : gameObject;
                vfxController = host.GetComponent<CyberBoardVfxController>();
                if (vfxController == null)
                {
                    vfxController = host.AddComponent<CyberBoardVfxController>();
                }
            }

            if (hudManager != null)
            {
                vfxController.EnsureInitialized(hudManager.transform);
            }
        }

        private void SaveCurrentRunSnapshot()
        {
            if (_isInLobby || _isGameOver || gridManager == null || trayManager == null)
            {
                return;
            }

            if (gridManager.CurrentScore <= 0 && !gridManager.HasAnyOccupiedCell)
            {
                return;
            }

            var snapshot = new SavedRunSnapshot { hasActiveRun = true };
            gridManager.WriteSnapshot(snapshot);
            trayManager.WriteTraySnapshot(snapshot);
            GameSaveManager.Save(snapshot);
        }

        private void RefreshLobbySavedRunState()
        {
            if (hudManager == null)
            {
                return;
            }

            bool hasSaved = GameSaveManager.HasSavedRun();
            int savedScore = hasSaved ? GameSaveManager.GetSavedScore() : 0;
            hudManager.SetLobbySavedRunState(hasSaved, savedScore);
        }

        private void RefreshSkillButtonsUI()
        {
            if (hudManager == null || trayManager == null)
            {
                return;
            }

            bool active = !_isInLobby && !_isGameOver;
            hudManager.UpdateSkillButtons(
                canRotate: active && trayManager.CanUseRotateSkill(),
                rotateCost: trayManager.RotateSkillCost,
                canReroll: active && trayManager.CanUseRerollSkill(),
                rerollCost: trayManager.RerollSkillCost,
                canBomb: active && trayManager.CanUseBombSkill(),
                bombCost: trayManager.BombSkillCost,
                isBombTargeting: active && trayManager.IsBombTargeting);
        }

        private void SubscribeEvents()
        {
            if (gridManager != null)
            {
                gridManager.OnScoreChanged += HandleScoreChanged;
                gridManager.OnComboChanged += HandleComboChanged;
            }

            if (boardView != null)
            {
                boardView.OnBombCellClicked += HandleBombCellClicked;
            }

            if (trayManager != null)
            {
                trayManager.OnBlockPlaced += HandleBlockPlaced;
                trayManager.OnBombSkillDetonated += HandleBombSkillDetonated;
                trayManager.OnBombTargetingChanged += HandleBombTargetingChanged;
                trayManager.OnBlockDragStarted += HandleBlockDragStarted;
                trayManager.OnBlockInvalidDrop += HandleBlockInvalidDrop;
                trayManager.OnDeadlockDetected += HandleDeadlockDetected;
                trayManager.OnTrayStateChanged += HandleTrayStateChanged;
                trayManager.OnSkillActivated += HandleSkillActivated;
            }

            if (hudManager != null)
            {
                hudManager.OnRotateSkillClicked += HandleRotateSkillClicked;
                hudManager.OnRerollSkillClicked += HandleRerollSkillClicked;
                hudManager.OnBombSkillClicked += HandleBombSkillClicked;
                hudManager.OnPlayAgainClicked += HandlePlayClickedWithSfx;
                hudManager.OnPlayFromLobbyClicked += HandlePlayClickedWithSfx;
                hudManager.OnContinueFromLobbyClicked += ContinueSavedGame;
                hudManager.OnReturnToLobbyClicked += HandleReturnToLobbyClicked;
                hudManager.OnSoundToggleClicked += HandleSoundToggleClicked;
                hudManager.OnPlayerNameSubmitted += HandlePlayerNameSubmitted;
                hudManager.OnGameOverSubmitScoreClicked += HandleGameOverSubmitScoreClicked;
                hudManager.OnRefreshLeaderboardClicked += HandleRefreshLeaderboardClicked;
            }

            if (leaderboardManager != null)
            {
                leaderboardManager.OnLeaderboardUpdated += HandleLeaderboardUpdated;
                leaderboardManager.OnStatusChanged += HandleLeaderboardStatusChanged;
                leaderboardManager.OnPlayerNameChanged += HandlePlayerNameChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (gridManager != null)
            {
                gridManager.OnScoreChanged -= HandleScoreChanged;
                gridManager.OnComboChanged -= HandleComboChanged;
            }

            if (boardView != null)
            {
                boardView.OnBombCellClicked -= HandleBombCellClicked;
            }

            if (trayManager != null)
            {
                trayManager.OnBlockPlaced -= HandleBlockPlaced;
                trayManager.OnBombSkillDetonated -= HandleBombSkillDetonated;
                trayManager.OnBombTargetingChanged -= HandleBombTargetingChanged;
                trayManager.OnBlockDragStarted -= HandleBlockDragStarted;
                trayManager.OnBlockInvalidDrop -= HandleBlockInvalidDrop;
                trayManager.OnDeadlockDetected -= HandleDeadlockDetected;
                trayManager.OnTrayStateChanged -= HandleTrayStateChanged;
                trayManager.OnSkillActivated -= HandleSkillActivated;
            }

            if (hudManager != null)
            {
                hudManager.OnRotateSkillClicked -= HandleRotateSkillClicked;
                hudManager.OnRerollSkillClicked -= HandleRerollSkillClicked;
                hudManager.OnBombSkillClicked -= HandleBombSkillClicked;
                hudManager.OnPlayAgainClicked -= HandlePlayClickedWithSfx;
                hudManager.OnPlayFromLobbyClicked -= HandlePlayClickedWithSfx;
                hudManager.OnContinueFromLobbyClicked -= ContinueSavedGame;
                hudManager.OnReturnToLobbyClicked -= HandleReturnToLobbyClicked;
                hudManager.OnSoundToggleClicked -= HandleSoundToggleClicked;
                hudManager.OnPlayerNameSubmitted -= HandlePlayerNameSubmitted;
                hudManager.OnGameOverSubmitScoreClicked -= HandleGameOverSubmitScoreClicked;
                hudManager.OnRefreshLeaderboardClicked -= HandleRefreshLeaderboardClicked;
            }

            if (leaderboardManager != null)
            {
                leaderboardManager.OnLeaderboardUpdated -= HandleLeaderboardUpdated;
                leaderboardManager.OnStatusChanged -= HandleLeaderboardStatusChanged;
                leaderboardManager.OnPlayerNameChanged -= HandlePlayerNameChanged;
            }
        }
    }
}
