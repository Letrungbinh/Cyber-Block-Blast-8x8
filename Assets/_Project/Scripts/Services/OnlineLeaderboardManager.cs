using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

#if UGS_LEADERBOARDS
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
#endif

namespace CyberBlockBlast.Services
{
    public enum LeaderboardBackendMode
    {
        /// <summary>
        /// Uses Unity Gaming Services (Core + Authentication + Leaderboards SDK).
        /// Requires installing UGS packages and enabling the <c>UGS_LEADERBOARDS</c> Scripting Define Symbol.
        /// </summary>
        UnityGamingServices,

        /// <summary>
        /// Uses WebGL-safe <see cref="UnityWebRequest"/> + Unity 6 <see cref="Awaitable"/> against a custom REST API.
        /// </summary>
        RestApi,

        /// <summary>
        /// Local PlayerPrefs Top 10 persistence for offline play or instant prototyping without backend setup.
        /// </summary>
        LocalOfflineFallback
    }

    [Serializable]
    public struct LeaderboardEntryData
    {
        public int Rank;
        public string PlayerId;
        public string PlayerName;
        public long Score;
        public bool IsLocalPlayer;
    }

    /// <summary>
    /// Asynchronous, WebGL-compatible Online Leaderboard service for Unity 6.
    /// Avoids <c>HttpClient</c>, <c>Task.Run</c>, and <c>Task.Delay</c> so every async call runs cleanly
    /// on the single-threaded WebGL main loop using <see cref="Awaitable"/> and <see cref="UnityWebRequest"/>.
    /// Supports Unity Gaming Services Leaderboards, custom REST APIs, and local Top 10 fallback.
    /// </summary>
    public sealed class OnlineLeaderboardManager : MonoBehaviour
    {
        public const int DefaultTopLimit = 10;
        private const int MaxPlayerNameLength = 24;
        private const string PlayerNamePrefKey = "CyberBlockBlast_PlayerName";
        private const string LocalPlayerIdPrefKey = "CyberBlockBlast_LocalPlayerId";
        private const string LocalBoardPrefKey = "CyberBlockBlast_LocalTop10_v1";

        [Header("Backend Mode")]
        [SerializeField] private LeaderboardBackendMode backendMode = LeaderboardBackendMode.RestApi;
        [SerializeField] private bool autoInitializeOnStart = true;
        [SerializeField] private bool fallbackToLocalOnError = true;

        [Header("Unity Gaming Services (UGS) Settings")]
        [SerializeField] private string ugsLeaderboardId = "cyber_block_blast_highscores";
        [SerializeField] private bool stripUgsDiscriminatorInUI = true;

        [Header("REST API Settings (WebGL-Safe UnityWebRequest)")]
        [Tooltip("Base URL without trailing slash, e.g. https://api.yourdomain.com")]
        [SerializeField] private string restBaseUrl = "";
        [SerializeField] private string submitScorePath = "/api/leaderboard/scores";
        [SerializeField] private string getTopScoresPath = "/api/leaderboard/top";
        [SerializeField] private string apiKeyHeaderName = "X-API-Key";
        [SerializeField] private string apiKeyValue = "";
        [SerializeField, Min(3)] private int requestTimeoutSeconds = 12;

        [Header("Player Defaults")]
        [SerializeField] private string defaultPlayerName = "CyberPilot";

        private readonly List<LeaderboardEntryData> _topScores = new List<LeaderboardEntryData>(DefaultTopLimit);
        private readonly StringBuilder _sanitizeBuilder = new StringBuilder(MaxPlayerNameLength);

        private string _localPlayerId;
        private string _playerName;
        private bool _isInitialized;
        private bool _isInitializing;
        private bool _isBusy;

        public bool IsInitialized => _isInitialized;
        public bool IsBusy => _isBusy;
        public LeaderboardBackendMode ActiveBackendMode => backendMode;
        public string UgsLeaderboardId => ugsLeaderboardId;
        public bool StripUgsDiscriminatorInUI => stripUgsDiscriminatorInUI;
        public string PlayerId => _localPlayerId;
        public string PlayerName => _playerName;
        public IReadOnlyList<LeaderboardEntryData> CachedTopScores => _topScores;

        public event Action<IReadOnlyList<LeaderboardEntryData>> OnLeaderboardUpdated;
        public event Action<string> OnStatusChanged;
        public event Action<string> OnPlayerNameChanged;

