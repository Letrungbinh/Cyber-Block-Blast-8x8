using System;
using UnityEngine;

namespace CyberBlockBlast.Core
{
    [Serializable]
    public sealed class SavedRunSnapshot
    {
        public bool hasActiveRun;
        public int score;
        public int comboStreak;
        public int movesSinceLastClear;
        public bool[] cellOccupied;
        public int[] cellPackedRgba;
        public string[] trayShapeNames;
        public int[] trayRotations;
    }

    /// <summary>
    /// Lightweight PlayerPrefs JSON Auto-Save manager allowing players to resume an in-progress 8x8 match
    /// across Lobby visits, Editor sessions, and WebGL browser reloads.
    /// </summary>
    public static class GameSaveManager
    {
        private const string SavePrefKey = "CyberBlockBlast_SavedRun_v1";

        public static bool HasSavedRun()
        {
            if (!PlayerPrefs.HasKey(SavePrefKey))
            {
                return false;
            }

            return TryLoad(out SavedRunSnapshot snapshot) && snapshot != null && snapshot.hasActiveRun;
        }

        public static int GetSavedScore()
        {
            return TryLoad(out SavedRunSnapshot snapshot) && snapshot != null && snapshot.hasActiveRun
                ? Mathf.Max(0, snapshot.score)
                : 0;
        }

        public static void Save(SavedRunSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.hasActiveRun)
            {
                Clear();
                return;
            }

            string json = JsonUtility.ToJson(snapshot);
            PlayerPrefs.SetString(SavePrefKey, json);
            PlayerPrefs.Save();
        }

        public static bool TryLoad(out SavedRunSnapshot snapshot)
        {
            snapshot = null;
            string json = PlayerPrefs.GetString(SavePrefKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                snapshot = JsonUtility.FromJson<SavedRunSnapshot>(json);
                return snapshot != null &&
                       snapshot.hasActiveRun &&
                       snapshot.cellOccupied != null &&
                       snapshot.cellOccupied.Length == GridManager.GridSize * GridManager.GridSize;
            }
            catch
            {
                snapshot = null;
                return false;
            }
        }

        public static void Clear()
        {
            if (PlayerPrefs.HasKey(SavePrefKey))
            {
                PlayerPrefs.DeleteKey(SavePrefKey);
                PlayerPrefs.Save();
            }
        }
    }
}
