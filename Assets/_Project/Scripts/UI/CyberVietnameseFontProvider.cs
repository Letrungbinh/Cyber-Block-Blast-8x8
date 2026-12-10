using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Creates and caches a crisp Dynamic SDF <see cref="TMP_FontAsset"/> from
    /// <c>Resources/Fonts/CyberVN_Bold</c> with 10% padding/sampling ratio (8 / 80) and 1024x1024 atlas
    /// so full Vietnamese Unicode diacritics render sharply across Editor and WebGL with zero tofu boxes.
    /// </summary>
    public static class CyberVietnameseFontProvider
    {
        private const string FontResourcePath = "Fonts/CyberVN_Bold";
        private static TMP_FontAsset _vietnameseFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _vietnameseFont = null;
        }

        public static TMP_FontAsset GetFont()
        {
            if (_vietnameseFont != null)
            {
                return _vietnameseFont;
            }

            Font sourceFont = Resources.Load<Font>(FontResourcePath);
            if (sourceFont != null)
            {
                _vietnameseFont = TMP_FontAsset.CreateFontAsset(
                    sourceFont,
                    samplingPointSize: 80,
                    atlasPadding: 8,
                    renderMode: GlyphRenderMode.SDFAA,
                    atlasWidth: 1024,
                    atlasHeight: 1024,
                    atlasPopulationMode: AtlasPopulationMode.Dynamic,
                    enableMultiAtlasSupport: true);

                if (_vietnameseFont != null)
                {
                    _vietnameseFont.name = "CyberVN_Bold_DynamicSDF";
                    RegisterAsGlobalFallback(_vietnameseFont);
                    return _vietnameseFont;
                }
            }

            return TMP_Settings.defaultFontAsset;
        }

        /// <summary>
        /// Applies the Vietnamese Dynamic SDF font asset to every <see cref="TMP_Text"/> under <paramref name="root"/>.
        /// </summary>
        public static void ApplyToHierarchy(Transform root)
        {
            if (root == null)
            {
                return;
            }

            TMP_FontAsset font = GetFont();
            if (font == null)
            {
                return;
            }

            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].font != font)
                {
                    texts[i].font = font;
                }
            }
        }

        private static void RegisterAsGlobalFallback(TMP_FontAsset vnFont)
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null)
            {
                return;
            }

            for (int i = fallbacks.Count - 1; i >= 0; i--)
            {
                if (fallbacks[i] == null || fallbacks[i] == vnFont)
                {
                    fallbacks.RemoveAt(i);
                }
            }

            fallbacks.Insert(0, vnFont);
        }
    }
}