        private void Awake()
        {
            LoadLocalIdentity();
        }

        private async void Start()
        {
            if (!autoInitializeOnStart)
            {
                return;
            }

            try
            {
                await InitializeAsync(destroyCancellationToken);
                await FetchTopScoresAsync(DefaultTopLimit, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Object destroyed during startup; ignore cleanly.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] Startup sync skipped: {ex.Message}");
            }
        }

        /// <summary>
        /// Initializes the configured leaderboard backend (UGS Core -> Auth SignIn -> Name sync, or REST/Local).
        /// </summary>
        public async Awaitable<bool> InitializeAsync(CancellationToken ct = default)
        {
            if (_isInitialized)
            {
                return true;
            }

            if (_isInitializing)
            {
                while (_isInitializing)
                {
                    ct.ThrowIfCancellationRequested();
                    await Awaitable.NextFrameAsync(ct);
                }

                return _isInitialized;
            }

            _isInitializing = true;
            NotifyStatus("Đang kết nối bảng xếp hạng...");

            try
            {
                if (string.IsNullOrEmpty(_localPlayerId))
                {
                    LoadLocalIdentity();
                }

                switch (backendMode)
                {
                    case LeaderboardBackendMode.UnityGamingServices:
                        _isInitialized = await InitializeUgsAsync(ct);
                        break;

                    case LeaderboardBackendMode.RestApi:
                        _isInitialized = true;
                        NotifyStatus(IsRestConfigured()
                            ? "BẢNG XẾP HẠNG ONLINE"
                            : "TOP 10 NỘI BỘ");
                        break;

                    case LeaderboardBackendMode.LocalOfflineFallback:
                    default:
                        _isInitialized = true;
                        NotifyStatus("TOP 10 NỘI BỘ");
                        break;
                }

                return _isInitialized;
            }
            finally
            {
                _isInitializing = false;
            }
        }

        /// <summary>
        /// Validates, saves locally, and syncs the player's display name to the active backend.
        /// </summary>
        public async Awaitable<bool> SetPlayerNameAsync(string rawName, CancellationToken ct = default)
        {
            string sanitized = SanitizePlayerName(rawName);
            _playerName = sanitized;
            PlayerPrefs.SetString(PlayerNamePrefKey, _playerName);
            PlayerPrefs.Save();
            OnPlayerNameChanged?.Invoke(_playerName);

            if (backendMode == LeaderboardBackendMode.UnityGamingServices)
            {
                if (!_isInitialized)
                {
                    await InitializeAsync(ct);
                }

                return await SyncPlayerNameToUgsAsync(_playerName, ct);
            }

            return true;
        }

        /// <summary>
        /// Submits the player's score (typically called on Game Over) and optionally refreshes Top 10.
        /// </summary>
        public async Awaitable<bool> SubmitScoreAsync(
            long score,
            string playerNameOverride = null,
            bool refreshTopAfterSubmit = true,
            CancellationToken ct = default)
        {
            if (score <= 0)
            {
                if (refreshTopAfterSubmit)
                {
                    await FetchTopScoresAsync(DefaultTopLimit, ct);
                }

                return false;
            }

            if (!string.IsNullOrWhiteSpace(playerNameOverride))
            {
                await SetPlayerNameAsync(playerNameOverride, ct);
            }

            if (!_isInitialized)
            {
                await InitializeAsync(ct);
            }

            _isBusy = true;
            NotifyStatus("Đang gửi điểm...");

            bool submitted = false;
            try
            {
                switch (backendMode)
                {
                    case LeaderboardBackendMode.UnityGamingServices:
                        submitted = await SubmitScoreToUgsAsync(score, ct);
                        break;

                    case LeaderboardBackendMode.RestApi:
                        if (IsRestConfigured())
                        {
                            submitted = await SubmitScoreToRestAsync(score, ct);
                        }
                        break;

                    case LeaderboardBackendMode.LocalOfflineFallback:
                        submitted = SubmitScoreToLocal(score);
                        break;
                }

                if (!submitted && fallbackToLocalOnError)
                {
                    submitted = SubmitScoreToLocal(score);
                    NotifyStatus(IsRestConfigured()
                        ? "Ngoại tuyến — đã lưu Top 10 nội bộ"
                        : "Đã lưu vào Top 10 nội bộ!");
                }
                else if (submitted)
                {
                    NotifyStatus("Đã gửi điểm thành công!");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] SubmitScoreAsync failed: {ex.Message}");
                if (fallbackToLocalOnError)
                {
                    submitted = SubmitScoreToLocal(score);
                    NotifyStatus("Ngoại tuyến — đã lưu cục bộ");
                }
                else
                {
                    NotifyStatus("Gửi điểm thất bại");
                }
            }
            finally
            {
                _isBusy = false;
            }

            if (refreshTopAfterSubmit)
            {
                await FetchTopScoresAsync(DefaultTopLimit, ct);
            }

            return submitted;
        }

