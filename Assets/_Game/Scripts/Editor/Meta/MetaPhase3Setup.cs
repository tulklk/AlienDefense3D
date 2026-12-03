using System;
using System.Collections.Generic;
using System.Text;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Meta.Evolution;
using AlienDefense.Meta.Modifiers;
using AlienDefense.Player;
using AlienDefense.UI.Inventory;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Research;
using AlienDefense.UI.UfoEvolution;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using P2 = AlienDefense.EditorTools.MetaSetup.MetaPhase2Setup;

namespace AlienDefense.EditorTools.MetaSetup
{
    /// <summary>Phase 3 of the meta roadmap (UFO Evolution). Re-runnable: assets are updated in place (same GUIDs),
    /// the panel in MainMenu is rebuilt.
    ///
    /// Creates: stage icons, accent parts (ring mesh, materials, 5 accent prefabs), 6 UfoEvolutionData
    /// (MK-I -> MK-II -> MK-III -> Hunter / Collector / Warship), UfoEvolutionCatalog, Move Speed / Boss Damage caps on
    /// MetaContentCatalog, UfoEvolutionVisual on UFO_Player and the menu preview UFO, the UFO Evolution panel and the
    /// EVOLVE button in MainMenu's Inventory, and the MenuShellPresenter reference.</summary>
    public static class MetaPhase3Setup
    {
        private const string EvolutionFolder = "Assets/_Game/Data/Meta/Evolution";
        private const string CatalogPath = EvolutionFolder + "/UfoEvolutionCatalog.asset";
        private const string AccentFolder = "Assets/_Game/Prefabs/Player/Evolution";
        private const string IconFolder = "Assets/_Game/Art/UI/MetaResources";
        private const string UfoPlayerPath = "Assets/_Game/Prefabs/Player/UFO_Player.prefab";
        private const string UfoPreviewPrefabPath = "Assets/_Game/Prefabs/UI/Profile/UFO_ProfilePreview.prefab";
        private const string MainMenuPath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string PanelSpritePath = "Assets/_Game/Art/Sprite/Minimap/T_MinimapPanel.png";
        private const string CloseSpritePath = "Assets/_Game/Art/Sprite/Play/PausePanel/closebtn.png";
        private const string CoinSpritePath = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";

        private static readonly Color PanelWhite = P2.Hex("F2F6FC");
        private static readonly Color HeaderBlue = P2.Hex("2F6FD6");
        private static readonly Color SectionBlue = P2.Hex("DCE8FA");
        private static readonly Color TextDark = P2.Hex("24324A");
        private static readonly Color ButtonBlue = P2.Hex("3B82F6");
        private static readonly Color Green = new Color(0.30f, 0.78f, 0.27f);

        private static readonly (MetaStat stat, float cap)[] NewCaps =
        {
            (MetaStat.MoveSpeed, 0.3f),
            (MetaStat.BossDamage, 0.5f),
        };

        private struct EvoSpec
        {
            public string Id, Name, Description, Icon, Accent, Previous, SkillName, SkillText;
            public UfoEvolutionBranch Branch;
            public int Tier, Level, Coins;
            public float Scale;
            public EvolutionCost[] Costs;
            public StatModifier[] Modifiers;
        }

        private static EvolutionCost C(string item, int amount) => new EvolutionCost { ItemId = item, Amount = amount };

        private static StatModifier M(MetaStat stat, float value) => new StatModifier(stat, ModifierOp.PercentAdd, value);

        /// <summary>Placeholder economy (see ALIEN_DEFENSE_META_ROADMAP.md, Phase 3): a first win (~3,000 XP) reaches
        /// player Lv 3, ~4 wins Lv 6, ~9 wins Lv 10.</summary>
        private static EvoSpec[] Specs() => new[]
        {
            new EvoSpec
            {
                Id = "ufo_mk1", Name = "MK-I Saucer", Description = "The starting UFO. Evolve it to unlock permanent bonuses.",
                Icon = "evo_mk1", Branch = UfoEvolutionBranch.Core, Tier = 1, Level = 1, Scale = 1f,
                Costs = Array.Empty<EvolutionCost>(), Modifiers = Array.Empty<StatModifier>(),
            },
            new EvoSpec
            {
                Id = "ufo_mk2", Name = "MK-II Scout", Description = "Tuned beam emitters and a glowing rim ring.",
                Icon = "evo_mk2", Accent = "Accent_MK2", Previous = "ufo_mk1", Branch = UfoEvolutionBranch.Core, Tier = 2,
                Level = 3, Coins = 2000, Scale = 1.06f,
                Costs = new[] { C("zombie_dna", 150), C("scrap", 20) },
                Modifiers = new[] { M(MetaStat.CaptureSpeed, 0.05f), M(MetaStat.BeamRadius, 0.05f) },
            },
            new EvoSpec
            {
                Id = "ufo_mk3", Name = "MK-III Cruiser", Description = "Twin rings, stabiliser fins and a faster hull.",
                Icon = "evo_mk3", Accent = "Accent_MK3", Previous = "ufo_mk2", Branch = UfoEvolutionBranch.Core, Tier = 3,
                Level = 6, Coins = 6000, Scale = 1.12f,
                Costs = new[] { C("zombie_dna", 400), C("mutant_dna", 10), C("scrap", 60) },
                Modifiers = new[] { M(MetaStat.CaptureSpeed, 0.05f), M(MetaStat.BeamRadius, 0.05f), M(MetaStat.MoveSpeed, 0.05f) },
            },
            new EvoSpec
            {
                Id = "ufo_hunter", Name = "Hunter", Description = "Fast predator built to chase down big targets.",
                Icon = "evo_hunter", Accent = "Accent_Hunter", Previous = "ufo_mk3", Branch = UfoEvolutionBranch.Hunter, Tier = 4,
                Level = 10, Coins = 12000, Scale = 1.18f,
                Costs = new[] { C("zombie_dna", 800), C("mutant_dna", 25), C("boss_core", 2) },
                Modifiers = new[] { M(MetaStat.CaptureSpeed, 0.15f), M(MetaStat.MoveSpeed, 0.10f), M(MetaStat.BossDamage, 0.10f) },
                SkillName = "Overcharged Beam", SkillText = "the beam pulls twice as fast for a few seconds.",
            },
            new EvoSpec
            {
                Id = "ufo_collector", Name = "Collector", Description = "Harvester hull: more of everything the beam brings home.",
                Icon = "evo_collector", Accent = "Accent_Collector", Previous = "ufo_mk3", Branch = UfoEvolutionBranch.Collector, Tier = 4,
                Level = 10, Coins = 12000, Scale = 1.18f,
                Costs = new[] { C("zombie_dna", 800), C("bio_sample", 40), C("scrap", 120) },
                Modifiers = new[]
                {
                    M(MetaStat.DnaYield, 0.15f), M(MetaStat.ScrapYield, 0.15f), M(MetaStat.BioSampleYield, 0.15f), M(MetaStat.CoinBonus, 0.10f),
                },
                SkillName = "Magnetic Harvest", SkillText = "pulls every drop and prop in a wide circle at once.",
            },
            new EvoSpec
            {
                Id = "ufo_warship", Name = "Warship", Description = "Armoured gunship that commands the towers.",
                Icon = "evo_warship", Accent = "Accent_Warship", Previous = "ufo_mk3", Branch = UfoEvolutionBranch.Warship, Tier = 4,
                Level = 10, Coins = 12000, Scale = 1.18f,
                Costs = new[] { C("zombie_dna", 800), C("boss_core", 2), C("scrap", 150) },
                Modifiers = new[] { M(MetaStat.TowerDamage, 0.10f), M(MetaStat.BossDamage, 0.15f) },
                SkillName = "Orbital Strike", SkillText = "calls a strike that hits every enemy in an area.",
            },
        };

