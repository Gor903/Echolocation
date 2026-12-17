using EchoLocation.Game;
using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using EchoLocation.Core;

namespace EchoLocation.EditorTools
{
    // Phase 8: every store image generated from the game's own palette and
    // ring motif (Core.WaveMath), never a hand-authored asset - regenerable
    // with one command, per tooling.md's "assets come from code".
    public static class StoreArtTool
    {
        private static readonly Color Background = new Color(0.02f, 0.02f, 0.035f, 1f); // near-black, matches in-game background
        private static readonly Color Ring = Color.white;

        private static string ArtDir => ArtifactPaths.Dir("store-art");
        private const string IconsAssetDir = "Assets/Icons";

        public static void CIBuildStoreArt()
        {
            Directory.CreateDirectory(Path.Combine(ArtDir, "screenshots"));
            Directory.CreateDirectory(IconsAssetDir);

            // Store icon: opaque, the 4-ring motif centred and cropped tight.
            var storeIcon = RingTexture(512, opaque: true, ringScale: 1f);
            WritePng(storeIcon, Path.Combine(ArtDir, "store-icon-512.png"));

            // Feature graphic: wide canvas, rings centred, generous margin.
            var feature = FeatureGraphic(1024, 500);
            WritePng(feature, Path.Combine(ArtDir, "feature-graphic-1024x500.png"));

            // Adaptive icon layers: foreground rings on a transparent layer,
            // solid background layer - both laid out inside the safe zone
            // (central ~66% of the canvas) so Android's mask never clips them.
            var adaptiveForeground = RingTexture(432, opaque: false, ringScale: 0.62f);
            var adaptiveBackground = SolidTexture(432, Background);
            string fgPath = Path.Combine(IconsAssetDir, "adaptive-foreground.png");
            string bgPath = Path.Combine(IconsAssetDir, "adaptive-background.png");
            WritePng(adaptiveForeground, fgPath);
            WritePng(adaptiveBackground, bgPath);

            // Legacy launcher icon: opaque, same crop as the store icon.
            var legacyIcon = RingTexture(512, opaque: true, ringScale: 0.9f);
            string legacyPath = Path.Combine(IconsAssetDir, "legacy-icon-512.png");
            WritePng(legacyIcon, legacyPath);

            AssetDatabase.Refresh();
            ImportAsTexture(fgPath);
            ImportAsTexture(bgPath);
            ImportAsTexture(legacyPath);

            WireIcons(fgPath, bgPath, legacyPath);

            Debug.Log("CIBuildStoreArt: store icon, feature graphic, adaptive layers and legacy icon written.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void WireIcons(string fgPath, string bgPath, string legacyPath)
        {
            var legacy = AssetDatabase.LoadAssetAtPath<Texture2D>(legacyPath);

            // The legacy/default icon API (BuildTargetGroup overload, no
            // IconKind) has been stable across many Unity versions - used
            // directly rather than reflected.
            try
            {
                int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
                var legacySet = new Texture2D[sizes.Length];
                for (int i = 0; i < sizes.Length; i++) legacySet[i] = legacy;
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, legacySet);
                Debug.Log($"CIBuildStoreArt: legacy launcher icon wired for {sizes.Length} size slot(s).");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"CIBuildStoreArt: legacy icon wiring failed ({e.Message}) - the PNG still exists at {legacyPath}, wire it by hand in Player Settings > Icon.");
            }

            // Adaptive icon layers (foreground/background) have a scripting
            // API that changed shape across Unity versions. Called through
            // reflection so an API-shape mismatch on this exact 6000.6.4f1
            // install degrades to a logged warning instead of a compile-time
            // failure that would take the rest of this phase down with it -
            // the two PNGs still exist for manual wiring either way.
            try
            {
                WireAdaptiveIconsViaReflection(fgPath, bgPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"CIBuildStoreArt: adaptive icon layer API not available/matched on this Unity version ({e.Message}). The two PNGs exist at {fgPath} and {bgPath} for manual wiring in Player Settings > Icon > Adaptive; the legacy icon above still covers launchers that don't use adaptive icons.");
            }

            AssetDatabase.SaveAssets();
        }

        private static void WireAdaptiveIconsViaReflection(string fgPath, string bgPath)
        {
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(fgPath);
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);

