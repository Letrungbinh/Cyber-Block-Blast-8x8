#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CyberBlockBlast.Editor
{
    /// <summary>
    /// Automatically configures TextureImporter settings (Sprite 2D/UI + 9-slice borders)
    /// for all generated Cyber Neon UI art assets in Assets/_Project/Art and Resources/CyberArt.
    /// </summary>
    public sealed class CyberArtImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            bool isCyberArt = assetPath.Contains("Assets/_Project/Resources/CyberArt/") ||
                              assetPath.Contains("Assets/_Project/Art/CyberTile.png");
            if (!isCyberArt)
            {
                return;
            }

            var importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            if (assetPath.EndsWith("CyberPanelFrame.png"))
            {
                importer.spriteBorder = new Vector4(24f, 24f, 24f, 24f);
            }
            else if (assetPath.EndsWith("CyberTile.png"))
            {
                importer.spriteBorder = new Vector4(30f, 30f, 30f, 30f);
            }
            else if (assetPath.EndsWith("CyberEmptyCell.png"))
            {
                importer.spriteBorder = new Vector4(16f, 16f, 16f, 16f);
            }
        }

        private void OnPreprocessAsset()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.Contains("Assets/_Project/Resources/Fonts/"))
            {
                return;
            }

            var fontImporter = assetImporter as TrueTypeFontImporter;
            if (fontImporter != null)
            {
                // Required by optimize-text-mesh-pro for dynamic SDF font generation in Editor & WebGL builds.
                fontImporter.includeFontData = true;
            }
        }
    }
}
#endif
