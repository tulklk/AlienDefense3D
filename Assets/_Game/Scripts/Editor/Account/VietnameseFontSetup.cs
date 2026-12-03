using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AlienDefense.EditorTools.Account
{
    /// <summary>Commander names may be Vietnamese (Google names, typed names) but Fredoka has only part of the Vietnamese
    /// alphabet: letters like U+01B0 / U+1EC5 fell back to the thin LiberationSans in the middle of a name (found on the
    /// Galactic Identity renders). This bakes the Vietnamese letters of Nunito BLACK (same rounded look, matching weight;
    /// the variable font already in the project, OFL) into a STATIC TMP asset - nothing is rasterized on the device - and
    /// registers it as Fredoka's first fallback. Outline / glow presets still apply (TMP Match Material Preset is on).
    ///
    /// Idempotent: the asset is left alone when complete and listed once.</summary>
    internal static class VietnameseFontSetup
    {
        public const string FallbackPath = "Assets/_Game/Font/Nunito-Black Vietnamese SDF.asset";
        public const string FredokaPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string NunitoPath = "Assets/_Game/Font/Nunito-VariableFont_wght.ttf";
        private const int BlackInstance = 8 << 16; // FreeType: upper 16 bits = named instance (1 ExtraLight ... 8 Black)
        private const int PointSize = 60;
        private const int Padding = 6;
        private const int AtlasSize = 1024;

        [MenuItem("AlienDefense/Setup/49. Build Vietnamese Font Fallback")]
        private static void BuildMenu() => Debug.Log(Build());

        /// <summary>Every precomposed Vietnamese letter (both cases) - names are normalized to FormC before they are stored.</summary>
        public static string VietnameseLetters()
        {
            string[] bases = { "a", "ă", "â", "e", "ê", "i", "o", "ô", "ơ", "u", "ư", "y" };
            string[] tones = { "", "̀", "́", "̉", "̃", "̣" };
            var set = new SortedSet<char> { 'đ', 'Đ' };
            foreach (string b in bases)
            {
                foreach (string t in tones)
                {
                    string c = (b + t).Normalize(NormalizationForm.FormC);
                    if (c.Length != 1 || c[0] < 128) continue;
                    set.Add(c[0]);
                    set.Add(char.ToUpperInvariant(c[0]));
                }
            }

            return new string(new List<char>(set).ToArray());
        }

        private static bool IsComplete(TMP_FontAsset font, string letters)
        {
            if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Static || font.material == null) return false;
            if (font.atlasTextures == null || font.atlasTextures.Length != 1 || font.atlasTextures[0] == null) return false;
            return font.HasCharacters(letters, out List<char> absent) || absent.Count == 0;
        }

        public static string Build()
        {
            var nunito = AssetDatabase.LoadAssetAtPath<Font>(NunitoPath);
            var fredoka = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FredokaPath);
            if (nunito == null || fredoka == null) return "[VietnameseFont] Nunito / Fredoka not found";

            string letters = VietnameseLetters();
            string missing = null;
            TMP_FontAsset baked = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackPath);
            if (!IsComplete(baked, letters))
            {
                // (destroying a TMP font asset destroys its atlas too, so a broken one is deleted as a file and baked again)
                if (baked != null) AssetDatabase.DeleteAsset(FallbackPath);
                baked = TMP_FontAsset.CreateFontAsset(Path.GetFullPath(NunitoPath), BlackInstance, PointSize, Padding,
                    GlyphRenderMode.SDFAA, AtlasSize, AtlasSize);
                if (baked == null) return "[VietnameseFont] could not load Nunito Black";
                baked.TryAddCharacters(letters, out missing);
                if (baked.atlasTextures.Length > 1) return "[VietnameseFont] atlas overflow (" + baked.atlasTextures.Length + " pages) - raise AtlasSize";
                baked.name = Path.GetFileNameWithoutExtension(FallbackPath);
                baked.atlasTextures[0].name = baked.name + " Atlas";
                baked.material.name = baked.name + " Material";
                AssetDatabase.CreateAsset(baked, FallbackPath);
                AssetDatabase.AddObjectToAsset(baked.atlasTextures[0], baked);
                AssetDatabase.AddObjectToAsset(baked.material, baked);

                // static from here on: no font file path (an absolute editor path) and no runtime rasterization
                var so = new SerializedObject(baked);
                so.FindProperty("m_SourceFontFilePath").stringValue = string.Empty;
                so.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (fredoka.fallbackFontAssetTable == null) fredoka.fallbackFontAssetTable = new List<TMP_FontAsset>();
            fredoka.fallbackFontAssetTable.RemoveAll(f => f == null || f == baked);
            fredoka.fallbackFontAssetTable.Insert(0, baked);
            EditorUtility.SetDirty(fredoka);
            EditorUtility.SetDirty(baked);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FallbackPath);
            return "[VietnameseFont] " + (letters.Length - (missing != null ? missing.Length : 0)) + "/" + letters.Length
                   + " letters baked (Nunito Black, static), first fallback of Fredoka."
                   + (string.IsNullOrEmpty(missing) ? string.Empty : " MISSING: " + missing);
        }
    }
}
