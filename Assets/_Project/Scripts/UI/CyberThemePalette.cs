using TMPro;
using UnityEngine;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Centralized Cyber Arcade Synthwave Neon design token palette for uGUI and TextMeshPro.
    /// Keeps every panel, neon rim, button state, gradient, and board socket harmonically consistent.
    /// </summary>
    public static class CyberThemePalette
    {
        // Core Neon Accents
        public static readonly Color NeonCyan = Hex("#00F5FF");
        public static readonly Color NeonIce = Hex("#9BF6FF");
        public static readonly Color NeonMagenta = Hex("#FF2A85");
        public static readonly Color NeonPinkLight = Hex("#FF7AC6");
        public static readonly Color NeonGold = Hex("#FFD60A");
        public static readonly Color NeonAmber = Hex("#FF9E00");
        public static readonly Color NeonLime = Hex("#2BFF6E");
        public static readonly Color NeonViolet = Hex("#B54CFF");
        public static readonly Color NeonBlue = Hex("#2D8CFF");
        public static readonly Color NeonCoral = Hex("#FF3B5C");

        // Layered Glass Surfaces (Deep Indigo / Sapphire / Cosmic Violet family)
        public static readonly Color DeepSpaceBg = Hex("#0B1029");
        public static readonly Color TopHudSurface = Hex("#141F48", 0.90f);
        public static readonly Color BoardFrameSurface = Hex("#101A3B", 0.95f);
        public static readonly Color BottomTraySurface = Hex("#181740", 0.92f);
        public static readonly Color ModalCardSurface = Hex("#141B40", 0.97f);
        public static readonly Color LeaderboardSurface = Hex("#10183A", 0.97f);
        public static readonly Color InputSurface = Hex("#0A1026", 0.98f);
        public static readonly Color ModalBackdropDim = Hex("#050816", 0.84f);

        // 8x8 Recessed Empty Cell Checkerboard Pair
        public static readonly Color EmptyCellEven = Hex("#17254E", 0.94f);
        public static readonly Color EmptyCellOdd = Hex("#1D2E5E", 0.94f);

        // Text Hierarchy
        public static readonly Color TextPrimary = Color.white;
        public static readonly Color TextSecondary = Hex("#9DB4DE");
        public static readonly Color TextDarkOnBright = Hex("#070B18");

        // Interactive Button Tints (Normal / Hover / Pressed / Disabled)
        public static readonly Color RotateNormal = Hex("#0C5B7A");
        public static readonly Color RotateHover = Hex("#1283AD");
        public static readonly Color RotatePressed = Hex("#083D54");
        public static readonly Color RotateDisabled = Hex("#1A2640", 0.72f);

        public static readonly Color RerollNormal = Hex("#7A1652");
        public static readonly Color RerollHover = Hex("#B31E77");
        public static readonly Color RerollPressed = Hex("#520D37");
        public static readonly Color RerollDisabled = Hex("#261B38", 0.72f);

        public static readonly Color Top10Normal = Hex("#243A73");
        public static readonly Color Top10Hover = Hex("#31519E");
        public static readonly Color Top10Pressed = Hex("#192952");

        public static readonly Color PlayAgainNormal = Hex("#1EE86B");
        public static readonly Color PlayAgainHover = Hex("#52FF94");
        public static readonly Color PlayAgainPressed = Hex("#12B550");

        public static readonly Color SubmitNormal = Hex("#00B4D8");
        public static readonly Color SubmitHover = Hex("#38D9F5");
        public static readonly Color SubmitPressed = Hex("#00829E");

        // Rich TMP Vertex Gradients
        public static readonly VertexGradient TitleGradient = new VertexGradient(
            Hex("#4DF8FF"),
            Hex("#00E5FF"),
            Hex("#FF52B4"),
            Hex("#C77DFF"));

        public static readonly VertexGradient ScoreGradient = new VertexGradient(
            Color.white,
            Color.white,
            Hex("#7AEFFF"),
            Hex("#3AD8FF"));

        public static readonly VertexGradient BestGradient = new VertexGradient(
            Hex("#FFF6BD"),
            Hex("#FFE566"),
            Hex("#FFAE00"),
            Hex("#FF8800"));

        public static readonly VertexGradient GameOverGradient = new VertexGradient(
            Hex("#FF66B3"),
            Hex("#FF2A85"),
            Hex("#FF3B5C"),
            Hex("#B5179E"));

        public static UnityEngine.UI.ColorBlock CreateButtonColorBlock(
            Color normal,
            Color highlighted,
            Color pressed,
            Color disabled)
        {
            var cb = UnityEngine.UI.ColorBlock.defaultColorBlock;
            cb.normalColor = normal;
            cb.highlightedColor = highlighted;
            cb.selectedColor = highlighted;
            cb.pressedColor = pressed;
            cb.disabledColor = disabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.12f;
            return cb;
        }

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color color))
            {
                color.a = alpha;
                return color;
            }

            return new Color(1f, 1f, 1f, alpha);
        }
    }
}