        /// <summary>
        /// Fetches the Top N (default 10) highest scores asynchronously and emits <see cref="OnLeaderboardUpdated"/>.
        /// </summary>
        public async Awaitable<IReadOnlyList<LeaderboardEntryData>> FetchTopScoresAsync(
            int limit = DefaultTopLimit,
            CancellationToken ct = default)
        {
            int clampedLimit = Mathf.Clamp(limit, 1, 50);

            if (!_isInitialized)
            {
                await InitializeAsync(ct);
            }

            _isBusy = true;
            NotifyStatus("Đang tải Top 10...");

            bool fetchedOnline = false;
            try
            {
                switch (backendMode)
                {
                    case LeaderboardBackendMode.UnityGamingServices:
                        fetchedOnline = await FetchTopScoresFromUgsAsync(clampedLimit, ct);
                        break;

                    case LeaderboardBackendMode.RestApi:
                        if (IsRestConfigured())
                        {
                            fetchedOnline = await FetchTopScoresFromRestAsync(clampedLimit, ct);
                        }
                        break;

                    case LeaderboardBackendMode.LocalOfflineFallback:
                        LoadTopScoresFromLocal(clampedLimit);
                        fetchedOnline = true;
                        break;
                }

                if (!fetchedOnline && fallbackToLocalOnError)
                {
                    LoadTopScoresFromLocal(clampedLimit);
                    NotifyStatus(backendMode == LeaderboardBackendMode.RestApi && !IsRestConfigured()
                        ? "TOP 10 NỘI BỘ"
                        : "TOP 10 NỘI BỘ (OFFLINE)");
                }
                else if (fetchedOnline)
                {
                    NotifyStatus(backendMode == LeaderboardBackendMode.LocalOfflineFallback
                        ? "TOP 10 NỘI BỘ"
                        : "TOP 10 TRỰC TUYẾN");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] FetchTopScoresAsync failed: {ex.Message}");
                if (fallbackToLocalOnError)
                {
                    LoadTopScoresFromLocal(clampedLimit);
                    NotifyStatus("TOP 10 NỘI BỘ (OFFLINE)");
                }
                else
                {
                    NotifyStatus("Không tải được bảng xếp hạng");
                }
            }
            finally
            {
                _isBusy = false;
            }

            OnLeaderboardUpdated?.Invoke(_topScores);
            return _topScores;
        }

        /// <summary>
        /// Cleans user-entered names to comply with both REST payloads and UGS Authentication rules
        /// (no whitespace, max length, safe characters).
        /// </summary>
        public string SanitizePlayerName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return string.IsNullOrWhiteSpace(defaultPlayerName) ? "CyberPilot" : defaultPlayerName;
            }

            string trimmed = rawName.Trim();
            _sanitizeBuilder.Clear();

            for (int i = 0; i < trimmed.Length && _sanitizeBuilder.Length < MaxPlayerNameLength; i++)
            {
                char ch = trimmed[i];
                if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
                {
                    _sanitizeBuilder.Append(ch);
                }
                else if (char.IsWhiteSpace(ch))
                {
                    // UGS UpdatePlayerNameAsync rejects whitespace; convert spaces to underscores.
                    if (_sanitizeBuilder.Length > 0 && _sanitizeBuilder[_sanitizeBuilder.Length - 1] != '_')
                    {
                        _sanitizeBuilder.Append('_');
                    }
                }
            }

