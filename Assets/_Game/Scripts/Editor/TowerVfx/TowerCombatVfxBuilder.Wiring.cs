using System.Collections.Generic;
using AlienDefense.Combat;
using AlienDefense.Towers;
using AlienDefense.Vfx;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.TowerVfx
{
    /// <summary>Wiring: projectile visuals + definitions, tower muzzle slots, mechanic impact / special effects, status
    /// visuals and the TowerFireMotion component on every tower prefab. Only visual fields are written - speeds, arcs,
    /// damage, ranges, cooldowns and pool rules of existing projectiles stay as they are.</summary>
    public static partial class TowerCombatVfxBuilder
    {
        private const string TowerData = "Assets/_Game/Data/Towers/";
        private const string CollectionData = "Assets/_Game/Data/Towers/Collection/";
        private const string ProjectileData = "Assets/_Game/Data/Projectiles/";

        private static void Wire()
        {
            // ---- base towers
            ProjectileDefinition blasterPlasma = BlasterProjectile();
            SetTower(TowerData + "TowerDefinition_Tower_Blaster.asset", Fx["Blaster_Muzzle1"], Fx["Blaster_Muzzle2"], Fx["Blaster_Muzzle3"], blasterPlasma);
            SetProjectile(ProjectileData + "Projectile_IceLance.asset", Fx["Frost_Hit"], Fx["Frost_HitLite"], Fx["Frost_Accent"], 0f);
            SetTower(TowerData + "TowerDefinition_Tower_Frost.asset", Fx["Frost_Muzzle1"], Fx["Frost_Muzzle2"], Fx["Frost_Muzzle3"]);
            SetProjectile(ProjectileData + "Projectile_Mortar.asset", Fx["Mortar_Blast"], Fx["Mortar_BlastLite"], Fx["Mortar_Accent"], MortarBlastRadius);
            SetTower(TowerData + "TowerDefinition_Tower_Mortar.asset", null, Fx["Mortar_Muzzle2"], Fx["Mortar_Muzzle3"]); // Phase 1 keeps its cartoon flash

            // ---- collection towers
            SetProjectile(ProjectileData + "Collection/Projectile_Gatling.asset", Fx["Gatling_Hit"], null, null, 0f);
            SetTower(CollectionData + "TowerDefinition_GraveyardGatling.asset", Fx["Gatling_Muzzle"], null, null);

            SetProjectile(ProjectileData + "Collection/Projectile_SoulPumpkin.asset", Fx["Soul_Blast"], Fx["Soul_BlastLite"], null, PumpkinRadius);
            SetTower(CollectionData + "TowerDefinition_PumpkinSoul.asset", Fx["Soul_Muzzle"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_PumpkinSoul.asset", null, Fx["Soul_Special"]);
            AddProjectileLayer(ProjectileData + "Collection/Projectile_SoulPumpkin.asset", SoulTrail());

            SetProjectile(ProjectileData + "Collection/Projectile_BloomSeed.asset", Fx["Bloom_HitLite"], Fx["Bloom_HitLite"], null, 0f);
            SetTower(CollectionData + "TowerDefinition_BloomPlasma.asset", Fx["Bloom_Muzzle"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_BloomPlasma.asset", null, Fx["Bloom_Burst"]);
            AddProjectileLayer(ProjectileData + "Collection/Projectile_BloomSeed.asset", PetalTrail());

            SetTower(CollectionData + "TowerDefinition_StormCoil.asset", Fx["Storm_Muzzle"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_StormCoil.asset", Fx["Storm_Hit"], Fx["Storm_Special"]);
            SetTower(CollectionData + "TowerDefinition_ArcTesla.asset", Fx["Tesla_Muzzle"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_ArcTesla.asset", Fx["Tesla_Hit"], Fx["Tesla_Special"]);

            ProjectileDefinition cryo = CryoProjectile();
            SetTower(CollectionData + "TowerDefinition_CryoObelisk.asset", Fx["Cryo_Muzzle"], null, null, cryo);

            SetTower(CollectionData + "TowerDefinition_Singularity.asset", Fx["Singularity_Muzzle"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_Singularity.asset", null, Fx["Singularity_Burst"]);

            SetTower(CollectionData + "TowerDefinition_PlasmaReactor.asset", Fx["Plasma_Muzzle"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_PlasmaReactor.asset", null, Fx["Plasma_Pulse"]);

            SetProjectile(ProjectileData + "Collection/Projectile_QuantumWarhead.asset", Fx["Quantum_Blast"], null, Fx["Quantum_Accent"], QuantumRadius);
            SetTower(CollectionData + "TowerDefinition_QuantumMissile.asset", Fx["Quantum_Launch"], null, null);
            SetMechanics(CollectionData + "TowerDefinition_QuantumMissile.asset", null, Fx["Quantum_Special"]);
            AddProjectileLayer(ProjectileData + "Collection/Projectile_QuantumWarhead.asset", QuantumTrail());

            SetProjectile(ProjectileData + "Collection/Projectile_OmegaBeam.asset", Fx["Omega_Impact"], null, Fx["Omega_Accent"], 0f);
            SetProjectile(ProjectileData + "Collection/Projectile_OmegaOrb.asset", Fx["Omega_Blast"], null, Fx["Omega_Accent"], OmegaRadius);
            SetTower(CollectionData + "TowerDefinition_OmegaAnnihilator.asset", Fx["Omega_Charge1"], Fx["Omega_Charge2"], Fx["Omega_Charge3"]);
            SetMechanics(CollectionData + "TowerDefinition_OmegaAnnihilator.asset", null, Fx["Omega_Special"]);
            AddProjectileLayer(ProjectileData + "Collection/Projectile_OmegaBeam.asset", OmegaCore());

            // ---- status visuals (only for statuses that really exist on these towers)
            SetStatus("Assets/_Game/Data/StatusEffects/StatusEffect_Slow.asset", "Status_Chill");
            SetStatus("Assets/_Game/Data/StatusEffects/Collection/SE_CryoChill.asset", "Status_DeepChill");
            SetStatus("Assets/_Game/Data/StatusEffects/Collection/SE_PumpkinSoulSlow.asset", "Status_Soul");
            SetStatus("Assets/_Game/Data/StatusEffects/Collection/SE_PlasmaPulseSlow.asset", "Status_Plasma");
            SetStatus("Assets/_Game/Data/StatusEffects/Collection/SE_TeslaShock.asset", "Status_Shock");
            SetStatus("Assets/_Game/Data/StatusEffects/Collection/SE_BloomSeed.asset", "Status_Spores");
            SetStatus("Assets/_Game/Data/StatusEffects/Collection/SE_BloomSeedSpread.asset", "Status_Spores");

            // ---- weapon motion on every tower prefab
            int towers = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:TowerDefinition", new[] { "Assets/_Game/Data/Towers" }))
            {
                var definition = AssetDatabase.LoadAssetAtPath<TowerDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null && definition.Prefab != null && AddFireMotion(definition))
                {
                    towers++;
                }
            }

            Report.Add("Wired 13 towers; TowerFireMotion on " + towers + " tower prefabs.");
        }

        // ------------------------------------------------------------------ data setters (visual fields only)

        private static void SetTower(string path, VfxDefinition muzzle1, VfxDefinition muzzle2, VfxDefinition muzzle3, ProjectileDefinition projectile = null)
        {
            var d = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
            if (d == null)
            {
                Report.Add("MISSING tower definition " + path);
                return;
            }

            var so = new SerializedObject(d);
            if (muzzle1 != null)
            {
                so.FindProperty("_muzzleVfxDefinition").objectReferenceValue = muzzle1;
            }

            so.FindProperty("_muzzleVfxPhase2").objectReferenceValue = muzzle2;
            so.FindProperty("_muzzleVfxPhase3").objectReferenceValue = muzzle3;
            if (projectile != null)
            {
                so.FindProperty("_projectileDefinition").objectReferenceValue = projectile;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
        }

        private static void SetMechanics(string path, VfxDefinition impact, VfxDefinition special)
        {
            var d = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
            var so = new SerializedObject(d);
            SerializedProperty m = so.FindProperty("_mechanics");
            if (impact != null)
            {
                m.FindPropertyRelative("ImpactVfx").objectReferenceValue = impact;
            }

            if (special != null)
            {
                m.FindPropertyRelative("SpecialVfx").objectReferenceValue = special;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
        }

        private static void SetProjectile(string path, VfxDefinition hit, VfxDefinition followUp, VfxDefinition accent, float referenceRadius)
        {
            var d = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(path);
            if (d == null)
            {
                Report.Add("MISSING projectile definition " + path);
                return;
            }

            var so = new SerializedObject(d);
            so.FindProperty("_hitVfxDefinition").objectReferenceValue = hit;
            so.FindProperty("_followUpHitVfxDefinition").objectReferenceValue = followUp;
            so.FindProperty("_accentVfxDefinition").objectReferenceValue = accent;
            so.FindProperty("_impactReferenceRadius").floatValue = referenceRadius;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
        }

        private static void SetStatus(string path, string visual)
        {
            var d = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>(path);
            if (d == null || !Looping.TryGetValue(visual, out GameObject prefab))
            {
                Report.Add("MISSING status " + path);
                return;
            }

            var so = new SerializedObject(d);
            so.FindProperty("_attachedVfxPrefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
        }

        // ------------------------------------------------------------------ projectiles

        /// <summary>Blaster's new green plasma bolt: flies straight like a bolt (the old prefab was a red rocket with an
        /// area-looking explosion on a single-target tower). Speed, lifetime, hit distance and pool numbers are taken
        /// from the old Projectile_BlasterRocket so the tower's timing stays the same.</summary>
        private static ProjectileDefinition BlasterProjectile()
        {
            var old = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(ProjectileData + "Projectile_BlasterRocket.asset");
            GameObject prefab = BoltPrefab("Projectile_BlasterPlasma", BlCore, BlMain, BlDeep, 0.42f, 0.24f, 0.13f);
            string path = ProjectileDataFolder + "/Projectile_BlasterPlasma.asset";
            var d = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(path);
            if (d == null)
            {
                d = ScriptableObject.CreateInstance<ProjectileDefinition>();
                AssetDatabase.CreateAsset(d, path);
            }

            var so = new SerializedObject(d);
            var oldSo = old != null ? new SerializedObject(old) : null;
            so.FindProperty("_id").stringValue = "projectile_blaster_plasma";
            so.FindProperty("_displayName").stringValue = "Blaster Plasma Bolt";
            so.FindProperty("_prefab").objectReferenceValue = prefab.GetComponent<ProjectileController>();
            so.FindProperty("_speed").floatValue = oldSo != null ? oldSo.FindProperty("_speed").floatValue : 11f;
            so.FindProperty("_maximumLifetime").floatValue = oldSo != null ? oldSo.FindProperty("_maximumLifetime").floatValue : 5f;
            so.FindProperty("_hitDistance").floatValue = oldSo != null ? oldSo.FindProperty("_hitDistance").floatValue : 0.25f;
            so.FindProperty("_arcHeight").floatValue = 0f;
            so.FindProperty("_damagePopupStyle").enumValueIndex = oldSo != null ? oldSo.FindProperty("_damagePopupStyle").enumValueIndex : 0;
            so.FindProperty("_poolPrewarmCount").intValue = 16;
            so.FindProperty("_poolDefaultCapacity").intValue = 48;
            so.FindProperty("_poolMaximumSize").intValue = 160;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            SetProjectile(path, Fx["Blaster_Hit"], Fx["Blaster_HitLite"], Fx["Blaster_Accent"], 0f);
            return d;
        }

        /// <summary>Cryo Obelisk's own crystal projectile (it used to share the Frost Tower's ice lance): a big
        /// spinning shard with a rune halo. Movement / pool numbers copied from the old Projectile_CryoShard.</summary>
        private static ProjectileDefinition CryoProjectile()
        {
            string path = ProjectileData + "Collection/Projectile_CryoShard.asset";
            var d = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(path);
            GameObject prefab = BoltPrefab("Projectile_CryoCrystal", CrWhite, CrIce, CrTeal, 0.5f, 0.3f, 0.16f, "Shard", true);
            var so = new SerializedObject(d);
            so.FindProperty("_prefab").objectReferenceValue = prefab.GetComponent<ProjectileController>();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            SetProjectile(path, Fx["Cryo_Hit"], Fx["Cryo_HitLite"], Fx["Cryo_Accent"], 0f);
            return d;
        }

        /// <summary>An energy bolt projectile: bright core + halo (local, follow the bolt), sparks shed along the way
        /// (world, per metre), and a short sharp trail. Everything restarts clean when the pooled bolt is fired again
        /// (ProjectileController clears the trail and the attached systems).</summary>
        private static GameObject BoltPrefab(string name, Color core, Color main, Color deep, float coreSize, float trailWidth, float trailTime, string coreMaterial = "Core", bool rune = false)
        {
            var root = new GameObject(name);
            try
            {
                var systems = new List<ParticleSystem>();
                Layer c = L("Core", coreMaterial);
                c.Loop = true;
                c.Local = true;
                c.Rate = 40f;
                c.LifeMin = c.LifeMax = 0.08f;
                c.SizeMin = coreSize * 0.9f;
                c.SizeMax = coreSize;
                c.ColorA = core;
                c.ColorB = main;
                c.AlphaPeak = 0f;
                c.SizeEnd = 0.8f;
                c.RandomRotation = coreMaterial == "Shard";
                c.SpinMin = coreMaterial == "Shard" ? 400f : 0f;
                c.SpinMax = c.SpinMin;
                c.Sorting = 4;
                systems.Add(BuildLayer(root.transform, c));

                Layer halo = L("Halo", "Glow");
                halo.Loop = true;
                halo.Local = true;
                halo.Rate = 20f;
                halo.LifeMin = halo.LifeMax = 0.12f;
                halo.SizeMin = halo.SizeMax = coreSize * 2.2f;
                halo.ColorA = halo.ColorB = new Color(main.r, main.g, main.b, 0.55f);
                halo.AlphaPeak = 0.2f;
                halo.Sorting = 2;
                systems.Add(BuildLayer(root.transform, halo));

                Layer sparks = Sparks(core, main, 0, 0.3f, 1.2f, 0.18f, 0.09f);
                sparks.Loop = true;
                sparks.RateOverDistance = 5f;
                systems.Add(BuildLayer(root.transform, sparks));

                if (rune)
                {
                    Layer r = L("Rune", "Rune");
                    r.Loop = true;
                    r.Local = true;
                    r.Rate = 8f;
                    r.LifeMin = r.LifeMax = 0.25f;
                    r.SizeMin = r.SizeMax = coreSize * 2.4f;
                    r.ColorA = r.ColorB = new Color(deep.r, deep.g, deep.b, 0.8f);
                    r.SpinMin = r.SpinMax = 180f;
                    r.Sorting = 1;
                    systems.Add(BuildLayer(root.transform, r));
                }

                var trail = root.AddComponent<TrailRenderer>();
                trail.time = trailTime;
                trail.minVertexDistance = 0.08f;
                trail.widthMultiplier = trailWidth;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(core, 0f), new GradientColorKey(main, 0.3f), new GradientColorKey(deep, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = g;
                trail.sharedMaterial = Mat("Trail");
                trail.textureMode = LineTextureMode.Stretch;
                trail.alignment = LineAlignment.View;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.numCapVertices = 2;
                trail.emitting = false;
                trail.autodestruct = false;

                var controller = root.AddComponent<ProjectileController>();
                var cso = new SerializedObject(controller);
                cso.FindProperty("_trail").objectReferenceValue = trail;
                SerializedProperty attached = cso.FindProperty("_attachedParticles");
                attached.arraySize = systems.Count;
                for (int i = 0; i < systems.Count; i++)
                {
                    attached.GetArrayElementAtIndex(i).objectReferenceValue = systems[i];
                }

                cso.ApplyModifiedPropertiesWithoutUndo();
                _prefabs++;
                return PrefabUtility.SaveAsPrefabAsset(root, ProjectilePrefabFolder + "/" + name + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Layer SoulTrail()
        {
            Layer l = Bits("TC_SoulTrail", "Wisp", PuGhost, PuViolet, 0, 0.2f, 0.6f, 0.4f, 0.25f, 0.4f, Emit.Sphere, -1f, Draw.Upright);
            l.Loop = true;
            l.RateOverDistance = 2.5f;
            l.SpinMin = l.SpinMax = 0f;
            return l;
        }

        private static Layer PetalTrail()
        {
            Layer l = Bits("TC_PetalTrail", "Petal", BoPink, BoGreen, 0, 0.3f, 0.8f, 0.35f, 0.14f, 0.22f, Emit.Sphere, 0.6f);
            l.Loop = true;
            l.RateOverDistance = 3f;
            return l;
        }

        private static Layer QuantumTrail()
        {
            Layer l = Bits("TC_QuantumTrail", "Hex", QuCyan, QuWhite, 0, 0.1f, 0.4f, 0.3f, 0.18f, 0.28f, Emit.Sphere);
            l.Loop = true;
            l.RateOverDistance = 3f;
            return l;
        }

        private static Layer OmegaCore()
        {
            Layer l = L("TC_OmegaCore", "Flare");
            l.Loop = true;
            l.Local = true;
            l.Rate = 30f;
            l.LifeMin = l.LifeMax = 0.08f;
            l.SizeMin = 0.7f;
            l.SizeMax = 0.85f;
            l.ColorA = OmWhite;
            l.ColorB = OmGold;
            l.AlphaPeak = 0f;
            l.SpinMin = l.SpinMax = 300f;
            l.Sorting = 4;
            return l;
        }

        /// <summary>Adds (or rebuilds) one looping particle layer on an existing projectile prefab and registers it in
        /// ProjectileController._attachedParticles so it restarts clean on every pooled shot.</summary>
        private static void AddProjectileLayer(string definitionPath, Layer layer)
        {
            var d = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(definitionPath);
            if (d == null || d.Prefab == null)
            {
                Report.Add("MISSING projectile prefab for " + definitionPath);
                return;
            }

            string prefabPath = AssetDatabase.GetAssetPath(d.Prefab);
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform existing = contents.transform.Find(layer.Name);
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                ParticleSystem ps = BuildLayer(contents.transform, layer);
                var controller = contents.GetComponent<ProjectileController>();
                var so = new SerializedObject(controller);
                SerializedProperty attached = so.FindProperty("_attachedParticles");
                // drop null entries left by an earlier rebuild, then append
                for (int i = attached.arraySize - 1; i >= 0; i--)
                {
                    if (attached.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    {
                        attached.DeleteArrayElementAtIndex(i);
                    }
                }

                attached.arraySize++;
                attached.GetArrayElementAtIndex(attached.arraySize - 1).objectReferenceValue = ps;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ------------------------------------------------------------------ tower prefabs

        /// <summary>TowerFireMotion on the gameplay root: recoil scaled to the tower's role (cannons kick harder than
        /// beam towers), core pulse on the active phase model.</summary>
        private static bool AddFireMotion(TowerDefinition definition)
        {
            string path = AssetDatabase.GetAssetPath(definition.Prefab);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var attack = contents.GetComponent<TowerAttackController>();
                if (attack == null)
                {
                    return false;
                }

                var motion = contents.GetComponent<TowerFireMotion>();
                if (motion == null)
                {
                    motion = contents.AddComponent<TowerFireMotion>();
                }

                string n = definition.name;
                float kick = n.Contains("Mortar") || n.Contains("Quantum") || n.Contains("Pumpkin") ? 0.2f
                    : n.Contains("Gatling") ? 0.05f
                    : n.Contains("Omega") ? 0.16f
                    : n.Contains("Blaster") || n.Contains("Frost") || n.Contains("Bloom") || n.Contains("Cryo") ? 0.12f
                    : 0f; // coils, reactor, singularity: no barrel to kick - core pulse only
                float pulse = n.Contains("Gatling") ? 0.03f : n.Contains("Omega") || n.Contains("Reactor") || n.Contains("Singularity") ? 0.1f : 0.06f;
                motion.EditorSetup(attack, contents.GetComponent<TowerPhaseVisualController>(), kick, pulse);

                // Launcher towers: the rocket rack on the turret empties shot by shot and reloads (visual only).
                var magazine = contents.GetComponent<TowerMissileMagazine>();
                if (n.Contains("Quantum"))
                {
                    if (magazine == null) magazine = contents.AddComponent<TowerMissileMagazine>();
                    magazine.EditorSetup(attack, contents.GetComponent<TowerPhaseVisualController>());
                }
                else if (magazine != null)
                {
                    Object.DestroyImmediate(magazine, true);
                }

                PrefabUtility.SaveAsPrefabAsset(contents, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
