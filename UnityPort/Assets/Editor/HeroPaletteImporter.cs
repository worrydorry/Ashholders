using UnityEditor;
using UnityEngine;

namespace OutpostZero.Editor
{
    internal sealed class HeroPaletteImporter : AssetPostprocessor
    {
        static readonly Color[] Shadow =
        {
            new(.18f, .19f, .38f),
            new(.29f, .22f, .44f),
            new(.29f, .22f, .48f),
            new(.14f, .25f, .42f),
            new(.20f, .20f, .44f)
        };

        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            bool gameplay = assetPath.StartsWith("Assets/Resources/Gameplay/", System.StringComparison.Ordinal);
            if (!gameplay && !assetPath.StartsWith("Assets/Resources/HeroArt/", System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = gameplay ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
        }

        void OnPostprocessTexture(Texture2D texture)
        {
            if (assetPath.StartsWith("Assets/Resources/Gameplay/", System.StringComparison.Ordinal))
            {
                var gamePixels = texture.GetPixels32();
                for (int i = 0; i < gamePixels.Length; i++)
                {
                    var pixel = gamePixels[i];
                    pixel.a = (byte)Mathf.Clamp((pixel.a - 52) * 255 / 194, 0, 255);
                    gamePixels[i] = pixel;
                }
                texture.SetPixels32(gamePixels);
                return;
            }
            const string prefix = "Assets/Resources/Original/player";
            if (!assetPath.StartsWith(prefix, System.StringComparison.Ordinal) ||
                !assetPath.EndsWith(".png", System.StringComparison.Ordinal)) return;
            string suffix = assetPath.Substring(prefix.Length, assetPath.Length - prefix.Length - 4);
            if (!int.TryParse(suffix, out int hero) || hero >= Shadow.Length || hero < 0) return;
            var pixels = texture.GetPixels32();
            var shadow = Shadow[hero];
            for (int i = 0; i < pixels.Length; i++)
            {
                var source = pixels[i];
                if (source.a == 0) continue;
                Color color = source;
                Color.RGBToHSV(color, out float hue, out float saturation, out float value);
                float brightness = Mathf.Clamp01(Mathf.Pow(value, .89f) * 1.05f);
                var grade = Color.HSVToRGB(hue, Mathf.Clamp01(saturation * 1.10f), brightness);
                grade = Color.Lerp(grade, shadow * (.52f + value), Mathf.Clamp01((.56f - value) * .55f));
                grade.a = source.a / 255f;
                pixels[i] = grade;
            }
            texture.SetPixels32(pixels);
        }
    }
}