            string result = _sanitizeBuilder.ToString().Trim('_');
            return string.IsNullOrEmpty(result) ? "CyberPilot" : result;
        }

        #region Unity Gaming Services (UGS) Implementation

        private async Awaitable<bool> InitializeUgsAsync(CancellationToken ct)
        {
#if UGS_LEADERBOARDS
            try
            {
                // Mandatory UGS order: 1) UnityServices.InitializeAsync -> 2) Authentication -> 3) Leaderboards.
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    await UnityServices.InitializeAsync();
                }

                ct.ThrowIfCancellationRequested();

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                ct.ThrowIfCancellationRequested();
                _localPlayerId = AuthenticationService.Instance.PlayerId;

                if (!string.IsNullOrEmpty(_playerName))
                {
                    await SyncPlayerNameToUgsAsync(_playerName, ct);
                }

                NotifyStatus("UGS Connected");
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (AuthenticationException ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] UGS Auth failed ({ex.ErrorCode}): {ex.Message}");
                NotifyStatus("UGS Auth failed");
                return false;
            }
            catch (RequestFailedException ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] UGS Request failed ({ex.ErrorCode}): {ex.Message}");
                NotifyStatus("UGS Network error");
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] UGS Init error: {ex.Message}");
                NotifyStatus("UGS Init error");
                return false;
            }
#else
            await Awaitable.NextFrameAsync(ct);
            Debug.LogWarning(
                "[OnlineLeaderboardManager] BackendMode is UnityGamingServices, but UGS_LEADERBOARDS scripting define is not enabled. " +
                "Install com.unity.services.core, com.unity.services.authentication, com.unity.services.leaderboards and enable UGS_LEADERBOARDS.");
            NotifyStatus("UGS not enabled — Local fallback");
            return false;
#endif
        }

        private async Awaitable<bool> SyncPlayerNameToUgsAsync(string sanitizedName, CancellationToken ct)
        {
#if UGS_LEADERBOARDS
            try
            {
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    return false;
                }

                await AuthenticationService.Instance.UpdatePlayerNameAsync(sanitizedName);
                ct.ThrowIfCancellationRequested();
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineLeaderboardManager] UGS UpdatePlayerNameAsync failed: {ex.Message}");
                return false;
            }
#else
            await Awaitable.NextFrameAsync(ct);
            return false;
#endif
        }

        private async Awaitable<bool> SubmitScoreToUgsAsync(long score, CancellationToken ct)
        {
#if UGS_LEADERBOARDS
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                bool ready = await InitializeUgsAsync(ct);
                if (!ready)
                {
                    return false;
                }
            }

            await LeaderboardsService.Instance.AddPlayerScoreAsync(ugsLeaderboardId, score);
            ct.ThrowIfCancellationRequested();
            return true;
#else
            await Awaitable.NextFrameAsync(ct);
            return false;
#endif
        }

        private async Awaitable<bool> FetchTopScoresFromUgsAsync(int limit, CancellationToken ct)
        {
#if UGS_LEADERBOARDS
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                bool ready = await InitializeUgsAsync(ct);
                if (!ready)
                {
                    return false;
                }
            }

            var options = new GetScoresOptions
            {
                Offset = 0,
                Limit = limit
            };

            LeaderboardScoresPage page = await LeaderboardsService.Instance.GetScoresAsync(ugsLeaderboardId, options);
            ct.ThrowIfCancellationRequested();

            _topScores.Clear();
            string currentPlayerId = AuthenticationService.Instance.PlayerId;

            if (page?.Results != null)
            {
                for (int i = 0; i < page.Results.Count; i++)
                {
                    LeaderboardEntry entry = page.Results[i];
                    string displayName = FormatUgsPlayerName(entry.PlayerName);

                    _topScores.Add(new LeaderboardEntryData
                    {
                        Rank = entry.Rank + 1, // UGS Rank is 0-based; convert to 1-based UI rank.
                        PlayerId = entry.PlayerId,
                        PlayerName = displayName,
                        Score = (long)Math.Round(entry.Score),
                        IsLocalPlayer = string.Equals(entry.PlayerId, currentPlayerId, StringComparison.Ordinal)
                    });
                }
            }

            return true;
#else
            await Awaitable.NextFrameAsync(ct);
            return false;
