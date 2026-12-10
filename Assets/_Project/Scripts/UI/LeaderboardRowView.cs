using CyberBlockBlast.Services;
using TMPro;
using UnityEngine;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Reusable UI row inside the Top 10 Online Leaderboard list.
    /// Pre-instantiated once and updated in-place to avoid runtime Instantiate/Destroy churn.
    /// </summary>
    public sealed class LeaderboardRowView : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private TMP_Text rankText;
        [SerializeField] private TMP_Text playerNameText;
        [SerializeField] private TMP_Text scoreText;

        [Header("Row Theme Colors")]
        [SerializeField] private Color normalRowColor = new Color(0.10f, 0.16f, 0.34f, 0.90f);
        [SerializeField] private Color alternateRowColor = new Color(0.14f, 0.21f, 0.42f, 0.90f);
        [SerializeField] private Color localPlayerRowColor = new Color(0.05f, 0.39f, 0.56f, 0.96f);
        [SerializeField] private Color goldRankColor = new Color(1f, 0.85f, 0.08f, 1f);
        [SerializeField] private Color silverRankColor = new Color(0.84f, 0.92f, 1f, 1f);
        [SerializeField] private Color bronzeRankColor = new Color(1f, 0.56f, 0.22f, 1f);
        [SerializeField] private Color defaultRankColor = new Color(0.62f, 0.80f, 1f, 1f);

        private readonly char[] _scoreCharBuffer = new char[32];

        private void Awake()
        {
            DisableRaycasts();
        }

        public void ConfigureReferences(
            UnityEngine.UI.Image bg,
            TMP_Text rank,
            TMP_Text playerName,
            TMP_Text score)
        {
            backgroundImage = bg;
            rankText = rank;
            playerNameText = playerName;
            scoreText = score;
            DisableRaycasts();
        }

        public void Bind(in LeaderboardEntryData entry, int rowIndex)
        {
            if (rankText != null)
            {
                rankText.SetText("#{0}", entry.Rank);
                rankText.color = entry.Rank switch
                {
                    1 => goldRankColor,
                    2 => silverRankColor,
                    3 => bronzeRankColor,
                    _ => defaultRankColor
                };
            }

            if (playerNameText != null)
            {
                playerNameText.text = string.IsNullOrEmpty(entry.PlayerName) ? "Anonymous" : entry.PlayerName;
                playerNameText.color = entry.IsLocalPlayer
                    ? new Color(0f, 0.94f, 1f, 1f)
                    : Color.white;
            }

            if (scoreText != null)
            {
                SetGroupedNumber(scoreText, entry.Score, _scoreCharBuffer);
            }

            if (backgroundImage != null)
            {
                if (entry.IsLocalPlayer)
                {
                    backgroundImage.color = localPlayerRowColor;
                }
                else
                {
                    backgroundImage.color = (rowIndex & 1) == 0 ? normalRowColor : alternateRowColor;
                }
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void DisableRaycasts()
        {
            if (backgroundImage != null) backgroundImage.raycastTarget = false;
            if (rankText != null) rankText.raycastTarget = false;
            if (playerNameText != null) playerNameText.raycastTarget = false;
            if (scoreText != null) scoreText.raycastTarget = false;
        }

        private static void SetGroupedNumber(TMP_Text target, long value, char[] buffer)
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

            target.SetCharArray(buffer, pos, buffer.Length - pos);
        }
    }
}