        [MenuItem("AlienDefense/Meta/3. Setup UFO Evolution (Phase 3)")]
        public static void Run()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[MetaPhase3Setup] Exit Play mode first.");
                return;
            }

            var report = new StringBuilder("[MetaPhase3Setup]\n");
            P2.EnsureFolder(EvolutionFolder);
            P2.EnsureFolder(AccentFolder);

            Dictionary<string, Sprite> icons = PaintIcons();
            Dictionary<string, GameObject> accents = BuildAccents();
            report.AppendLine("Accents: " + accents.Count);

            EvoSpec[] specs = Specs();
            var evolutions = new Dictionary<string, UfoEvolutionData>();
            foreach (EvoSpec spec in specs)
            {
                evolutions[spec.Id] = P2.LoadOrCreate<UfoEvolutionData>($"{EvolutionFolder}/UfoEvolution_{spec.Id}.asset");
            }

            var ordered = new UfoEvolutionData[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                EvoSpec s = specs[i];
                UfoEvolutionData data = evolutions[s.Id];
                data.EditorSetup(s.Id, s.Name, s.Description, icons.TryGetValue(s.Icon, out Sprite icon) ? icon : null, s.Branch, s.Tier,
                    s.Previous != null ? evolutions[s.Previous] : null, s.Level, s.Costs, s.Coins, s.Modifiers,
                    s.Accent != null && accents.TryGetValue(s.Accent, out GameObject accent) ? accent : null, s.Scale,
                    s.SkillName, s.SkillText);
                EditorUtility.SetDirty(data);
                ordered[i] = data;
            }

            UfoEvolutionCatalog catalog = P2.LoadOrCreate<UfoEvolutionCatalog>(CatalogPath);
            catalog.EditorSetup(ordered, evolutions["ufo_mk1"]);
            EditorUtility.SetDirty(catalog);
            report.AppendLine("Catalog: " + ordered.Length + " stages");
            report.AppendLine("Meta content: " + WireMetaContent(catalog));
            AssetDatabase.SaveAssets();