#endif
        }

        private string FormatUgsPlayerName(string ugsName)
        {
            if (string.IsNullOrEmpty(ugsName))
            {
                return "Anonymous";
            }

            if (!stripUgsDiscriminatorInUI)
            {
                return ugsName;
            }

            int hashIndex = ugsName.LastIndexOf('#');
            return hashIndex > 0 ? ugsName.Substring(0, hashIndex) : ugsName;
        }

        #endregion

        #region REST API Implementation (WebGL-Safe UnityWebRequest + Awaitable)

        private bool IsRestConfigured()
        {
            return !string.IsNullOrWhiteSpace(restBaseUrl);
        }

        private async Awaitable<bool> SubmitScoreToRestAsync(long score, CancellationToken ct)
        {
            string url = CombineUrl(restBaseUrl, submitScorePath);
            var payload = new RestScoreSubmitPayload
            {
                playerId = _localPlayerId,
                playerName = _playerName,
                score = score
            };

            string jsonBody = JsonUtility.ToJson(payload);
            byte[] bodyBytes = Encoding.UTF8.GetBytes(jsonBody);

            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = requestTimeoutSeconds;
                request.SetRequestHeader("Content-Type", "application/json");
                ApplyOptionalApiKeyHeader(request);

                await SendWebRequestWebGLSafeAsync(request, ct);

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[OnlineLeaderboardManager] REST POST failed ({request.responseCode}): {request.error}");
                    return false;
                }

                return true;
            }
        }

        private async Awaitable<bool> FetchTopScoresFromRestAsync(int limit, CancellationToken ct)
        {
            string baseEndpoint = CombineUrl(restBaseUrl, getTopScoresPath);
            string separator = baseEndpoint.Contains("?") ? "&" : "?";
            string url = $"{baseEndpoint}{separator}limit={limit}";

            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = requestTimeoutSeconds;
                request.SetRequestHeader("Accept", "application/json");
                ApplyOptionalApiKeyHeader(request);

                await SendWebRequestWebGLSafeAsync(request, ct);

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[OnlineLeaderboardManager] REST GET failed ({request.responseCode}): {request.error}");
                    return false;
                }

                string rawJson = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                return ParseRestTopScores(rawJson, limit);
            }
        }

        private bool ParseRestTopScores(string rawJson, int limit)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                _topScores.Clear();
                return true;
            }

            string trimmed = rawJson.Trim();
            // JsonUtility requires a root object; wrap bare JSON arrays automatically.
            string normalizedJson = trimmed.StartsWith("[", StringComparison.Ordinal)
                ? $"{{\"entries\":{trimmed}}}"
                : trimmed;

            RestLeaderboardResponse response = JsonUtility.FromJson<RestLeaderboardResponse>(normalizedJson);
            _topScores.Clear();

            if (response == null || response.entries == null)
            {
                return false;
            }

            int count = Mathf.Min(limit, response.entries.Length);
            for (int i = 0; i < count; i++)
            {
                RestLeaderboardItem item = response.entries[i];
                _topScores.Add(new LeaderboardEntryData
                {
                    Rank = item.rank > 0 ? item.rank : i + 1,
                    PlayerId = item.playerId ?? string.Empty,
                    PlayerName = string.IsNullOrWhiteSpace(item.playerName) ? "Anonymous" : item.playerName,
                    Score = item.score,
                    IsLocalPlayer = !string.IsNullOrEmpty(_localPlayerId) &&
                                    string.Equals(item.playerId, _localPlayerId, StringComparison.Ordinal)
                });
            }

            return true;
        }

        private void ApplyOptionalApiKeyHeader(UnityWebRequest request)
        {
            if (!string.IsNullOrWhiteSpace(apiKeyHeaderName) && !string.IsNullOrWhiteSpace(apiKeyValue))
            {
                request.SetRequestHeader(apiKeyHeaderName.Trim(), apiKeyValue.Trim());
            }
        }

        /// <summary>
        /// Awaits a <see cref="UnityWebRequest"/> strictly on Unity's main loop using <see cref="Awaitable.NextFrameAsync"/>.
        /// 100% compatible with single-threaded WebGL builds.
        /// </summary>
        private static async Awaitable SendWebRequestWebGLSafeAsync(UnityWebRequest request, CancellationToken ct)
        {
            UnityWebRequestAsyncOperation op = request.SendWebRequest();
            while (!op.isDone)
            {
                if (ct.IsCancellationRequested)
                {
                    request.Abort();
                    ct.ThrowIfCancellationRequested();
                }

                await Awaitable.NextFrameAsync(ct);
            }
        }

        private static string CombineUrl(string baseUrl, string path)
        {
            string trimmedBase = baseUrl.Trim().TrimEnd('/');
            string trimmedPath = string.IsNullOrWhiteSpace(path) ? string.Empty : path.Trim();
            if (!string.IsNullOrEmpty(trimmedPath) && !trimmedPath.StartsWith("/", StringComparison.Ordinal))
            {
                trimmedPath = "/" + trimmedPath;
            }

            return trimmedBase + trimmedPath;
        }

        #endregion

        #region Local Offline Fallback (PlayerPrefs Top 10)

        private bool SubmitScoreToLocal(long score)
        {
            LocalLeaderboardStore store = ReadLocalStore();
            var list = new List<RestLeaderboardItem>(store.entries != null ? store.entries.Length + 1 : 1);

            if (store.entries != null)
            {
                for (int i = 0; i < store.entries.Length; i++)
                {
                    list.Add(store.entries[i]);
                }
            }

            // Keep best score per local player ID or append new named record.
            bool updatedExisting = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].playerId, _localPlayerId, StringComparison.Ordinal) &&
                    string.Equals(list[i].playerName, _playerName, StringComparison.Ordinal))
                {
                    if (score > list[i].score)
                    {
                        RestLeaderboardItem existing = list[i];
                        existing.score = score;
                        list[i] = existing;
                    }

                    updatedExisting = true;
                    break;
                }
            }

            if (!updatedExisting)
            {
                list.Add(new RestLeaderboardItem
                {
                    playerId = _localPlayerId,
                    playerName = _playerName,
                    score = score
                });
            }

            list.Sort((a, b) => b.score.CompareTo(a.score));

            int keepCount = Mathf.Min(DefaultTopLimit, list.Count);
            var trimmed = new RestLeaderboardItem[keepCount];
            for (int i = 0; i < keepCount; i++)
            {
                RestLeaderboardItem item = list[i];
                item.rank = i + 1;
                trimmed[i] = item;
            }

            store.entries = trimmed;
            PlayerPrefs.SetString(LocalBoardPrefKey, JsonUtility.ToJson(store));
            PlayerPrefs.Save();
            return true;
        }

        private void LoadTopScoresFromLocal(int limit)
        {
            LocalLeaderboardStore store = ReadLocalStore();
            _topScores.Clear();

            if (store.entries == null)
            {
                return;
            }

            int count = Mathf.Min(limit, store.entries.Length);
            for (int i = 0; i < count; i++)
            {
                RestLeaderboardItem item = store.entries[i];
                _topScores.Add(new LeaderboardEntryData
                {
                    Rank = i + 1,
                    PlayerId = item.playerId ?? string.Empty,
                    PlayerName = string.IsNullOrWhiteSpace(item.playerName) ? "CyberPilot" : item.playerName,
                    Score = item.score,
                    IsLocalPlayer = string.Equals(item.playerId, _localPlayerId, StringComparison.Ordinal)
                });
            }
        }

        private static LocalLeaderboardStore ReadLocalStore()
        {
            string json = PlayerPrefs.GetString(LocalBoardPrefKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new LocalLeaderboardStore { entries = Array.Empty<RestLeaderboardItem>() };
            }

            LocalLeaderboardStore store = JsonUtility.FromJson<LocalLeaderboardStore>(json);
            return store ?? new LocalLeaderboardStore { entries = Array.Empty<RestLeaderboardItem>() };
        }

        #endregion

        private void LoadLocalIdentity()
        {
            _localPlayerId = PlayerPrefs.GetString(LocalPlayerIdPrefKey, string.Empty);
            if (string.IsNullOrEmpty(_localPlayerId))
            {
                _localPlayerId = Guid.NewGuid().ToString("N").Substring(0, 12);
                PlayerPrefs.SetString(LocalPlayerIdPrefKey, _localPlayerId);
            }

            string savedName = PlayerPrefs.GetString(PlayerNamePrefKey, defaultPlayerName);
            _playerName = SanitizePlayerName(savedName);
            PlayerPrefs.SetString(PlayerNamePrefKey, _playerName);
            PlayerPrefs.Save();
        }

        private void NotifyStatus(string message)
        {
            OnStatusChanged?.Invoke(message);
        }

        [Serializable]
        private struct RestScoreSubmitPayload
        {
            public string playerId;
            public string playerName;
            public long score;
        }

        [Serializable]
        private sealed class RestLeaderboardResponse
        {
            public RestLeaderboardItem[] entries;
        }

        [Serializable]
        private sealed class LocalLeaderboardStore
        {
            public RestLeaderboardItem[] entries;
        }

        [Serializable]
        private struct RestLeaderboardItem
        {
            public int rank;
            public string playerId;
            public string playerName;
            public long score;
        }
    }
}
