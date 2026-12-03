using AlienDefense.Towers;
using AlienDefense.UI.Defense;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools
{
    /// <summary>Inspector preview for TowerCardView: shows any card state on the selected card (prefab or scene
    /// instance) without Play mode. Preview changes are not saved unless you save the prefab yourself. Editor only.</summary>
    [CustomEditor(typeof(TowerCardView))]
    public sealed class TowerCardViewEditor : UnityEditor.Editor
    {
        private enum Preview
        {
            CommonUnlocked,
            RareUpgrade,
            EpicUnlocked,
            LegendaryNew,
            Selected,
            LockedCoins,
            LockedEngineer,
            EventActive,
            EventComingSoon,
            EventEnded,
        }

        private Preview _preview;
        private Sprite _picture;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview (edit mode)", EditorStyles.boldLabel);
            _preview = (Preview)EditorGUILayout.EnumPopup("State", _preview);
            _picture = (Sprite)EditorGUILayout.ObjectField("Tower picture", _picture, typeof(Sprite), false);
            if (GUILayout.Button("Show state"))
            {
                var view = (TowerCardView)target;
                if (view.Config == null)
                {
                    Debug.LogWarning("[TowerCardView] Assign a TowerCardVisualConfig first.");
                    return;
                }

                view.EditorPreview(Sample(_preview, _picture != null ? _picture : DefaultPicture()), _preview == Preview.Selected);
                SceneView.RepaintAll();
            }
        }

        private static Sprite DefaultPicture()
        {
            var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>("Assets/_Game/Data/Towers/TowerDefinition_Tower_Blaster.asset");
            return tower != null ? tower.StatsIcon : null;
        }

        private static TowerCardData Sample(Preview preview, Sprite picture)
        {
            var data = new TowerCardData
            {
                TowerId = "preview",
                DisplayName = "Plasma Cannon",
                Picture = picture,
                Rarity = TowerRarity.Common,
                Element = TowerElement.Electric,
                State = TowerCardState.Unlocked,
                Level = 4,
                UnlockSource = TowerUnlockSource.EngineerHouse,
                RequirementTitle = "ENGINEER HOUSE",
                RequirementValue = "LV. 3",
            };

            switch (preview)
            {
                case Preview.RareUpgrade:
                    data.Rarity = TowerRarity.Rare;
                    data.Element = TowerElement.Ice;
                    data.CanUpgrade = true;
                    break;
                case Preview.EpicUnlocked:
                    data.Rarity = TowerRarity.Epic;
                    data.Element = TowerElement.Void;
                    break;
                case Preview.LegendaryNew:
                    data.Rarity = TowerRarity.Legendary;
                    data.Element = TowerElement.Fire;
                    data.IsNew = true;
                    break;
                case Preview.Selected:
                    data.Rarity = TowerRarity.Rare;
                    break;
                case Preview.LockedCoins:
                    data.State = TowerCardState.Locked;
                    data.UnlockSource = TowerUnlockSource.Coins;
                    data.RequirementTitle = "UNLOCK";
                    data.RequirementValue = "200";
                    break;
                case Preview.LockedEngineer:
                    data.State = TowerCardState.Locked;
                    data.Rarity = TowerRarity.Epic;
                    break;
                case Preview.EventActive:
                    data.State = TowerCardState.EventActive;
                    data.Rarity = TowerRarity.Legendary;
                    data.Element = TowerElement.Plasma;
                    data.UnlockSource = TowerUnlockSource.Event;
                    data.RequirementTitle = "HALLOWEEN";
                    break;
                case Preview.EventComingSoon:
                    data.State = TowerCardState.ComingSoon;
                    data.UnlockSource = TowerUnlockSource.Event;
                    data.RequirementTitle = "WINTER";
                    break;
                case Preview.EventEnded:
                    data.State = TowerCardState.EventExpired;
                    data.UnlockSource = TowerUnlockSource.Event;
                    data.RequirementTitle = "SUMMER";
                    break;
            }

            return data;
        }
    }
}
