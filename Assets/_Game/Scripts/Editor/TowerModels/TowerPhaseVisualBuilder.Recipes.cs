using System.Collections.Generic;
using AlienDefense.Towers;
using UnityEngine;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>Per-tower phase recipes: kit parameters (platform size, colours) plus what changes on the weapon at
    /// Phase 2 and Phase 3. Coordinates are the model's own (showcase: base radius ~1, front -Z; the classic turrets'
    /// head-mounted parts use the turret's raw units). Colours follow each tower's damage language and never change
    /// between phases - only brightness, armour and size grow.</summary>
    public static partial class TowerPhaseVisualBuilder
    {
        private static Dictionary<string, Spec> Specs()
        {
            var specs = new Dictionary<string, Spec>();

            void Add(Spec s)
            {
                specs[s.Id] = s;
            }

            // ---------------- classic turrets: P1 single barrel -> P2 twin + vents -> P3 quad + core
            Add(new Spec
            {
                Id = "tower_blaster", Name = "Blaster", Classic = true, Radius = 1f, Deck = 0.7f, HaloY = 1.05f, HaloR = 0.86f,
                Accent = _glowCyan, Accent2 = _glowYellow, Metal = _gunmetal, Trim = _lightSteel, ModuleStyle = "cell",
            });
            Add(new Spec
            {
                Id = "tower_frost", Name = "Frost", Classic = true, Radius = 1f, Deck = 0.7f, HaloY = 1.05f, HaloR = 0.86f,
                Accent = _glowCyan, Accent2 = _glowWhite, Metal = _navy, Trim = _white, ModuleStyle = "tank",
                Weapon3 = FrostChambers,
            });
            Add(new Spec
            {
                Id = "tower_mortar", Name = "Mortar", Classic = true, Radius = 1f, Deck = 0.7f, HaloY = 1.05f, HaloR = 0.86f,
                Accent = _glowOrange, Accent2 = _glowRed, Metal = _darkSteel, Trim = _gunmetal, ModuleStyle = "crate",
                Weapon3 = MortarVents,
            });

            // ---------------- showcase towers: P1 = the showcase model
            Add(new Spec
            {
                Id = "tower_gatling", Name = "GraveyardGatling", Radius = 1f, Deck = 0.72f, HaloY = 0.78f, HaloR = 0.64f,
                Accent = _glowToxic, Accent2 = _glowGreen, Metal = _gunmetal, Trim = _black, ModuleStyle = "crate",
                Weapon2 = GatlingShroud, Weapon3 = GatlingTriple,
            });
            Add(new Spec
            {
                Id = "tower_pumpkin", Name = "PumpkinSoul", Radius = 1.08f, Deck = 0.56f, HaloY = 1.58f, HaloR = 0.36f,
                Accent = _glowViolet, Accent2 = _glowMagenta, Metal = _purpleMetal, Trim = _gold, ModuleStyle = "cell",
                Weapon2 = PumpkinCrown, Weapon3 = PumpkinCannons,
            });
            Add(new Spec
            {
                Id = "tower_bloom", Name = "BloomPlasma", Radius = 1.07f, Deck = 0.32f, HaloY = 0.66f, HaloR = 0.5f,
                Accent = _glowGreen, Accent2 = _glowToxic, Metal = _gold, Trim = _gold, ModuleStyle = "tank",
                Weapon2 = BloomInnerPetals, Weapon3 = BloomOuterPetals,
            });
            Add(new Spec
            {
                Id = "tower_storm_coil", Name = "StormCoil", Radius = 0.95f, Deck = 0.44f, HaloY = 1.08f, HaloR = 0.76f,
                Accent = _glowCyan, Accent2 = _glowYellow, Metal = _navy, Trim = _lightSteel, ModuleStyle = "cell",
                Weapon2 = StormConductors, Weapon3 = StormMiniCoils,
            });
            Add(new Spec
            {
                Id = "tower_cryo", Name = "CryoObelisk", Radius = 1f, Deck = 0.6f, HaloY = 1.5f, HaloR = 0.42f,
                Accent = _glowCyan, Accent2 = _glowWhite, Metal = _navy, Trim = _white, ModuleStyle = "tank",
                Weapon2 = CryoShards, Weapon3 = CryoCrown,
            });
            Add(new Spec
            {
                Id = "tower_singularity", Name = "Singularity", Radius = 1.17f, Deck = 0.32f, Halo = false,
                Accent = _glowViolet, Accent2 = _glowMagenta, Metal = _purpleMetal, Trim = _black, ModuleStyle = "cell",
                Weapon2 = SingularityRing, Weapon3 = SingularityOrbit,
            });
            Add(new Spec
            {
                Id = "tower_arc_tesla", Name = "ArcTesla", Radius = 1.06f, Deck = 0.48f, HaloY = 0.8f, HaloR = 0.64f,
                Accent = _glowCyan, Accent2 = _glowYellow, Metal = _gunmetal, Trim = _copper, ModuleStyle = "cell",
                Weapon2 = TeslaCross, Weapon3 = TeslaArray,
            });
            Add(new Spec
            {
                Id = "tower_plasma_reactor", Name = "PlasmaReactor", Radius = 1.05f, Deck = 0.28f, HaloY = 1.02f, HaloR = 0.8f,
                Accent = _glowMagenta, Accent2 = _glowCyan, Metal = _white, Trim = _lightSteel, ModuleStyle = "tank",
                Weapon2 = ReactorRing, Weapon3 = ReactorCore,
            });
            Add(new Spec
            {
                Id = "tower_quantum_missile", Name = "QuantumMissile", Radius = 1.17f, Deck = 0.3f, Halo = false,
                Accent = _glowOrange, Accent2 = _glowRed, Metal = _darkSteel, Trim = _white, ModuleStyle = "crate",
                Weapon2 = QuantumDualPod, Weapon3 = QuantumArray,
            });
            Add(new Spec
            {
                Id = "tower_omega", Name = "OmegaAnnihilator", Radius = 1f, Deck = 0.68f, HaloY = 1f, HaloR = 0.74f,
                Accent = _glowCyan, Accent2 = _glowYellow, Metal = _black, Trim = _gold, ModuleStyle = "cell",
                Weapon2 = OmegaLongBarrel, Weapon3 = OmegaRings,
            });
            return specs;
        }

        // ================================================================== classic extras

        /// <summary>Frost P3: twin coolant chambers on the head (turn with the turret).</summary>
        private static void FrostChambers(Ctx c)
        {
            Part(c, "CoolantChambers", c[Head], new Vector3(0f, 0.2f, -2.1f), pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 1.25f, 0f, 0f), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Cylinder(_navy, 0.42f, 0.42f, 0.18f, 16);
                        using (pm.At(new Vector3(0f, 0.18f, 0f)))
                        {
                            pm.Cylinder(_iceGlass, 0.36f, 0.36f, 1.1f, 16, true, false, false);
                            pm.Cylinder(_glowCyan, 0.16f, 0.16f, 1.1f, 12);
                        }

                        using (pm.At(new Vector3(0f, 1.28f, 0f)))
                        {
                            pm.Cylinder(_white, 0.42f, 0.3f, 0.2f, 16);
                        }
                    }
                }
            });
        }

        /// <summary>Mortar P3: glowing smoke vents on the back of the head.</summary>
        private static void MortarVents(Ctx c)
        {
            Part(c, "SmokeVents", c[Head], new Vector3(0f, 0.9f, -2.3f), pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 0.7f, 0f, 0f), new Vector3(-35f, 0f, 0f)))
                    {
                        pm.Cylinder(_darkSteel, 0.3f, 0.26f, 1f, 12);
                        using (pm.At(new Vector3(0f, 1f, 0f)))
                        {
                            pm.Cylinder(_glowOrange, 0.19f, 0.19f, 0.04f, 12);
                            pm.Torus(_gunmetal, 0.27f, 0.06f, 16, 6);
                        }
                    }
                }
            });
        }

        // ================================================================== Graveyard Gatling

        private static void GatlingShroud(Ctx c)
        {
            Part(c, "BarrelShroud", c["Rotator/Weapon"], new Vector3(0f, 0f, -0.66f), pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
                {
                    pm.Torus(_gunmetal, 0.24f, 0.05f, 24, 8);
                    using (pm.At(new Vector3(0f, 0.06f, 0f)))
                    {
                        pm.Torus(_glowToxic, 0.24f, 0.018f, 24, 6);
                    }
                }
            });
            Part(c, "AmmoDrum", c["Rotator"], new Vector3(0.38f, 0.02f, 0.12f), pm =>
            {
                pm.Box(_gunmetal, new Vector3(0.16f, 0.28f, 0.38f));
                using (pm.At(new Vector3(0.085f, 0f, 0f)))
                {
                    pm.Box(_glowToxic, new Vector3(0.01f, 0.05f, 0.28f));
                }

                pm.Tube(_black, ProcMesh.Bezier(new Vector3(-0.08f, 0.1f, -0.1f), new Vector3(-0.2f, 0.2f, -0.2f),
                    new Vector3(-0.3f, 0.1f, -0.3f), new Vector3(-0.32f, 0.02f, -0.36f), 8), 0.03f, 6);
            });
        }

        private static void GatlingTriple(Ctx c)
        {
            Transform weapon = c["Rotator/Weapon"];
            var muzzles = new List<Transform>();
            for (int i = -1; i <= 1; i += 2)
            {
                Clone(c, "Rotator/Weapon/Barrels", i < 0 ? "BarrelsL" : "BarrelsR", weapon, new Vector3(i * 0.36f, -0.05f, 0.08f), Vector3.zero, 0.62f);
                muzzles.Add(NewMuzzle(c["Rotator"], i < 0 ? "FirePoint_SideL" : "FirePoint_SideR", new Vector3(i * 0.36f, -0.05f, -0.64f)));
            }

            Part(c, "SideMounts", weapon, Vector3.zero, pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 0.22f, -0.05f, -0.05f)))
                    {
                        pm.Box(_gunmetal, new Vector3(0.2f, 0.1f, 0.18f));
                    }
                }
            });
            AppendMuzzles(c, muzzles.ToArray());
        }

        // ================================================================== Pumpkin Soul

        private static void PumpkinCrown(Ctx c)
        {
            Part(c, "SoulCrown", c["Rotator/Weapon"], new Vector3(0f, 0.5f, 0f), pm =>
            {
                pm.Torus(_gold, 0.27f, 0.04f, 24, 8);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 72f;
                    using (pm.At(Dir(a) * 0.27f, new Vector3(-20f, -a, 0f)))
                    {
                        pm.Crystal(_glowViolet, 0.05f, 0.22f, 0.03f, 5);
                    }
                }
            });
            Part(c, "GoldBand", c["Rotator/Weapon"], new Vector3(0f, 0.08f, 0f), pm =>
            {
                using (pm.At(Vector3.zero, Vector3.zero, new Vector3(1f, 1f, 0.82f)))
                {
                    pm.Torus(_gold, 0.83f, 0.035f, 40, 8);
                }
            });
        }

        private static void PumpkinCannons(Ctx c)
        {
            Transform weapon = c["Rotator/Weapon"];
            Part(c, "SoulCannons", weapon, Vector3.zero, pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 0.42f, 0.42f, -0.1f), new Vector3(-70f, 0f, 0f)))
                    {
                        pm.Cylinder(_purpleMetal, 0.1f, 0.08f, 0.5f, 12);
                        using (pm.At(new Vector3(0f, 0.46f, 0f)))
                        {
                            pm.Torus(_glowViolet, 0.085f, 0.022f, 14, 6);
                        }

                        pm.Sphere(_gold, 0.11f, 12, 8);
                    }
                }
            });
            AppendMuzzles(c,
                NewMuzzle(weapon, "FirePoint_TopL", new Vector3(-0.42f, 0.59f, -0.57f)),
                NewMuzzle(weapon, "FirePoint_TopR", new Vector3(0.42f, 0.59f, -0.57f)));

            Transform orbit = Part(c, "SoulOrbit", c.Kit, new Vector3(0f, 1.58f, 0f), pm =>
            {
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Dir(i * 120f) * 0.42f))
                    {
                        pm.Sphere(_glowMagenta, 0.06f, 12, 8);
                    }
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = orbit, Axis = Vector3.up, DegreesPerSecond = 70f });
        }

        // ================================================================== Bloom Plasma

        private static void BloomInnerPetals(Ctx c)
        {
            Clone(c, "Rotator/Weapon", "InnerPetals", c["Rotator"], new Vector3(0f, 0.06f, 0f), new Vector3(0f, 30f, 0f), 0.68f);
            Part(c, "SeedPods", c.Kit, Vector3.zero, pm =>
            {
                foreach (float a in new[] { 60f, 180f, 300f })
                {
                    Vector3 p = Dir(a) * 0.74f + Vector3.up * c.Spec.Deck;
                    pm.Tube(_gold, new[] { p, p + new Vector3(0f, 0.14f, 0f) + Dir(a) * 0.03f, p + new Vector3(0f, 0.26f, 0f) }, 0.022f, 6);
                    using (pm.At(p + Vector3.up * 0.32f))
                    {
                        pm.Sphere(_glowToxic, 0.08f, 12, 8);
                    }
                }
            });
        }

        private static void BloomOuterPetals(Ctx c)
        {
            Clone(c, "Rotator/Weapon", "OuterPetals", c["Rotator"], new Vector3(0f, -0.12f, 0f), new Vector3(0f, 15f, 0f), 1.22f);
            Clone(c, "EnergyCore/OrbHalo", "OrbHaloOuter", c["EnergyCore"], new Vector3(0f, 0.06f, 0f), new Vector3(0f, 45f, 0f), 1.55f);
            Transform spores = Part(c, "SporeOrbit", c.Kit, new Vector3(0f, 1.32f, 0f), pm =>
            {
                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(Dir(i * 90f) * 0.5f + Vector3.up * (i % 2 == 0 ? 0.05f : -0.05f)))
                    {
                        pm.Sphere(_glowGreen, 0.055f, 10, 6);
                    }
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = spores, Axis = Vector3.up, DegreesPerSecond = -45f });
        }

        // ================================================================== Storm Coil

        private static void StormConductors(Ctx c)
        {
            Part(c, "Conductors", c.Kit, Vector3.zero, pm =>
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = Dir(45f + i * 90f) * 0.62f + Vector3.up * c.Spec.Deck;
                    using (pm.At(p))
                    {
                        pm.Cylinder(_navy, 0.07f, 0.06f, 0.08f, 10);
                        pm.Cylinder(_lightSteel, 0.03f, 0.025f, 1.02f, 8);
                        for (int k = 0; k < 3; k++)
                        {
                            using (pm.At(new Vector3(0f, 0.3f + k * 0.25f, 0f)))
                            {
                                pm.Torus(_copper, 0.05f, 0.016f, 12, 5);
                            }
                        }

                        using (pm.At(new Vector3(0f, 1.06f, 0f)))
                        {
                            pm.Sphere(_glowYellow, 0.06f, 10, 6);
                        }
                    }
                }
            });
            Part(c, "CrownRing", c.Kit, new Vector3(0f, 1.38f, 0f), pm =>
            {
                pm.Torus(_lightSteel, 0.42f, 0.04f, 32, 8);
                pm.Torus(_glowCyan, 0.42f, 0.016f, 32, 6);
            });
        }

        private static void StormMiniCoils(Ctx c)
        {
            foreach (float a in new[] { 60f, 180f, 300f })
            {
                Vector3 p = Dir(a) * 0.8f;
                Clone(c, "Body/Coil", "MiniCoil" + (int)a, c.Kit, p + new Vector3(0f, c.Spec.Deck - 0.42f * 0.42f, 0f), Vector3.zero, 0.42f);
                Transform core = Clone(c, "Body/CoilCore", "MiniCore" + (int)a, c.Kit, p + new Vector3(0f, c.Spec.Deck - 0.42f * 0.42f + 0.5f * 0.42f, 0f), Vector3.zero, 0.42f);
                if (core != null)
                {
                    c.Pulses.Add(new TowerIdleAnimator.Pulse { Target = core, Amount = 0.1f, Period = 0.9f, Phase = a / 360f });
                }
            }

            Part(c, "MiniCoilPads", c.Kit, Vector3.zero, pm =>
            {
                foreach (float a in new[] { 60f, 180f, 300f })
                {
                    using (pm.At(Dir(a) * 0.8f + Vector3.up * (c.Spec.Deck - 0.04f)))
                    {
                        pm.Cylinder(_navy, 0.17f, 0.15f, 0.06f, 14);
                    }
                }
            });
        }

        // ================================================================== Cryo Obelisk

        private static void CryoShards(Ctx c)
        {
            foreach (float a in new[] { 60f, 180f, 300f })
            {
                Clone(c, "Rotator/Weapon", "Shard" + (int)a, c["Rotator"], Dir(a) * 0.56f + Vector3.up * 0.6f, new Vector3(-18f, -a, 0f), 0.38f);
            }
        }

        private static void CryoCrown(Ctx c)
        {
            foreach (float a in new[] { 0f, 120f, 240f })
            {
                Clone(c, "Rotator/Weapon", "CrownShard" + (int)a, c["Rotator"], Dir(a) * 0.74f + Vector3.up * 0.58f, new Vector3(-26f, -a, 0f), 0.56f);
            }

            Transform core = Part(c, "FrostCore", c.Kit, new Vector3(0f, 2.2f, 0f), pm =>
            {
                pm.Sphere(_glowWhite, 0.09f, 12, 8);
                pm.Torus(_glowCyan, 0.16f, 0.015f, 20, 6);
            });
            c.Bobs.Add(new TowerIdleAnimator.Bob { Target = core, Amplitude = 0.05f, Period = 2f });
        }

        // ================================================================== Singularity

        private static void SingularityRing(Ctx c)
        {
            Transform ring = Clone(c, "EnergyCore/Ring01", "Ring04", c["EnergyCore"], Vector3.zero, new Vector3(65f, 150f, 0f), 1.15f);
            if (ring != null)
            {
                c.Spins.Add(new TowerIdleAnimator.Spin { Target = ring, Axis = Vector3.up, DegreesPerSecond = 55f });
            }

            Transform disk = Clone(c, "EnergyCore/AccretionDisk", "AccretionOuter", c["EnergyCore"], Vector3.zero, new Vector3(8f, 0f, 0f), 1.35f);
            if (disk != null)
            {
                c.Spins.Add(new TowerIdleAnimator.Spin { Target = disk, Axis = Vector3.up, DegreesPerSecond = 25f });
            }
        }

        private static void SingularityOrbit(Ctx c)
        {
            float[][] rings = { new[] { 1.3f, 58f, 240f, -40f }, new[] { 1.42f, 82f, 330f, 32f } };
            int n = 5;
            foreach (float[] r in rings)
            {
                Transform ring = Clone(c, "EnergyCore/Ring01", "Ring0" + n++, c["EnergyCore"], Vector3.zero, new Vector3(r[1], r[2], 0f), r[0]);
                if (ring != null)
                {
                    c.Spins.Add(new TowerIdleAnimator.Spin { Target = ring, Axis = Vector3.up, DegreesPerSecond = r[3] });
                }
            }

            Transform outer = Part(c, "OuterOrbit", c["EnergyCore"], Vector3.zero, pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(14f, 0f, 0f)))
                {
                    pm.Torus(_purpleMetal, 1.02f, 0.045f, 48, 8);
                    pm.Torus(_glowViolet, 1.02f, 0.02f, 48, 6);
                    for (int i = 0; i < 3; i++)
                    {
                        using (pm.At(Dir(i * 120f) * 1.02f))
                        {
                            pm.Sphere(_glowMagenta, 0.07f, 12, 8);
                        }
                    }
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = outer, Axis = Vector3.up, DegreesPerSecond = 20f });
        }

        // ================================================================== Arc Tesla

        private static void TeslaCross(Ctx c)
        {
            Clone(c, "Rotator/Weapon", "Weapon2", c["Rotator"], new Vector3(0f, 0.96f, 0f), new Vector3(0f, 90f, 0f), 0.92f);
        }

        private static void TeslaArray(Ctx c)
        {
            Part(c, "TeslaNodes", c.Kit, Vector3.zero, pm =>
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = Dir(45f + i * 90f) * 0.84f + Vector3.up * c.Spec.Deck;
                    using (pm.At(p))
                    {
                        pm.Cylinder(_gunmetal, 0.09f, 0.06f, 0.42f, 10);
                        pm.Tube(_copper, ProcMesh.Helix(0.085f, 0.12f, 0.4f, 3f, 40), 0.016f, 5);
                        using (pm.At(new Vector3(0f, 0.5f, 0f)))
                        {
                            pm.Sphere(_glowCyan, 0.075f, 12, 8);
                        }
                    }
                }
            });
            Transform orb = Part(c, "OrbRings", c["EnergyCore"], Vector3.zero, pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(60f, 0f, 0f)))
                {
                    pm.Torus(_glowCyan, 0.3f, 0.014f, 28, 6);
                }

                using (pm.At(Vector3.zero, new Vector3(60f, 90f, 0f)))
                {
                    pm.Torus(_glowYellow, 0.3f, 0.014f, 28, 6);
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = orb, Axis = Vector3.up, DegreesPerSecond = 90f });
        }

        // ================================================================== Plasma Reactor

        private static void ReactorRing(Ctx c)
        {
            Part(c, "ChamberRing", c.Kit, new Vector3(0f, 0.84f, 0f), pm =>
            {
                pm.Torus(_white, 0.47f, 0.05f, 36, 8);
                pm.Torus(_glowMagenta, 0.475f, 0.02f, 36, 6);
            });
            Part(c, "Conduits", c.Kit, Vector3.zero, pm =>
            {
                foreach (float a in new[] { 128f, 232f })
                {
                    Vector3 from = Dir(a) * 0.78f + Vector3.up * 0.7f;
                    Vector3 to = Dir(a) * 0.32f + Vector3.up * 1.3f;
                    pm.Tube(_glowViolet, ProcMesh.Bezier(from, from + Vector3.up * 0.3f, to + Dir(a) * 0.25f, to, 12), 0.03f, 6);
                }
            });
        }

        private static void ReactorCore(Ctx c)
        {
            Transform core = Part(c, "FloatingCore", c.Kit, new Vector3(0f, 2.12f, 0f), pm =>
            {
                pm.Sphere(_glowMagenta, 0.16f, 16, 10);
                using (pm.At(Vector3.zero, new Vector3(70f, 0f, 0f)))
                {
                    pm.Torus(_glowCyan, 0.26f, 0.016f, 28, 6);
                }
            });
            c.Bobs.Add(new TowerIdleAnimator.Bob { Target = core, Amplitude = 0.06f, Period = 2.2f });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = core, Axis = Vector3.up, DegreesPerSecond = 60f });
            Part(c, "ConduitsElite", c.Kit, Vector3.zero, pm =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float a = 45f + i * 90f;
                    Vector3 from = Dir(a) * 1.12f + Vector3.up * 0.12f;
                    Vector3 to = Dir(a) * 0.4f + Vector3.up * 1.32f;
                    pm.Tube(_glowCyan, ProcMesh.Bezier(from, from + Vector3.up * 0.5f, to + Dir(a) * 0.4f, to, 12), 0.022f, 6);
                }
            });
        }

        // ================================================================== Quantum Missile

        private static void QuantumDualPod(Ctx c)
        {
            Clone(c, "Rotator/Weapon", "Weapon2", c["Rotator"], new Vector3(0f, 0.42f, 0.18f), Vector3.zero, 0.55f);
            AppendMuzzles(c, NewMuzzle(c["Rotator"], "FirePoint_Upper", new Vector3(0f, 0.62f, -0.4f)));
        }

        private static void QuantumArray(Ctx c)
        {
            Transform rotator = c["Rotator"];
            for (int i = -1; i <= 1; i += 2)
            {
                Clone(c, "Rotator/Weapon", i < 0 ? "PodL" : "PodR", rotator, new Vector3(i * 0.86f, 0.2f, 0.2f), new Vector3(0f, 0f, i * -8f), 0.4f);
            }

            Part(c, "PodBrackets", rotator, Vector3.zero, pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 0.7f, 0.16f, 0.2f)))
                    {
                        pm.Box(_darkSteel, new Vector3(0.3f, 0.08f, 0.26f));
                    }
                }
            });
            Transform radar = Part(c, "Radar", rotator, new Vector3(0f, 0.8f, 0.72f), pm =>
            {
                pm.Cylinder(_gunmetal, 0.035f, 0.03f, 0.3f, 8);
                using (pm.At(new Vector3(0f, 0.32f, 0f), new Vector3(-60f, 0f, 0f)))
                {
                    pm.Lathe(_white, P(0f, 0f, 0.26f, 0.08f, 0.29f, 0.11f), 20);
                    pm.Sphere(_glowOrange, 0.05f, 10, 6);
                }
            });
            c.Spins.Add(new TowerIdleAnimator.Spin { Target = radar, Axis = Vector3.up, DegreesPerSecond = 80f });
        }

        // ================================================================== Omega Annihilator

        private static void OmegaLongBarrel(Ctx c)
        {
            Transform rotator = c["Rotator"];
            Part(c, "BarrelExtension", rotator, new Vector3(0f, 0f, -1.06f), pm =>
            {
                using (pm.At(Vector3.zero, new Vector3(-90f, 0f, 0f)))
                {
                    pm.Cylinder(_black, 0.14f, 0.12f, 0.46f, 16);
                    foreach (float y in new[] { 0.14f, 0.38f })
                    {
                        using (pm.At(new Vector3(0f, y, 0f)))
                        {
                            pm.Torus(_gold, 0.15f, 0.025f, 20, 6);
                        }
                    }
                }
            });
            Clone(c, "Rotator/MuzzleCore", "MuzzleCoreTip", rotator, new Vector3(0f, 0f, -1.54f), Vector3.zero, 0.85f);
            Transform fire = c["Rotator/FirePoint"];
            if (fire != null)
            {
                fire.localPosition = new Vector3(fire.localPosition.x, fire.localPosition.y, -1.6f);
            }

            Part(c, "SideReactors", rotator, Vector3.zero, pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    using (pm.At(new Vector3(i * 0.7f, -0.05f, 0.15f)))
                    {
                        pm.Cylinder(_black, 0.13f, 0.13f, 0.06f, 14);
                        using (pm.At(new Vector3(0f, 0.06f, 0f)))
                        {
                            pm.Cylinder(_glass, 0.11f, 0.11f, 0.32f, 14, true, false, false);
                            pm.Cylinder(_glowCyan, 0.05f, 0.05f, 0.32f, 10);
                        }

                        using (pm.At(new Vector3(0f, 0.38f, 0f)))
                        {
                            pm.Cylinder(_gold, 0.13f, 0.08f, 0.07f, 14);
                        }
                    }
                }
            });
        }

        private static void OmegaRings(Ctx c)
        {
            Transform rotator = c["Rotator"];
            float[] zs = { -0.92f, -1.18f, -1.44f };
            for (int i = 0; i < zs.Length; i++)
            {
                Transform ring = Part(c, "BarrelRing" + i, rotator, new Vector3(0f, 0f, zs[i]), pm =>
                {
                    using (pm.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
                    {
                        pm.Torus(_gold, 0.3f - i * 0.03f, 0.028f, 28, 6);
                        pm.Torus(_glowCyan, 0.3f - i * 0.03f, 0.012f, 28, 6);
                    }
                });
                c.Spins.Add(new TowerIdleAnimator.Spin { Target = ring, Axis = Vector3.forward, DegreesPerSecond = i % 2 == 0 ? 90f : -90f });
            }

            Part(c, "GoldFins", rotator, Vector3.zero, pm =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    // Swept-back blades along the cannon's flanks.
                    using (pm.At(new Vector3(i * 0.66f, 0.18f, 0.3f), new Vector3(28f, 0f, i * -14f)))
                    {
                        pm.Box(_gold, new Vector3(0.035f, 0.16f, 0.6f));
                        using (pm.At(new Vector3(i * 0.02f, 0.02f, 0f)))
                        {
                            pm.Box(_glowCyan, new Vector3(0.01f, 0.04f, 0.46f));
                        }
                    }
                }
            });
        }
    }
}