            report.AppendLine("UFO_Player: " + AddVisual(UfoPlayerPath, "ufo"));
            report.AppendLine("UFO_ProfilePreview prefab: " + AddVisual(UfoPreviewPrefabPath, null));
            report.AppendLine("MainMenu: " + BuildMainMenu());
            AssetDatabase.SaveAssets();
            report.AppendLine(Validate());
            Debug.Log(report.ToString());
        }

        // ------------------------------------------------------------------ data

        private static string WireMetaContent(UfoEvolutionCatalog catalog)
        {
            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaPhase1Setup.MetaContentPath);
            if (content == null)
            {
                return "MISSING MetaContentCatalog - run 1. Setup Battle Loot first";
            }

            var so = new SerializedObject(content);
            so.FindProperty("_ufoEvolution").objectReferenceValue = catalog;
            SerializedProperty caps = so.FindProperty("_statCaps");
            foreach ((MetaStat stat, float cap) in NewCaps)
            {
                int index = -1;
                for (int i = 0; i < caps.arraySize; i++)
                {
                    if (caps.GetArrayElementAtIndex(i).FindPropertyRelative("Stat").intValue == (int)stat)
                    {
                        index = i;
                    }
                }

                if (index < 0)
                {
                    index = caps.arraySize;
                    caps.arraySize++;
                }

                caps.GetArrayElementAtIndex(index).FindPropertyRelative("Stat").intValue = (int)stat;
                caps.GetArrayElementAtIndex(index).FindPropertyRelative("MaxPercentBonus").floatValue = cap;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(content);
            return "evolution catalog + caps (" + caps.arraySize + " stats capped)";
        }

        private static Dictionary<string, Sprite> PaintIcons()
        {
            return new Dictionary<string, Sprite>
            {
                ["evo_mk1"] = MetaIconPainter.Paint(IconFolder + "/Icon_evo_mk1.png", P2.Hex("5FD06A"), P2.Hex("1E5C2A"), (x, y) => Ranked(x, y, 1)),
                ["evo_mk2"] = MetaIconPainter.Paint(IconFolder + "/Icon_evo_mk2.png", P2.Hex("4FC3F7"), P2.Hex("14507A"), (x, y) => Ranked(x, y, 2)),
                ["evo_mk3"] = MetaIconPainter.Paint(IconFolder + "/Icon_evo_mk3.png", P2.Hex("6D8CFF"), P2.Hex("22307A"), (x, y) => Ranked(x, y, 3)),
                ["evo_hunter"] = MetaIconPainter.Paint(IconFolder + "/Icon_evo_hunter.png", P2.Hex("FF6B5C"), P2.Hex("7A1E18"), Hunter),
                ["evo_collector"] = MetaIconPainter.Paint(IconFolder + "/Icon_evo_collector.png", P2.Hex("FFC845"), P2.Hex("7A5210"), Collector),
                ["evo_warship"] = MetaIconPainter.Paint(IconFolder + "/Icon_evo_warship.png", P2.Hex("9AA7C0"), P2.Hex("2C3448"), Warship),
            };
        }

        /// <summary>Saucer seen from the side (dish + dome), higher up in the badge.</summary>
        private static float Saucer(float x, float y)
        {
            float dish = (Mathf.Sqrt(x * x / (0.56f * 0.56f) + (y - 0.18f) * (y - 0.18f) / (0.16f * 0.16f)) - 1f) * 0.16f;
            float dome = Mathf.Max(Mathf.Sqrt(x * x + (y - 0.28f) * (y - 0.28f)) - 0.22f, 0.22f - y);
            return Mathf.Min(dish, dome);
        }

        /// <summary>Saucer + 1-3 rank chevrons under it.</summary>
        private static float Ranked(float x, float y, int rank)
        {
            float d = Saucer(x, y);
            for (int i = 0; i < rank; i++)
            {
                float cy = -0.12f - i * 0.17f;
                float chevron = Mathf.Max(Mathf.Abs(y - cy + Mathf.Abs(x) * 0.55f) - 0.045f, Mathf.Abs(x) - 0.3f);
                d = Mathf.Min(d, chevron);
            }

            return d;
        }

        private static float Hunter(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + (y + 0.36f) * (y + 0.36f));
            float ring = Mathf.Abs(r - 0.2f) - 0.045f;
            float barH = Mathf.Max(Mathf.Abs(y + 0.36f) - 0.035f, Mathf.Abs(x) - 0.32f);
            float barV = Mathf.Max(Mathf.Abs(x) - 0.035f, Mathf.Abs(y + 0.36f) - 0.32f);
            float cross = Mathf.Max(Mathf.Min(barH, barV), 0.09f - r);
            return Mathf.Min(Saucer(x, y), Mathf.Min(ring, cross));
        }

        private static float Collector(float x, float y)
        {
            float cy = -0.34f;
            float r = Mathf.Sqrt(x * x + (y - cy) * (y - cy));
            float arc = Mathf.Max(Mathf.Abs(r - 0.2f) - 0.06f, y - cy);
            float legs = Mathf.Max(Mathf.Abs(Mathf.Abs(x) - 0.2f) - 0.06f, Mathf.Max(y - (cy + 0.14f), cy - y));
            return Mathf.Min(Saucer(x, y), Mathf.Min(arc, legs));
        }

        private static float Warship(float x, float y)
        {
            float barrel = Mathf.Max(Mathf.Abs(Mathf.Abs(x) - 0.28f) - 0.055f, Mathf.Max(y - 0.1f, -0.62f - y));
            float plate = Mathf.Max(Mathf.Abs(x) - 0.12f, Mathf.Max(y - 0.05f, -0.34f - y));
            return Mathf.Min(Saucer(x, y), Mathf.Min(barrel, plate));
        }

        // ------------------------------------------------------------------ accents

        /// <summary>Accent prefabs in "UFO radius" units (rim = 1, centred on the hull). No colliders, no shadows.</summary>
        private static Dictionary<string, GameObject> BuildAccents()
        {
            UnityEngine.Mesh ring = RingMesh(AccentFolder + "/Mesh_EvolutionRing.asset");
            UnityEngine.Mesh sphere = Resources.GetBuiltinResource<UnityEngine.Mesh>("Sphere.fbx");
            UnityEngine.Mesh cube = Resources.GetBuiltinResource<UnityEngine.Mesh>("Cube.fbx");
            UnityEngine.Mesh cylinder = Resources.GetBuiltinResource<UnityEngine.Mesh>("Cylinder.fbx");

            Material glow = LitMaterial("Mat_Evo_BeamGlow", new Color(0.35f, 1f, 0.5f), 0.1f, 0.8f, new Color(0.3f, 1f, 0.45f) * 1.6f);
            Material metal = LitMaterial("Mat_Evo_Metal", new Color(0.78f, 0.82f, 0.88f), 0.7f, 0.75f, Color.black);
            Material red = LitMaterial("Mat_Evo_HunterRed", new Color(1f, 0.32f, 0.25f), 0.2f, 0.8f, new Color(1f, 0.25f, 0.18f) * 1.4f);
            Material gold = LitMaterial("Mat_Evo_CollectorGold", new Color(1f, 0.8f, 0.3f), 0.8f, 0.8f, new Color(1f, 0.7f, 0.15f) * 0.9f);
            Material steel = LitMaterial("Mat_Evo_WarshipSteel", new Color(0.3f, 0.33f, 0.4f), 0.8f, 0.6f, Color.black);
            Material orange = LitMaterial("Mat_Evo_WarshipGlow", new Color(1f, 0.6f, 0.2f), 0.1f, 0.8f, new Color(1f, 0.5f, 0.1f) * 1.5f);

            var result = new Dictionary<string, GameObject>();

            result["Accent_MK2"] = SaveAccent("Accent_MK2", root =>
            {
                Part(root, "RimBand", ring, glow, new Vector3(0f, 0f, 0f), Quaternion.identity, Vector3.one * 1.06f);
                Radial(root, "Pod", sphere, glow, 3, 0.72f, 0.16f, 0f, Vector3.one * 0.09f);
            });

            result["Accent_MK3"] = SaveAccent("Accent_MK3", root =>
            {
                Part(root, "RimBand", ring, glow, Vector3.zero, Quaternion.identity, Vector3.one * 1.08f);
                Part(root, "UpperBand", ring, metal, new Vector3(0f, 0.2f, 0f), Quaternion.identity, Vector3.one * 0.64f);
                Radial(root, "Fin", cube, metal, 4, 0.98f, 0f, 45f, new Vector3(0.3f, 0.05f, 0.12f));
                Radial(root, "Pod", sphere, glow, 4, 0.72f, 0.16f, 0f, Vector3.one * 0.09f);
            });

            result["Accent_Hunter"] = SaveAccent("Accent_Hunter", root =>
            {
                Part(root, "RimBand", ring, glow, Vector3.zero, Quaternion.identity, Vector3.one * 1.08f);
                Part(root, "HunterBand", ring, red, new Vector3(0f, 0.2f, 0f), Quaternion.identity, Vector3.one * 0.66f);
                Radial(root, "Blade", cube, metal, 3, 1.12f, 0f, 30f, new Vector3(0.48f, 0.04f, 0.13f));
                Radial(root, "BladeTip", sphere, red, 3, 1.36f, 0f, 0f, Vector3.one * 0.1f);
            });

            result["Accent_Collector"] = SaveAccent("Accent_Collector", root =>
            {
                Part(root, "RimBand", ring, glow, Vector3.zero, Quaternion.identity, Vector3.one * 1.08f);
                Part(root, "GoldBand", ring, gold, new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.one * 1.2f);
                Part(root, "LowerBand", ring, gold, new Vector3(0f, -0.22f, 0f), Quaternion.identity, Vector3.one * 0.62f);
                Radial(root, "Magnet", cylinder, gold, 4, 0.5f, -0.3f, 0f, new Vector3(0.09f, 0.12f, 0.09f));
            });

            result["Accent_Warship"] = SaveAccent("Accent_Warship", root =>
            {
                Part(root, "RimBand", ring, glow, Vector3.zero, Quaternion.identity, Vector3.one * 1.08f);
                Radial(root, "Armour", cube, steel, 6, 0.92f, 0.04f, 0f, new Vector3(0.12f, 0.12f, 0.34f));
                Quaternion forward = Quaternion.Euler(90f, 0f, 0f);
                Part(root, "CannonL", cylinder, steel, new Vector3(-0.42f, 0.24f, 0.55f), forward, new Vector3(0.1f, 0.32f, 0.1f));
                Part(root, "CannonR", cylinder, steel, new Vector3(0.42f, 0.24f, 0.55f), forward, new Vector3(0.1f, 0.32f, 0.1f));
                Part(root, "MuzzleL", sphere, orange, new Vector3(-0.42f, 0.24f, 0.88f), Quaternion.identity, Vector3.one * 0.1f);
                Part(root, "MuzzleR", sphere, orange, new Vector3(0.42f, 0.24f, 0.88f), Quaternion.identity, Vector3.one * 0.1f);
            });

            return result;
        }

        private static GameObject SaveAccent(string name, Action<Transform> build)
        {
            var root = new GameObject(name);
            try
            {
                build(root.transform);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{AccentFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Part(Transform parent, string name, UnityEngine.Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary><paramref name="count"/> copies around the Y axis, each pointing outwards (+X = radial).</summary>
        private static void Radial(Transform parent, string name, UnityEngine.Mesh mesh, Material material, int count, float radius, float height,
            float yawOffset, Vector3 scale)
        {
            for (int i = 0; i < count; i++)
            {
                float yaw = yawOffset + i * 360f / count;
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector3 position = rotation * new Vector3(radius, height, 0f);
                Part(parent, name + i, mesh, material, position, rotation, scale);
            }
        }

        private static Material LitMaterial(string name, Color baseColor, float metallic, float smoothness, Color emission)
        {
            string path = $"{AccentFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            bool emissive = emission.maxColorComponent > 0f;
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Torus in the XZ plane: radius 1, tube 0.045, 48 x 8 segments (~400 triangles x 2).</summary>
        private static UnityEngine.Mesh RingMesh(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
            if (mesh == null)
            {
                mesh = new UnityEngine.Mesh { name = "EvolutionRing" };
                AssetDatabase.CreateAsset(mesh, path);
            }

            const int segments = 48;
            const int sides = 8;
            const float tube = 0.045f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float a = s * Mathf.PI * 2f / segments;
                var center = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int t = 0; t <= sides; t++)
                {
                    float b = t * Mathf.PI * 2f / sides;
                    Vector3 normal = center * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    vertices.Add(center + normal * tube);
                    normals.Add(normal);
                }
            }

            for (int s = 0; s < segments; s++)
            {
                for (int t = 0; t < sides; t++)
                {
                    int i0 = s * (sides + 1) + t;
                    int i1 = i0 + sides + 1;
                    triangles.Add(i0);
                    triangles.Add(i0 + 1);
                    triangles.Add(i1);
                    triangles.Add(i1);
                    triangles.Add(i0 + 1);
                    triangles.Add(i1 + 1);
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ------------------------------------------------------------------ prefabs / scene

        /// <param name="modelChild">Child holding the visible body; null = the prefab root itself.</param>
        private static string AddVisual(string prefabPath, string modelChild)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                return "not found (skipped)";
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform model = modelChild != null ? contents.transform.Find(modelChild) : contents.transform;
                if (model == null)
                {
                    return $"child '{modelChild}' not found";
                }

                UfoEvolutionVisual visual = contents.GetComponent<UfoEvolutionVisual>();
                if (visual == null)
                {
                    visual = contents.AddComponent<UfoEvolutionVisual>();
                }

                var so = new SerializedObject(visual);
                so.FindProperty("_modelRoot").objectReferenceValue = model;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                return "UfoEvolutionVisual (model root " + model.name + ")";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static string BuildMainMenu()
        {
            Scene scene = SceneManager.GetSceneByPath(MainMenuPath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
            }

            try
            {
                InventoryScreenPresenter inventory = null;
                MenuShellPresenter shell = null;
                ResearchPanelPresenter research = null;
                Transform previewUfo = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    inventory = inventory != null ? inventory : root.GetComponentInChildren<InventoryScreenPresenter>(true);
                    shell = shell != null ? shell : root.GetComponentInChildren<MenuShellPresenter>(true);
                    research = research != null ? research : root.GetComponentInChildren<ResearchPanelPresenter>(true);
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "UFO_ProfilePreview")
                        {
                            previewUfo = t;
                        }
                    }
                }

                if (inventory == null || shell == null)
                {
                    return "InventoryScreenPresenter / MenuShellPresenter not found";
                }

                var report = new StringBuilder();

                // The menu preview UFO (scene copy) needs the visual too, with itself as the model root.
                if (previewUfo != null)
                {
                    UfoEvolutionVisual visual = previewUfo.GetComponent<UfoEvolutionVisual>();
                    if (visual == null)
                    {
                        visual = previewUfo.gameObject.AddComponent<UfoEvolutionVisual>();
                    }

                    var vso = new SerializedObject(visual);
                    vso.FindProperty("_modelRoot").objectReferenceValue = previewUfo;
                    vso.ApplyModifiedPropertiesWithoutUndo();
                    report.Append("preview visual ok; ");
                }
                else
                {
                    report.Append("preview UFO NOT FOUND; ");
                }

                var inventorySo = new SerializedObject(inventory);
                Object preview = inventorySo.FindProperty("_ufoPreview").objectReferenceValue;
                InventoryScreenView inventoryView = inventorySo.FindProperty("_view").objectReferenceValue as InventoryScreenView;
                RawImage inventoryImage = inventoryView != null ? inventoryView.UfoPreview : null;

                Transform host = inventory.transform;
                Transform old = host.Find("UfoEvolutionPanel");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                Transform area = inventoryImage != null ? inventoryImage.transform.parent : host;
                Transform oldOpener = area.Find("EvolveButton");
                if (oldOpener != null)
                {
                    Object.DestroyImmediate(oldOpener.gameObject);
                }

                UfoEvolutionPanelPresenter panel = BuildPanel(host, area);
                var pso = new SerializedObject(panel);
                pso.FindProperty("_ufoPreview").objectReferenceValue = preview;
                pso.FindProperty("_returnPreviewTarget").objectReferenceValue = inventoryImage;
                pso.FindProperty("_coinIcon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(CoinSpritePath);
                if (research != null)
                {
                    // Same sounds as the Research Lab, when it has them.
                    var rso = new SerializedObject(research);
                    pso.FindProperty("_audio").objectReferenceValue = rso.FindProperty("_audio").objectReferenceValue;
                    pso.FindProperty("_evolveClip").objectReferenceValue = rso.FindProperty("_researchClip").objectReferenceValue;
                    pso.FindProperty("_deniedClip").objectReferenceValue = rso.FindProperty("_deniedClip").objectReferenceValue;
                }

                pso.ApplyModifiedPropertiesWithoutUndo();

                var sso = new SerializedObject(shell);
                sso.FindProperty("_ufoEvolutionPanel").objectReferenceValue = panel;
                sso.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.Append("panel under " + host.name + ", EVOLVE button under " + area.name + ", wired");
                return report.ToString();
            }
            finally
            {
                if (openedHere)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static UfoEvolutionPanelPresenter BuildPanel(Transform parent, Transform openerParent)
        {
            Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            Sprite white = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            RectTransform host = P2.Rect("UfoEvolutionPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            host.SetAsLastSibling();
            BottomNavPolishTool.MakeModalLayer(host.gameObject); // must cover the bottom nav, which draws over the tab content
            var view = host.gameObject.AddComponent<UfoEvolutionPanelView>();
            var presenter = host.gameObject.AddComponent<UfoEvolutionPanelPresenter>();
            RectTransform root = P2.Rect("Root", host, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform dim = P2.Rect("Dim", root, Vector2.zero, Vector2.one, new Vector2(0f, -400f), new Vector2(0f, 400f));
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.6f);
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.targetGraphic = dimImage;
            dimButton.transition = Selectable.Transition.None;

            RectTransform panel = P2.Rect("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            panel.anchoredPosition = new Vector2(0f, -10f);
            panel.sizeDelta = new Vector2(980f, 1720f);
            P2.Sliced(panel, panelSprite, PanelWhite, true);

            RectTransform header = P2.Rect("Header", panel, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -124f), Vector2.zero);
            P2.Sliced(header, panelSprite, HeaderBlue, false);
            TMP_Text title = P2.Text("Title", header, "UFO EVOLUTION", 54f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 100f), Color.white, true);
            Button close = P2.ImageButton("CloseButton", panel, AssetDatabase.LoadAssetAtPath<Sprite>(CloseSpritePath),
                Vector2.one, new Vector2(-62f, -62f), new Vector2(100f, 100f));
            TMP_Text subtitle = P2.Text("Subtitle", panel, "Current: MK-I", 30f, new Vector2(0.5f, 1f), new Vector2(0f, -160f),
                new Vector2(900f, 50f), TextDark, false);

            // Resource strip.
            RectTransform strip = P2.Rect("Resources", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            strip.anchoredPosition = new Vector2(0f, -232f);
            strip.sizeDelta = new Vector2(920f, 84f);
            P2.Sliced(strip, panelSprite, SectionBlue, false);
            var stripLayout = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            stripLayout.padding = new RectOffset(14, 14, 8, 8);
            stripLayout.spacing = 6f;
            stripLayout.childControlWidth = true;
            stripLayout.childControlHeight = true;
            stripLayout.childForceExpandWidth = true;
            stripLayout.childForceExpandHeight = true;
            var resourceIcons = new Image[6];
            var resourceLabels = new TMP_Text[6];
            for (int i = 0; i < 6; i++)
            {
                RectTransform chip = P2.Rect("Res" + i, strip, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                resourceIcons[i] = P2.Img("Icon", chip, null, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(56f, 56f), Color.white);
                resourceIcons[i].preserveAspect = true;
                resourceLabels[i] = P2.Text("Amount", chip, "0", 28f, new Vector2(0f, 0.5f), new Vector2(98f, 0f), new Vector2(84f, 50f), TextDark, false);
                resourceLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
            }

            // Live 3D preview.
            RectTransform previewFrame = P2.Rect("PreviewFrame", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            previewFrame.anchoredPosition = new Vector2(0f, -490f);
            previewFrame.sizeDelta = new Vector2(920f, 380f);
            P2.Sliced(previewFrame, panelSprite, P2.Hex("1C2A44"), false);
            RectTransform previewRect = P2.Rect("Preview", previewFrame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            previewRect.anchoredPosition = new Vector2(0f, 16f);
            previewRect.sizeDelta = new Vector2(453f, 340f);
            var previewImage = previewRect.gameObject.AddComponent<RawImage>();
            previewImage.raycastTarget = false;
            TMP_Text previewLabel = P2.Text("PreviewLabel", previewFrame, "CURRENT FORM", 26f, new Vector2(0.5f, 0f), new Vector2(0f, 26f),
                new Vector2(860f, 44f), new Color(0.75f, 1f, 0.78f), true);

            // Tree: MK-I -> MK-II -> MK-III on top, the three branches below.
            Color line = P2.Hex("9DB4D8");
            for (int i = 0; i < 2; i++)
            {
                P2.Img("CoreLink" + i, panel, white, new Vector2(0.5f, 1f), new Vector2(-150f + i * 300f, -780f), new Vector2(120f, 12f), line);
            }

            P2.Img("BranchStem", panel, white, new Vector2(0.5f, 1f), new Vector2(300f, -936f), new Vector2(12f, 30f), line);
            P2.Img("BranchBar", panel, white, new Vector2(0.5f, 1f), new Vector2(0f, -952f), new Vector2(612f, 12f), line);
            for (int i = 0; i < 3; i++)
            {
                P2.Img("BranchDrop" + i, panel, white, new Vector2(0.5f, 1f), new Vector2(-300f + i * 300f, -968f), new Vector2(12f, 32f), line);
            }

            // Label chip sitting on the branch bar, between the left and middle drops.
            Image labelChip = P2.Img("BranchLabel", panel, panelSprite, new Vector2(0.5f, 1f), new Vector2(-150f, -952f), new Vector2(250f, 40f), PanelWhite);
            labelChip.type = Image.Type.Sliced;
            TMP_Text branchLabel = P2.Text("Label", labelChip.transform, "CHOOSE ONE PATH", 22f, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(240f, 36f), HeaderBlue, false);
            branchLabel.alignment = TextAlignmentOptions.Center;

            var nodes = new UfoEvolutionNodeView[6];
            for (int i = 0; i < 6; i++)
            {
                int row = i / 3;
                int column = i % 3;
                nodes[i] = BuildNode(panel, "Node" + i, new Vector2(-300f + column * 300f, row == 0 ? -800f : -1085f), panelSprite, knob);
            }

            // Detail of the selected stage.
            RectTransform detail = P2.Rect("Detail", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            detail.anchoredPosition = new Vector2(0f, 245f);
            detail.sizeDelta = new Vector2(920f, 420f);
            P2.Sliced(detail, panelSprite, SectionBlue, false);
            TMP_Text detailName = P2.Text("Name", detail, "MK-II Scout", 40f, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(860f, 56f), TextDark, false);
            TMP_Text detailStats = P2.Text("Stats", detail, "Capture Speed +5%", 28f, new Vector2(0f, 1f), new Vector2(250f, -140f), new Vector2(440f, 120f), TextDark, false);
            detailStats.alignment = TextAlignmentOptions.TopLeft;
            detailStats.textWrappingMode = TextWrappingModes.Normal;
            detailStats.overflowMode = TextOverflowModes.Overflow;
            detailStats.richText = true;
            TMP_Text detailSkill = P2.Text("Skill", detail, "Skill", 22f, new Vector2(1f, 1f), new Vector2(-225f, -140f), new Vector2(410f, 120f), P2.Hex("3A4A66"), false);
            detailSkill.alignment = TextAlignmentOptions.TopLeft;
            detailSkill.textWrappingMode = TextWrappingModes.Normal;
            detailSkill.overflowMode = TextOverflowModes.Ellipsis;
            detailSkill.richText = true;

            var costSlots = new GameObject[5];
            var costIcons = new Image[5];
            var costLabels = new TMP_Text[5];
            for (int i = 0; i < 5; i++)
            {
                RectTransform slot = P2.Rect("Cost" + i, detail, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
                slot.anchoredPosition = new Vector2(-360f + i * 180f, 178f);
                slot.sizeDelta = new Vector2(170f, 56f);
                costIcons[i] = P2.Img("Icon", slot, null, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(48f, 48f), Color.white);
                costIcons[i].preserveAspect = true;
                costLabels[i] = P2.Text("Amount", slot, "0", 28f, new Vector2(0f, 0.5f), new Vector2(108f, 0f), new Vector2(110f, 48f), TextDark, false);
                costLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
                costSlots[i] = slot.gameObject;
            }

            TMP_Text reason = P2.Text("Reason", detail, "", 24f, new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(860f, 40f), new Color(0.75f, 0.2f, 0.2f), false);
            reason.richText = true;

            RectTransform actionRect = P2.Rect("EvolveAction", detail, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            actionRect.anchoredPosition = new Vector2(0f, 60f);
            actionRect.sizeDelta = new Vector2(380f, 96f);
            Image actionImage = P2.Sliced(actionRect, panelSprite, Green, true);
            var action = actionRect.gameObject.AddComponent<Button>();
            action.targetGraphic = actionImage;
            ColorBlock colors = action.colors;
            colors.disabledColor = Color.white; // the view tints the image itself
            action.colors = colors;
            TMP_Text actionLabel = P2.Text("Label", actionRect, "EVOLVE", 40f, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(360f, 90f), Color.white, true);

            // Opener next to the Inventory UFO.
            RectTransform openRect = P2.Rect("EvolveButton", openerParent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            openRect.anchoredPosition = new Vector2(-250f, -743f);
            openRect.sizeDelta = new Vector2(230f, 76f);
            Image openImage = P2.Sliced(openRect, panelSprite, ButtonBlue, true);
            var open = openRect.gameObject.AddComponent<Button>();
            open.targetGraphic = openImage;
            TMP_Text openLabel = P2.Text("Label", openRect, "EVOLVE", 34f, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(214f, 66f), Color.white, true);
            Image openDot = P2.Img("Dot", openRect, knob, Vector2.one, new Vector2(-12f, -12f), new Vector2(30f, 30f), new Color(0.93f, 0.2f, 0.2f));
            openDot.gameObject.SetActive(false);

            var so = new SerializedObject(view);
            so.FindProperty("_root").objectReferenceValue = root.gameObject;
            so.FindProperty("_panel").objectReferenceValue = panel;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_subtitle").objectReferenceValue = subtitle;
            so.FindProperty("_closeButton").objectReferenceValue = close;
            so.FindProperty("_dimButton").objectReferenceValue = dimButton;
            P2.SetArray(so.FindProperty("_resourceIcons"), resourceIcons);
            P2.SetArray(so.FindProperty("_resourceLabels"), resourceLabels);
            so.FindProperty("_preview").objectReferenceValue = previewImage;
            so.FindProperty("_previewLabel").objectReferenceValue = previewLabel;
            P2.SetArray(so.FindProperty("_nodes"), nodes);
            so.FindProperty("_detailName").objectReferenceValue = detailName;
            so.FindProperty("_detailStats").objectReferenceValue = detailStats;
            so.FindProperty("_detailSkill").objectReferenceValue = detailSkill;
            P2.SetArray(so.FindProperty("_costSlots"), costSlots);
            P2.SetArray(so.FindProperty("_costIcons"), costIcons);
            P2.SetArray(so.FindProperty("_costLabels"), costLabels);
            so.FindProperty("_actionButton").objectReferenceValue = action;
            so.FindProperty("_actionImage").objectReferenceValue = actionImage;
            so.FindProperty("_actionLabel").objectReferenceValue = actionLabel;
            so.FindProperty("_reason").objectReferenceValue = reason;
            so.FindProperty("_openButton").objectReferenceValue = open;
            so.FindProperty("_openLabel").objectReferenceValue = openLabel;
            so.FindProperty("_openDot").objectReferenceValue = openDot.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();

            var pso = new SerializedObject(presenter);
            pso.FindProperty("_view").objectReferenceValue = view;
            pso.ApplyModifiedPropertiesWithoutUndo();

            root.gameObject.SetActive(false);
            return presenter;
        }

        private static UfoEvolutionNodeView BuildNode(RectTransform parent, string name, Vector2 position, Sprite panelSprite, Sprite knob)
        {
            RectTransform node = P2.Rect(name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            node.anchoredPosition = position;
            node.sizeDelta = new Vector2(240f, 230f);
            var view = node.gameObject.AddComponent<UfoEvolutionNodeView>();

            Image selection = P2.Img("Selection", node, panelSprite, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(184f, 184f), new Color(1f, 0.78f, 0.2f));
            selection.type = Image.Type.Sliced;
            RectTransform tile = P2.Rect("Tile", node, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tile.anchoredPosition = new Vector2(0f, 20f);
            tile.sizeDelta = new Vector2(164f, 164f);
            Image background = P2.Sliced(tile, panelSprite, SectionBlue, true);
            var button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            Image icon = P2.Img("Icon", tile, null, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(112f, 112f), Color.white);
            icon.preserveAspect = true;
            TMP_Text badge = P2.Text("Badge", tile, "LOCKED", 22f, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(156f, 30f), TextDark, false);
            Image dot = P2.Img("Dot", tile, knob, Vector2.one, new Vector2(-10f, -10f), new Vector2(30f, 30f), new Color(0.93f, 0.2f, 0.2f));
            dot.gameObject.SetActive(false);
            TMP_Text label = P2.Text("Name", node, "MK-I", 26f, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(240f, 36f), TextDark, false);

            var so = new SerializedObject(view);
            so.FindProperty("_button").objectReferenceValue = button;
            so.FindProperty("_background").objectReferenceValue = background;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_name").objectReferenceValue = label;
            so.FindProperty("_badge").objectReferenceValue = badge;
            so.FindProperty("_selection").objectReferenceValue = selection.gameObject;
            so.FindProperty("_dot").objectReferenceValue = dot.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ------------------------------------------------------------------ validation

        public static string Validate()
        {
            var errors = new List<string>();
            var content = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaPhase1Setup.MetaContentPath);
            UfoEvolutionCatalog catalog = content != null ? content.UfoEvolution : null;
            if (catalog == null)
            {
                return "[UFO Evolution Validate] ERROR no UfoEvolutionCatalog on MetaContentCatalog.";
            }

            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            var list = new List<UfoEvolutionData>(catalog.Evolutions);
            var ids = new HashSet<string>();
            if (catalog.Default == null || !list.Contains(catalog.Default))
            {
                errors.Add("Default stage missing or not in the list.");
            }
            else if (catalog.Default.Previous != null)
            {
                errors.Add("Default stage must not have a previous stage.");
            }

            foreach (UfoEvolutionData e in list)
            {
                if (e == null)
                {
                    errors.Add("Null stage in catalog.");
                    continue;
                }

                if (string.IsNullOrEmpty(e.Id) || !ids.Add(e.Id))
                {
                    errors.Add($"Empty or duplicate evolution id '{e.Id}'.");
                }

                if (e.PreviewSprite == null)
                {
                    errors.Add($"{e.Id}: missing preview sprite.");
                }

                if (e == catalog.Default)
                {
                    continue;
                }

                if (e.Previous == null || !list.Contains(e.Previous))
                {
                    errors.Add($"{e.Id}: previous stage missing or not in the catalog.");
                }
                else
                {
                    if (e.Tier != e.Previous.Tier + 1)
                    {
                        errors.Add($"{e.Id}: tier {e.Tier} is not previous tier + 1.");
                    }

                    if (e.RequiredPlayerLevel < e.Previous.RequiredPlayerLevel)
                    {
                        errors.Add($"{e.Id}: needs a lower player level than its previous stage.");
                    }

                    if (e.IsBranch && e.Previous.IsBranch)
                    {
                        errors.Add($"{e.Id}: a branch must follow a core stage (MK-III), not another branch.");
                    }
                }

                if (HasCycle(e))
                {
                    errors.Add($"{e.Id}: circular previous-stage chain.");
                }

                if (e.Costs.Length == 0 && e.CoinCost == 0)
                {
                    errors.Add($"{e.Id}: free evolution (no cost).");
                }

                if (e.Modifiers.Length == 0)
                {
                    errors.Add($"{e.Id}: no stat bonus (it would do nothing).");
                }

                foreach (EvolutionCost cost in e.Costs)
                {
                    if (cost.Amount <= 0 || (items != null && !items.TryGet(cost.ItemId, out _)))
                    {
                        errors.Add($"{e.Id}: cost '{cost.ItemId}' x{cost.Amount} is not a valid MetaItem amount.");
                    }
                }
            }

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(UfoPlayerPath);
            UfoEvolutionVisual visual = player != null ? player.GetComponent<UfoEvolutionVisual>() : null;
            if (visual == null || visual.ModelRoot == null)
            {
                errors.Add("UFO_Player has no UfoEvolutionVisual with a model root.");
            }

            var report = new StringBuilder("[UFO Evolution Validate] ").Append(errors.Count == 0 ? "OK" : errors.Count + " error(s)");
            report.Append($" - {list.Count} stages\n");
            foreach (string e in errors)
            {
                report.Append("  ERROR ").Append(e).Append('\n');
            }

            return report.ToString();
        }

        private static bool HasCycle(UfoEvolutionData start)
        {
            var seen = new HashSet<UfoEvolutionData>();
            for (UfoEvolutionData e = start; e != null; e = e.Previous)
            {
                if (!seen.Add(e))
                {
                    return true;
                }
            }

            return false;
        }

        [MenuItem("AlienDefense/Meta/Validate UFO Evolution Data")]
        private static void ValidateMenu()
        {
            Debug.Log(Validate());
        }

        // ------------------------------------------------------------------ debug (Play mode)

        private static ApplicationServices PlayServices()
        {
            var root = Object.FindFirstObjectByType<ApplicationCompositionRoot>();
            ApplicationServices services = root != null ? root.Services : null;
            if (!Application.isPlaying || services == null || services.PlayerProfileService == null)
            {
                Debug.LogWarning("[MetaPhase3Setup] Enter Play mode from Bootstrap first.");
                return null;
            }

            return services;
        }

        [MenuItem("AlienDefense/Debug/Meta/Add 30000 Player XP")]
        public static void DebugAddXp()
        {
            ApplicationServices services = PlayServices();
            if (services == null)
            {
                return;
            }

            services.PlayerProfileService.AddPlayerExperience(30000);
            Debug.Log("[MetaPhase3Setup] Player level now " + services.PlayerLevels.Evaluate(services.PlayerProfileService.PlayerExperience).Level);
        }

        [MenuItem("AlienDefense/Debug/Meta/Reset UFO Evolution")]
        public static void DebugResetEvolution()
        {
            ApplicationServices services = PlayServices();
            if (services == null)
            {
                return;
            }

            services.PlayerProfileService.DebugResetUfoEvolution();
            Debug.Log("[MetaPhase3Setup] UFO evolution reset to MK-I (re-open the menu to refresh the preview).");
        }
    }
}