            var namedBuildTargetType = Type.GetType("UnityEditor.Build.NamedBuildTarget, UnityEditor");
            var iconKindType = Type.GetType("UnityEditor.AndroidPlatformIconKind, UnityEditor");
            var platformIconType = Type.GetType("UnityEditor.PlatformIcon, UnityEditor");
            if (namedBuildTargetType == null || iconKindType == null || platformIconType == null)
                throw new InvalidOperationException("adaptive icon types not found in this Unity version");

            object androidTarget = namedBuildTargetType.GetProperty("Android", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null);
            object adaptiveKind = Enum.Parse(iconKindType, "Adaptive");

            var getPlatformIcons = typeof(PlayerSettings).GetMethod("GetPlatformIcons", new[] { namedBuildTargetType, iconKindType });
            var setPlatformIcons = typeof(PlayerSettings).GetMethod("SetPlatformIcons", new[] { namedBuildTargetType, iconKindType, platformIconType.MakeArrayType() });
            if (getPlatformIcons == null || setPlatformIcons == null || androidTarget == null)
                throw new InvalidOperationException("GetPlatformIcons/SetPlatformIcons overloads not found");

            var icons = (Array)getPlatformIcons.Invoke(null, new[] { androidTarget, adaptiveKind });
            var getTextures = platformIconType.GetMethod("GetTextures");
            var setTextures = platformIconType.GetMethod("SetTextures");

            foreach (var icon in icons)
            {
                var existing = (Texture2D[])getTextures.Invoke(icon, null);
                var layers = new Texture2D[existing.Length];
                for (int i = 0; i < layers.Length; i++) layers[i] = i == 0 ? fg : bg; // 0 = foreground, 1 = background
                setTextures.Invoke(icon, new object[] { layers });
            }

            setPlatformIcons.Invoke(null, new[] { androidTarget, adaptiveKind, icons });
            Debug.Log("CIBuildStoreArt: adaptive icon foreground/background layers wired (via reflection).");
        }

        private static void ImportAsTexture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        private static Texture2D RingTexture(int size, bool opaque, float ringScale)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float cx = size / 2f, cy = size / 2f;
            float maxR = size * 0.5f * ringScale;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float u = r / maxR; // 0 at centre, 1 at the ring motif's outer edge

                    Color pixel = opaque ? Background : new Color(0, 0, 0, 0);
                    if (u <= 1f)
                    {
                        float brightness = RingBrightness(u);
                        if (brightness > 0f)
                        {
                            pixel = opaque
                                ? Color.Lerp(Background, Ring, brightness)
                                : new Color(Ring.r, Ring.g, Ring.b, brightness);
                        }
                    }
                    tex.SetPixel(x, y, pixel);
                }
            }
            tex.Apply();
            return tex;
        }

        // Four concentric strokes at the design doc's ring strengths
        // (Core.WaveMath), each with a soft Gaussian-ish profile so the
        // icon reads as "sound" rather than a bullseye.
        private static float RingBrightness(float u)
        {
            float best = 0f;
            for (int k = 0; k < 4; k++)
            {
                float ringPos = 0.35f + k * 0.16f; // spaced strokes within the 0..1 motif radius
                float dist = Mathf.Abs(u - ringPos);
                float stroke = Mathf.Clamp01(1f - dist / 0.045f);
                best = Mathf.Max(best, stroke * WaveMath.RingStrength(k));
            }
            return best;
        }

        private static Texture2D FeatureGraphic(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float cx = width / 2f, cy = height / 2f;
            float maxR = height * 0.5f * 0.85f; // rings sized to the shorter dimension

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float u = r / maxR;
                    Color pixel = Background;
                    if (u <= 1f)
                    {
                        float brightness = RingBrightness(u);
                        if (brightness > 0f) pixel = Color.Lerp(Background, Ring, brightness);
                    }
                    pixel.a = 1f; // feature graphic must be fully opaque
                    tex.SetPixel(x, y, pixel);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D SolidTexture(int size, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var opaque = new Color(color.r, color.g, color.b, 1f);
            var fill = new Color[size * size];
            for (int i = 0; i < fill.Length; i++) fill[i] = opaque;
            tex.SetPixels(fill);
            tex.Apply();
            return tex;
        }

        private static void WritePng(Texture2D tex, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
    }
}
