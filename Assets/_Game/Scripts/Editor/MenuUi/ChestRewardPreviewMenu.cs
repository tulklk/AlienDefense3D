using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.UI.Rewards;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.MenuUi
{
    /// <summary>Play-mode preview of the chest reward reveal. Reads the CONFIGURED reward tables of the LevelCatalog
    /// asset (read-only) and feeds them to ChestRewardPopupView. Never calls ObjectiveRewardService, never touches the
    /// profile: nothing is granted or saved.</summary>
    public static class ChestRewardPreviewMenu
    {
        private const string Root = "AlienDefense/UI Kit/Preview Chest Reward (Play mode)/";

        [MenuItem(Root + "Clear Chest")]
        private static void Clear() => Preview(LevelObjectiveKind.Clear, 1);

        [MenuItem(Root + "50% HP Chest")]
        private static void Hp50() => Preview(LevelObjectiveKind.Hp50, 1);

        [MenuItem(Root + "Perfect Chest")]
        private static void Perfect() => Preview(LevelObjectiveKind.Perfect, 1);

        [MenuItem(Root + "Many Rewards (layout test, Perfect)")]
        private static void Many() => Preview(LevelObjectiveKind.Perfect, 99);

        [MenuItem(Root + "Clear Chest", true)]
        [MenuItem(Root + "50% HP Chest", true)]
        [MenuItem(Root + "Perfect Chest", true)]
        [MenuItem(Root + "Many Rewards (layout test, Perfect)", true)]
        private static bool Validate() => EditorApplication.isPlaying;

        /// <param name="levels">How many catalog levels to merge (1 = the first level with chests).</param>
        public static void Preview(LevelObjectiveKind kind, int levels)
        {
            var popup = Object.FindFirstObjectByType<ChestRewardPopupView>(FindObjectsInactive.Include);
            LevelCatalog catalog = FindCatalog();
            if (popup == null || catalog == null)
            {
                Debug.LogWarning("[ChestRewardPreview] needs the MainMenu in Play mode (popup) and a LevelCatalog asset.");
                return;
            }

            var list = new List<GrantedObjectiveReward>();
            for (int i = 1; i < catalog.Count && levels > 0; i++)
            {
                LevelCatalogEntry entry = catalog.GetEntry(i);
                ObjectiveRewardBundle bundle = entry != null ? entry.GetObjectiveRewards(kind) : null;
                if (bundle == null || !bundle.HasRewards) continue;
                foreach (ObjectiveRewardEntry e in bundle.Rewards)
                {
                    if (e != null && e.Amount > 0) list.Add(new GrantedObjectiveReward(e.Kind, e.ItemId, e.Amount));
                }

                levels--;
            }

            if (levels > 50)
            {
                // layout test: also pull the other two chest kinds so the grid gets 7+ cards
                foreach (LevelObjectiveKind other in new[] { LevelObjectiveKind.Clear, LevelObjectiveKind.Hp50 })
                {
                    for (int i = 1; i < catalog.Count; i++)
                    {
                        ObjectiveRewardBundle b = catalog.GetEntry(i)?.GetObjectiveRewards(other);
                        if (b == null || !b.HasRewards) continue;
                        foreach (ObjectiveRewardEntry e in b.Rewards)
                        {
                            if (e != null && e.Amount > 0) list.Add(new GrantedObjectiveReward(e.Kind, e.ItemId, e.Amount));
                        }
                    }
                }
            }

            if (list.Count == 0)
            {
                Debug.LogWarning("[ChestRewardPreview] no configured rewards for " + kind);
                return;
            }

            popup.ShowObjectiveRewards(list, kind);
            Debug.Log("[ChestRewardPreview] previewing " + list.Count + " configured rewards of " + kind + " (nothing granted)");
        }

        private static LevelCatalog FindCatalog()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:LevelCatalog"))
            {
                var c = AssetDatabase.LoadAssetAtPath<LevelCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null && c.Count > 1) return c;
            }

            return null;
        }
    }
}
