using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>SeaKit part 4 (2026-11-20, user brief "THE LOST ATLANTIS - ancient alien underwater kingdom"): weathered
    /// sandstone / limestone / marble architecture with aged gold and bronze, moss and coral growing on it, and only a
    /// little dim "ancient magic" light (aqua / mystic gold / relic blue glyphs). Built from shared stone modules
    /// (fluted column, broken column, stepped podium, pediment roof, low wall, coral / moss clumps, alien figure in
    /// five poses) so every building speaks the same architectural language. Prefabs PF_Sea_Anc_* (district pieces,
    /// road furniture, towers) and PF_Sea_Lm_* (Grand Temple, Royal Palace, Sunken Colosseum, Alien King Statue).
    /// Procedural low-poly placeholders with designed silhouettes - not final-quality sculpted assets.</summary>
    public static partial class SeaKit
    {
        private static Material _sandstone, _limestone, _marble, _gold, _bronzeAged, _stoneShadow, _moss, _mossLight, _coralPinkM,
            _coralOrangeM, _coralPurpleM, _pearlWhite, _stoneDark, _waterPool, _glyphAqua, _glyphGold, _relicBlue;

        private static void AncientPalette()
        {
            _sandstone = M("A_Sandstone", Hex(0xD9C59A), 0.18f);
            _limestone = M("A_Limestone", Hex(0xE4D7B8), 0.22f);
            _marble = M("A_Marble", Hex(0xC8D8CF), 0.35f);
            _gold = M("A_Gold", Hex(0xC9A45E), 0.55f, 0.55f);
            _bronzeAged = M("A_Bronze", Hex(0x688C7B), 0.4f, 0.35f);
            _stoneShadow = M("A_StoneShadow", Hex(0x647A77), 0.15f);
            _stoneDark = M("A_StoneDark", Hex(0x3E4C4E), 0.12f);
            _moss = Level05Atmosphere.Sea("A_Moss", Hex(0x428B64), 0.2f, 0f, default, 0.12f);
            _mossLight = M("A_MossLight", Hex(0x5DA57A), 0.2f);
            _coralPinkM = M("A_CoralPink", Hex(0xE58FA0), 0.3f);
            _coralOrangeM = M("A_CoralOrange", Hex(0xE8A16C), 0.3f);
            _coralPurpleM = M("A_CoralPurple", Hex(0x9368A6), 0.3f);
            _pearlWhite = M("A_PearlWhite", Hex(0xEDE9D8), 0.55f);
            _waterPool = M("A_PoolWater", Hex(0x247D87), 0.85f, 0f, Hex(0x6CD9CE) * 0.18f);
            _glyphAqua = G("A_GlyphAqua", Hex(0x6CD9CE), 1.4f);
            _glyphGold = G("A_GlyphGold", Hex(0xE4C572), 1.5f);
            _relicBlue = G("A_RelicBlue", Hex(0x7EBAE0), 1.7f);
        }

        // ------------------------------------------------------------------ stone modules

        /// <summary>Fluted column (12-sided shaft) on a square plinth with a torus base, a flared capital and an abacus
        /// slab. Origin = ground centre. mossBand adds a weathered green band low on the shaft.</summary>
        private static void Column(ProcMesh pm, Material stone, Material cap, float height, float radius, bool mossBand = false)
        {
            using (pm.At(new Vector3(0f, radius * 0.25f, 0f)))
            {
                pm.BevelBox(stone, new Vector3(radius * 2.6f, radius * 0.5f, radius * 2.6f), radius * 0.08f);
            }

            using (pm.At(new Vector3(0f, radius * 0.55f, 0f)))
            {
                pm.Torus(stone, radius * 1.05f, radius * 0.16f, 14, 5);
            }

            float shaftTop = height - radius * 0.9f;
            using (pm.At(new Vector3(0f, radius * 0.5f, 0f)))
            {
                pm.Cylinder(stone, radius, radius * 0.86f, shaftTop - radius * 0.5f, 12, false);
            }

            if (mossBand)
            {
                using (pm.At(new Vector3(0f, radius * 1.2f, 0f), Vector3.zero, new Vector3(1f, 0.6f, 1f)))
                {
                    pm.Torus(_moss, radius * 1.0f, radius * 0.2f, 12, 4);
                }
            }

            using (pm.At(new Vector3(0f, shaftTop, 0f)))
            {
                pm.Cylinder(cap, radius * 0.86f, radius * 1.25f, radius * 0.5f, 12, false);
                using (pm.At(new Vector3(0f, radius * 0.5f + radius * 0.2f, 0f)))
                {
                    pm.BevelBox(stone, new Vector3(radius * 2.7f, radius * 0.4f, radius * 2.7f), radius * 0.06f);
                }
            }
        }

        /// <summary>A column snapped part-way up: jagged top shards and a fallen drum beside it.</summary>
        private static void BrokenColumn(ProcMesh pm, Material stone, float height, float radius, CampaignRandom random)
        {
            using (pm.At(new Vector3(0f, radius * 0.25f, 0f)))
            {
                pm.BevelBox(stone, new Vector3(radius * 2.6f, radius * 0.5f, radius * 2.6f), radius * 0.08f);
            }

            using (pm.At(new Vector3(0f, radius * 0.5f, 0f)))
            {
                pm.Cylinder(stone, radius, radius * 0.92f, height, 12, false);
            }

            for (int i = 0; i < 3; i++)
            {
                using (pm.At(new Vector3(random.Range(-0.3f, 0.3f) * radius, height + radius * 0.5f, random.Range(-0.3f, 0.3f) * radius),
                    new Vector3(random.Range(-20f, 20f), i * 60f, random.Range(-20f, 20f))))
                {
                    pm.Crystal(stone, radius * 0.55f, radius * random.Range(0.5f, 1.1f), 0.05f, 5);
                }
            }

            using (pm.At(new Vector3(radius * 2.6f, radius * 0.85f, radius * 0.6f), new Vector3(0f, random.Range(0f, 90f), 90f)))
            {
                pm.Cylinder(stone, radius * 0.9f, radius * 0.9f, radius * 1.6f, 12, false);
            }

            using (pm.At(new Vector3(-radius * 0.2f, radius * 0.9f, radius * 1.05f), Vector3.zero, new Vector3(1f, 0.5f, 1f)))
            {
                pm.Sphere(_moss, radius * 0.45f, 7, 5);
            }
        }

        /// <summary>Stepped podium: tiers of shrinking bevelled slabs (origin = ground centre). Returns the top height.</summary>
        private static float Podium(ProcMesh pm, Material stone, float width, float depth, int tiers, float tierHeight, float inset)
        {
            float y = 0f;
            for (int i = 0; i < tiers; i++)
            {
                using (pm.At(new Vector3(0f, y + tierHeight * 0.5f, 0f)))
                {
                    pm.BevelBox(stone, new Vector3(width - i * inset * 2f, tierHeight, depth - i * inset * 2f), 0.06f);
                }

                y += tierHeight;
            }

            return y;
        }

        /// <summary>A flight of steps rising toward -Z from z = 0 (origin = bottom front centre).</summary>
        private static void Stairs(ProcMesh pm, Material stone, float width, int steps, float rise, float run)
        {
            for (int i = 0; i < steps; i++)
            {
                using (pm.At(new Vector3(0f, rise * (i + 0.5f), -run * (i + 0.5f) - run * (steps - i - 1) * 0.5f)))
                {
                    pm.Box(stone, new Vector3(width, rise, run * (steps - i)));
                }
            }
        }

        /// <summary>Triangular pediment roof (prism along Z): width across X, ridge height, length along Z; origin =
        /// centre of the roof base.</summary>
        private static void Pediment(ProcMesh pm, Material roof, float width, float height, float length)
        {
            using (pm.At(new Vector3(0f, 0f, length * 0.5f), new Vector3(-90f, 0f, 0f)))
            {
                pm.Extrude(roof, new[] { new Vector2(-width * 0.5f, 0f), new Vector2(width * 0.5f, 0f), new Vector2(0f, height) }, length);
            }
        }

        /// <summary>A few coral heads and a moss cushion growing on a corner / ledge at the current origin.</summary>
        private static void CoralClump(ProcMesh pm, float size, int seed)
        {
            Material[] corals = { _coralPinkM, _coralOrangeM, _coralPurpleM };
            for (int i = 0; i < 3; i++)
            {
                float a = (seed * 77 + i * 120) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * 0.35f;
                using (pm.At(p + Vector3.up * size * 0.25f, new Vector3(0f, i * 40f, 0f), new Vector3(1f, 0.8f, 1f)))
                {
                    pm.Sphere(corals[((seed + i) % 3 + 3) % 3], size * (0.28f + 0.08f * i), 7, 5);
                }
            }

            using (pm.At(new Vector3(0f, size * 0.08f, 0f), Vector3.zero, new Vector3(1f, 0.35f, 1f)))
            {
                pm.Sphere(_moss, size * 0.55f, 8, 5);
            }
        }

        private static void Glyphs(ProcMesh pm, Material glow, float width, float height, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = -width * 0.5f + width * (i + 0.5f) / count;
                using (pm.At(new Vector3(x, (i % 2) * height * 0.25f, 0f)))
                {
                    pm.Box(glow, new Vector3(width / count * 0.55f, height * (i % 3 == 0 ? 0.7f : 0.45f), 0.03f));
                }
            }
        }

        public enum Pose
        {
            Standing,
            Spear,
            OrbRaised,
            Seated,
        }

        /// <summary>Stylised alien figure in stone, ~4.2 units tall at scale 1 (origin = feet): long robe, slender
        /// torso, an elongated backswept head with large almond eye glyphs, a crest; poses for kings, warriors and
        /// guardians. Seated adds the throne.</summary>
        private static void AlienFigure(ProcMesh pm, Material stone, Material trim, Material eyes, Pose pose)
        {
            bool seated = pose == Pose.Seated;
            float hip = seated ? 1.5f : 1.8f;
            if (seated)
            {
                using (pm.At(new Vector3(0f, 0.7f, -0.25f)))
                {
                    pm.BevelBox(stone, new Vector3(1.9f, 1.4f, 1.5f), 0.08f);
                }

                using (pm.At(new Vector3(0f, 2.2f, -0.9f)))
                {
                    pm.BevelBox(stone, new Vector3(1.9f, 3.0f, 0.3f), 0.06f);
                    using (pm.At(new Vector3(0f, 1.6f, 0f)))
                    {
                        pm.Crystal(trim, 0.35f, 0.6f, 0.1f, 4);
                    }
                }

                foreach (float s in new[] { -0.55f, 0.55f })
                {
                    pm.Tube(stone, new[] { new Vector3(s * 0.55f, 1.45f, 0.05f), new Vector3(s * 0.55f, 1.45f, 0.75f), new Vector3(s * 0.55f, 0.1f, 0.85f) }, 0.2f, 6);
                }
            }
            else
            {
                pm.Lathe(stone, Profile(0.75f, 0f, 0.62f, 0.6f, 0.45f, hip, 0.32f, hip + 0.1f), 10, null, false);
            }

            // torso, belt, shoulders
            using (pm.At(new Vector3(0f, hip, 0f)))
            {
                pm.Lathe(stone, Profile(0.32f, 0f, 0.36f, 0.6f, 0.46f, 1.05f, 0.2f, 1.25f), 10, null, false);
                pm.Torus(trim, 0.33f, 0.06f, 12, 4);
            }

            float neck = hip + 1.25f;
            // elongated alien head sweeping back, eyes, crest
            Ellipsoid(pm, stone, new Vector3(0f, neck + 0.45f, -0.12f), new Vector3(0.32f, 0.5f, 0.45f), 10, 7);
            foreach (float s in new[] { -1f, 1f })
            {
                Ellipsoid(pm, eyes, new Vector3(s * 0.15f, neck + 0.48f, 0.27f), new Vector3(0.1f, 0.06f, 0.05f), 6, 4);
            }

            using (pm.At(new Vector3(0f, neck + 0.9f, -0.35f), new Vector3(-35f, 0f, 0f)))
            {
                pm.Crystal(trim, 0.12f, 0.5f, 0.05f, 4);
            }

            // arms
            Vector3 shoulderL = new Vector3(-0.48f, neck - 0.1f, 0f), shoulderR = new Vector3(0.48f, neck - 0.1f, 0f);
            switch (pose)
            {
                case Pose.Spear:
                    pm.Tube(stone, new[] { shoulderL, new Vector3(-0.6f, hip + 0.4f, 0.2f), new Vector3(-0.35f, hip + 0.1f, 0.35f) }, 0.12f, 6);
                    pm.Tube(stone, new[] { shoulderR, new Vector3(0.7f, neck - 0.3f, 0.3f), new Vector3(0.62f, neck + 0.2f, 0.35f) }, 0.12f, 6);
                    pm.Tube(trim, new[] { new Vector3(0.62f, 0.05f, 0.35f), new Vector3(0.62f, neck + 1.4f, 0.35f) }, 0.06f, 5);
                    using (pm.At(new Vector3(0.62f, neck + 1.4f, 0.35f)))
                    {
                        pm.Crystal(trim, 0.12f, 0.45f, 0.05f, 4);
                    }

                    break;
                case Pose.OrbRaised:
                    pm.Tube(stone, new[] { shoulderL, new Vector3(-0.55f, neck + 0.5f, 0.15f), new Vector3(-0.25f, neck + 1.05f, 0.2f) }, 0.12f, 6);
                    pm.Tube(stone, new[] { shoulderR, new Vector3(0.55f, neck + 0.5f, 0.15f), new Vector3(0.25f, neck + 1.05f, 0.2f) }, 0.12f, 6);
                    using (pm.At(new Vector3(0f, neck + 1.35f, 0.2f)))
                    {
                        pm.Sphere(_relicBlue, 0.38f, 12, 8);
                        pm.Torus(trim, 0.42f, 0.05f, 14, 4);
                    }

                    break;
                case Pose.Seated:
                    pm.Tube(stone, new[] { shoulderL, new Vector3(-0.6f, hip + 0.35f, 0.25f), new Vector3(-0.55f, hip + 0.05f, 0.65f) }, 0.12f, 6);
                    pm.Tube(stone, new[] { shoulderR, new Vector3(0.6f, hip + 0.4f, 0.25f), new Vector3(0.45f, hip + 0.7f, 0.6f) }, 0.12f, 6);
                    using (pm.At(new Vector3(0.45f, hip + 0.9f, 0.62f)))
                    {
                        pm.Sphere(_glyphGold, 0.26f, 10, 6);
                    }

                    break;
                default:
                    pm.Tube(stone, new[] { shoulderL, new Vector3(-0.6f, hip + 0.3f, 0.1f), new Vector3(-0.42f, hip - 0.1f, 0.15f) }, 0.12f, 6);
                    pm.Tube(stone, new[] { shoulderR, new Vector3(0.6f, hip + 0.3f, 0.1f), new Vector3(0.42f, hip - 0.1f, 0.15f) }, 0.12f, 6);
                    break;
            }
        }

        private static GameObject Anc(Result r, string name, ProcMesh pm) => Model(r, "Anc_" + name, pm);

        // ------------------------------------------------------------------ district pieces

        private static void Ancient(Result r, CampaignRandom random)
        {
            AncientVillage(r, random);
            AncientRoyal(r, random);
            AncientGardens(r, random);
            AncientRuins(r, random);
            AncientSanctuary(r, random);
            AncientRoad(r);
            AncientTowers(r, random);
            AncientLandmarks(r, random);
        }

        private static void AncientVillage(Result r, CampaignRandom random)
        {
            {
                // stone house: sandstone walls, a shallow limestone dome, arched door, dark windows, coral on the corners
                var pm = new ProcMesh();
                Podium(pm, _stoneShadow, 4.6f, 4.6f, 1, 0.3f, 0f);
                using (pm.At(new Vector3(0f, 0.3f, 0f)))
                {
                    pm.BevelBlock(_sandstone, new Vector3(4.0f, 2.8f, 4.0f), 0.12f);
                    using (pm.At(new Vector3(0f, 2.8f, 0f)))
                    {
                        pm.BevelBox(_limestone, new Vector3(4.3f, 0.25f, 4.3f), 0.05f);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            Dome(pm, _limestone, 1.7f, 1.3f, 14);
                            using (pm.At(new Vector3(0f, 1.3f, 0f)))
                            {
                                pm.Sphere(_gold, 0.16f, 8, 5);
                            }
                        }
                    }

                    using (pm.At(new Vector3(0f, 1.05f, 2.02f)))
                    {
                        pm.Arch(_limestone, 0.5f, 0.72f, 0.18f, 8, 1.05f);
                        using (pm.At(new Vector3(0f, -0.3f, -0.05f)))
                        {
                            pm.Box(_stoneDark, new Vector3(1.0f, 1.5f, 0.05f));
                        }
                    }

                    foreach (float x in new[] { -2.02f, 2.02f })
                    {
                        using (pm.At(new Vector3(x, 1.7f, 0f)))
                        {
                            pm.Box(_stoneDark, new Vector3(0.06f, 0.7f, 0.5f));
                        }
                    }
                }

                foreach (var (x, z) in new[] { (1.9f, 1.9f), (-1.9f, -1.9f) })
                {
                    using (pm.At(new Vector3(x, 0.3f, z)))
                    {
                        CoralClump(pm, 0.9f, (int)(x * 10));
                    }
                }

                Anc(r, "StoneHouse", pm);
            }

            {
                // round dome house: limestone drum, gold band, a big dome with moss, a little stair
                var pm = new ProcMesh();
                pm.Cylinder(_sandstone, 2.2f, 2.1f, 2.4f, 14, false);
                using (pm.At(new Vector3(0f, 2.0f, 0f)))
                {
                    pm.Torus(_gold, 2.13f, 0.1f, 18, 4);
                }

                using (pm.At(new Vector3(0f, 2.4f, 0f)))
                {
                    Dome(pm, _limestone, 2.3f, 1.9f, 16);
                    using (pm.At(new Vector3(0.6f, 1.55f, 0.4f), Vector3.zero, new Vector3(1f, 0.4f, 1f)))
                    {
                        pm.Sphere(_moss, 0.7f, 8, 5);
                    }
                }

                using (pm.At(new Vector3(0f, 0.9f, 2.05f)))
                {
                    pm.Arch(_limestone, 0.45f, 0.65f, 0.25f, 8, 0.9f);
                }

                using (pm.At(new Vector3(0f, 0f, 2.9f)))
                {
                    Stairs(pm, _stoneShadow, 1.5f, 2, 0.15f, 0.35f);
                }

                using (pm.At(new Vector3(-1.9f, 0f, 1.2f)))
                {
                    CoralClump(pm, 1.0f, 3);
                }

                Anc(r, "DomeHouse", pm);
            }

            {
                // stone lantern: square post with a gold-lit glyph lantern under a little roof
                var pm = new ProcMesh();
                pm.BevelBox(_stoneShadow, new Vector3(0.6f, 0.2f, 0.6f), 0.04f);
                using (pm.At(new Vector3(0f, 0.1f, 0f)))
                {
                    pm.Cylinder(_sandstone, 0.18f, 0.15f, 1.2f, 6, false);
                    using (pm.At(new Vector3(0f, 1.2f, 0f)))
                    {
                        pm.BevelBox(_limestone, new Vector3(0.5f, 0.45f, 0.5f), 0.04f);
                        using (pm.At(new Vector3(0f, 0f, 0f)))
                        {
                            pm.Box(_glyphGold, new Vector3(0.32f, 0.32f, 0.52f));
                            pm.Box(_glyphGold, new Vector3(0.52f, 0.32f, 0.32f));
                        }

                        using (pm.At(new Vector3(0f, 0.25f, 0f)))
                        {
                            pm.Cylinder(_bronzeAged, 0.45f, 0f, 0.35f, 4, false);
                        }
                    }
                }

                Anc(r, "StoneLamp", pm);
            }

            {
                // low garden wall: three blocks with a coping and coral growing over it (along X, 3.2 m)
                var pm = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-1.07f + i * 1.07f, 0.4f, 0f)))
                    {
                        pm.BevelBox(i == 1 ? _limestone : _sandstone, new Vector3(1.05f, 0.8f, 0.5f), 0.05f);
                    }
                }

                using (pm.At(new Vector3(0f, 0.85f, 0f)))
                {
                    pm.BevelBox(_limestone, new Vector3(3.3f, 0.12f, 0.6f), 0.03f);
                }

                using (pm.At(new Vector3(0.9f, 0.9f, 0.05f)))
                {
                    CoralClump(pm, 0.55f, 5);
                }

                Anc(r, "LowWall", pm);
            }
        }

        private static void AncientRoyal(Result r, CampaignRandom random)
        {
            {
                // shrine: two-tier marble podium, 4 x 3 fluted columns, pediment roof with a gold UFO relief, relic orb
                var pm = new ProcMesh();
                float top = Podium(pm, _marble, 6.0f, 7.4f, 2, 0.35f, 0.25f);
                using (pm.At(new Vector3(0f, 0f, 4.5f)))
                {
                    Stairs(pm, _limestone, 2.4f, 2, 0.35f, 0.4f);
                }

                foreach (float x in new[] { -2.1f, -0.7f, 0.7f, 2.1f })
                {
                    foreach (float z in new[] { -2.6f, 0f, 2.6f })
                    {
                        if (Mathf.Abs(x) < 1f && Mathf.Abs(z) < 0.1f)
                        {
                            continue;
                        }

                        using (pm.At(new Vector3(x, top, z)))
                        {
                            Column(pm, _limestone, _gold, 3.4f, 0.24f, z > 2f);
                        }
                    }
                }

                using (pm.At(new Vector3(0f, top + 3.45f, 0f)))
                {
                    pm.BevelBox(_sandstone, new Vector3(5.4f, 0.4f, 6.6f), 0.05f);
                    using (pm.At(new Vector3(0f, 0.2f, 0f)))
                    {
                        Pediment(pm, _limestone, 5.6f, 1.3f, 6.8f);
                    }

                    using (pm.At(new Vector3(0f, 0.65f, 3.42f), new Vector3(90f, 0f, 0f)))
                    {
                        pm.Cylinder(_gold, 0.5f, 0.5f, 0.05f, 14);
                    }

                    using (pm.At(new Vector3(0f, 0.75f, 3.44f), Vector3.zero, new Vector3(1f, 0.6f, 0.2f)))
                    {
                        pm.Sphere(_gold, 0.25f, 8, 5);
                    }
                }

                using (pm.At(new Vector3(0f, top + 1.2f, 0f)))
                {
                    pm.Cylinder(_stoneShadow, 0.45f, 0.35f, 0.9f, 8, false);
                    using (pm.At(new Vector3(0f, 1.35f, 0f)))
                    {
                        pm.Sphere(_relicBlue, 0.45f, 12, 8);
                    }
                }

                using (pm.At(new Vector3(2.7f, top, -3.2f)))
                {
                    CoralClump(pm, 1.1f, 7);
                }

                Anc(r, "Shrine", pm);
            }

            {
                // ancient fountain: three stone basins of falling size with still relic water and an orb-raising statue
                var pm = new ProcMesh();
                pm.Lathe(_sandstone, Profile(0f, 0f, 2.6f, 0f, 2.7f, 0.5f, 2.4f, 0.55f, 2.3f, 0.2f, 0f, 0.2f), 20, null, false);
                using (pm.At(new Vector3(0f, 0.32f, 0f)))
                {
                    pm.Cylinder(_waterPool, 2.35f, 2.35f, 0.02f, 20);
                }

                using (pm.At(new Vector3(0f, 0.2f, 0f)))
                {
                    pm.Cylinder(_limestone, 0.55f, 0.4f, 1.2f, 10, false);
                    using (pm.At(new Vector3(0f, 1.2f, 0f)))
                    {
                        pm.Lathe(_limestone, Profile(0f, 0f, 1.2f, 0.05f, 1.25f, 0.35f, 1.05f, 0.35f, 0f, 0.15f), 16, null, false);
                        using (pm.At(new Vector3(0f, 0.3f, 0f), Vector3.zero, Vector3.one * 0.55f))
                        {
                            AlienFigure(pm, _marble, _gold, _glyphAqua, Pose.OrbRaised);
                        }
                    }
                }

                using (pm.At(new Vector3(2.0f, 0.4f, 1.2f)))
                {
                    CoralClump(pm, 0.7f, 9);
                }

                Anc(r, "Fountain", pm);
            }

            {
                // royal gate: two stone pylons with gold caps, a carved lintel with glyphs, guardian statues in front
                var pm = new ProcMesh();
                foreach (float x in new[] { -2.6f, 2.6f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.NGon(_sandstone, 1.1f, 5.6f, 4, 0.25f, 45f);
                        using (pm.At(new Vector3(0f, 5.6f, 0f)))
                        {
                            pm.Cylinder(_gold, 0.65f, 0.2f, 0.6f, 4, false);
                        }
                    }

                    using (pm.At(new Vector3(x, 0f, 1.5f), Vector3.zero, Vector3.one * 0.62f))
                    {
                        AlienFigure(pm, _limestone, _gold, _glyphAqua, Pose.Spear);
                    }
                }

                using (pm.At(new Vector3(0f, 5.0f, 0f)))
                {
                    pm.BevelBox(_limestone, new Vector3(6.8f, 0.9f, 1.2f), 0.06f);
                    using (pm.At(new Vector3(0f, 0f, 0.62f)))
                    {
                        Glyphs(pm, _glyphGold, 4.2f, 0.5f, 7);
                    }
                }

                Anc(r, "RoyalGate", pm);
            }

            {
                // forgotten library: marble hall, a colonnade porch, a flat roof with a small dome, glowing stone tablets
                var pm = new ProcMesh();
                float top = Podium(pm, _sandstone, 6.4f, 5.6f, 1, 0.4f, 0f);
                using (pm.At(new Vector3(0f, top, -0.6f)))
                {
                    pm.BevelBlock(_marble, new Vector3(5.6f, 3.2f, 3.6f), 0.08f);
                    using (pm.At(new Vector3(0f, 3.2f, 0f)))
                    {
                        pm.BevelBox(_limestone, new Vector3(6.0f, 0.3f, 4.0f), 0.04f);
                        using (pm.At(new Vector3(0f, 0.15f, 0f)))
                        {
                            Dome(pm, _bronzeAged, 1.4f, 1.0f, 14);
                        }
                    }

                    using (pm.At(new Vector3(0f, 1.0f, 1.82f)))
                    {
                        pm.Arch(_limestone, 0.7f, 0.95f, 0.12f, 10, 1.0f);
                        pm.Box(_stoneDark, new Vector3(1.4f, 1.0f, 0.04f));
                    }
                }

                foreach (float x in new[] { -2.4f, -1.2f, 1.2f, 2.4f })
                {
                    using (pm.At(new Vector3(x, top, 1.9f)))
                    {
                        Column(pm, _limestone, _gold, 3.2f, 0.18f);
                    }
                }

                using (pm.At(new Vector3(0f, top + 3.25f, 1.9f)))
                {
                    pm.BevelBox(_limestone, new Vector3(6.0f, 0.3f, 0.6f), 0.03f);
                }

                foreach (float x in new[] { -2.2f, 2.2f })
                {
                    using (pm.At(new Vector3(x, top + 0.6f, 3.0f)))
                    {
                        pm.BevelBox(_stoneShadow, new Vector3(0.9f, 1.2f, 0.18f), 0.03f);
                        using (pm.At(new Vector3(0f, 0.05f, 0.1f)))
                        {
                            Glyphs(pm, _glyphAqua, 0.6f, 0.7f, 3);
                        }
                    }
                }

                Anc(r, "Library", pm);
            }

            {
                // goddess statue on a stepped pedestal (orb raised)
                var pm = new ProcMesh();
                float top = Podium(pm, _sandstone, 2.4f, 2.4f, 2, 0.4f, 0.25f);
                using (pm.At(new Vector3(0f, top, 0f), Vector3.zero, Vector3.one * 1.05f))
                {
                    AlienFigure(pm, _marble, _gold, _glyphAqua, Pose.OrbRaised);
                }

                using (pm.At(new Vector3(0.9f, top, 0.8f)))
                {
                    CoralClump(pm, 0.6f, 11);
                }

                Anc(r, "StatueGoddess", pm);
            }
        }

        private static void AncientGardens(Result r, CampaignRandom random)
        {
            {
                // colonnade: four columns carrying an architrave, the last one broken and fallen, moss and coral
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, 0.15f, 0f)))
                {
                    pm.BevelBox(_marble, new Vector3(7.2f, 0.3f, 1.6f), 0.05f);
                }

                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(-2.7f + i * 1.8f, 0.3f, 0f)))
                    {
                        if (i == 3)
                        {
                            BrokenColumn(pm, _limestone, 1.6f, 0.3f, random);
                        }
                        else
                        {
                            Column(pm, _limestone, _sandstone, 4.2f, 0.3f, i == 0);
                        }
                    }
                }

                using (pm.At(new Vector3(-0.9f, 4.65f, 0f)))
                {
                    pm.BevelBox(_sandstone, new Vector3(5.0f, 0.55f, 1.0f), 0.05f);
                    using (pm.At(new Vector3(0.6f, 0.3f, 0.2f)))
                    {
                        CoralClump(pm, 0.8f, 13);
                    }
                }

                Anc(r, "Colonnade", pm);
            }

            {
                // ceremonial pool: a stone rim round turquoise water, lotus-like coral cups, corner plinths with orbs
                var pm = new ProcMesh();
                pm.Extrude(_sandstone, ProcMesh.RoundedRect(5.4f, 3.6f, 0.4f), 0.5f, 0.08f);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.Extrude(_waterPool, ProcMesh.RoundedRect(4.6f, 2.8f, 0.3f), 0.02f);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-1.4f + i * 1.4f, 0.55f, (i % 2) * 0.6f - 0.3f)))
                    {
                        pm.Lathe(i == 1 ? _coralPinkM : _pearlWhite, Profile(0.05f, 0f, 0.35f, 0.15f, 0.4f, 0.3f), 8, a => 1f + 0.15f * Mathf.Cos(a * 5f), false);
                    }
                }

                foreach (var (x, z) in new[] { (-2.5f, -1.6f), (2.5f, -1.6f), (-2.5f, 1.6f), (2.5f, 1.6f) })
                {
                    using (pm.At(new Vector3(x, 0f, z)))
                    {
                        pm.BevelBox(_limestone, new Vector3(0.6f, 1.6f, 0.6f), 0.04f);
                        using (pm.At(new Vector3(0f, 0.95f, 0f)))
                        {
                            pm.Sphere(x < 0f ? _glyphAqua : _limestone, 0.2f, 8, 5);
                        }
                    }
                }

                Anc(r, "Pool", pm);
            }

            {
                // fallen column: three drums lying in the sand, a capital tipped over, moss
                var pm = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(-1.6f + i * 1.25f, 0.42f, i * 0.12f), new Vector3(0f, random.Range(-8f, 8f), 90f)))
                    {
                        pm.Cylinder(_limestone, 0.42f, 0.42f, 1.1f, 12, false);
                    }
                }

                using (pm.At(new Vector3(2.2f, 0.35f, 0.5f), new Vector3(15f, 30f, 0f)))
                {
                    pm.BevelBox(_sandstone, new Vector3(1.1f, 0.6f, 1.1f), 0.05f);
                }

                using (pm.At(new Vector3(-0.4f, 0.75f, 0.2f), Vector3.zero, new Vector3(1.4f, 0.35f, 1f)))
                {
                    pm.Sphere(_moss, 0.5f, 8, 5);
                }

                Anc(r, "FallenColumn", pm);
            }

            {
                // single broken column (scatter piece)
                var pm = new ProcMesh();
                BrokenColumn(pm, _limestone, 2.4f, 0.38f, random);
                Anc(r, "BrokenColumn", pm);
            }
        }

        private static void AncientRuins(Result r, CampaignRandom random)
        {
            {
                // ruined wall: stepped, broken top, a collapsed heap, moss
                var pm = new ProcMesh();
                float[] heights = { 2.8f, 3.4f, 2.2f, 1.2f, 0.6f };
                for (int i = 0; i < heights.Length; i++)
                {
                    using (pm.At(new Vector3(-2.4f + i * 1.2f, heights[i] * 0.5f, 0f)))
                    {
                        pm.BevelBox(i % 2 == 0 ? _sandstone : _stoneShadow, new Vector3(1.18f, heights[i], 0.8f), 0.06f);
                    }
                }

                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(1.4f + random.Range(-0.6f, 1.2f), 0.25f, random.Range(0.5f, 1.3f)), new Vector3(0f, random.Range(0f, 90f), random.Range(-10f, 10f))))
                    {
                        pm.BevelBox(_sandstone, new Vector3(0.7f, 0.5f, 0.5f), 0.05f);
                    }
                }

                using (pm.At(new Vector3(-1.2f, 3.4f, 0f), Vector3.zero, new Vector3(1.4f, 0.4f, 0.8f)))
                {
                    pm.Sphere(_moss, 0.6f, 8, 5);
                }

                using (pm.At(new Vector3(-2.5f, 0f, 0.6f)))
                {
                    CoralClump(pm, 0.8f, 17);
                }

                Anc(r, "RuinWall", pm);
            }

            {
                // broken arch: an arch of voussoir blocks with the top keystones fallen into the sand
                var pm = new ProcMesh();
                foreach (float x in new[] { -2.2f, 2.2f })
                {
                    using (pm.At(new Vector3(x, 1.4f, 0f)))
                    {
                        pm.BevelBox(_sandstone, new Vector3(0.9f, 2.8f, 0.9f), 0.06f);
                    }
                }

                for (int i = 0; i <= 8; i++)
                {
                    if (i == 4 || i == 5)
                    {
                        continue; // the missing keystones
                    }

                    float a = Mathf.Lerp(180f, 0f, i / 8f) * Mathf.Deg2Rad;
                    using (pm.At(new Vector3(Mathf.Cos(a) * 2.2f, 2.8f + Mathf.Sin(a) * 2.2f, 0f), new Vector3(0f, 0f, Mathf.Lerp(-90f, 90f, i / 8f))))
                    {
                        pm.BevelBox(i % 2 == 0 ? _limestone : _sandstone, new Vector3(0.6f, 0.85f, 0.85f), 0.05f);
                    }
                }

                foreach (float x in new[] { 0.6f, 1.6f })
                {
                    using (pm.At(new Vector3(x, 0.3f, 1.0f), new Vector3(20f, x * 40f, 10f)))
                    {
                        pm.BevelBox(_limestone, new Vector3(0.6f, 0.6f, 0.85f), 0.05f);
                    }
                }

                using (pm.At(new Vector3(-2.2f, 2.8f, 0f), Vector3.zero, new Vector3(1f, 0.4f, 1f)))
                {
                    pm.Sphere(_moss, 0.55f, 8, 5);
                }

                Anc(r, "BrokenArch", pm);
            }

            {
                // giant head: a colossal alien head half buried in the sand, crested, eye glyphs dimmed
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, 0.6f, 0f), new Vector3(-18f, 0f, 12f)))
                {
                    Ellipsoid(pm, _sandstone, new Vector3(0f, 0.6f, -0.3f), new Vector3(1.6f, 2.2f, 1.9f), 12, 9);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Ellipsoid(pm, _glyphAqua, new Vector3(s * 0.7f, 0.9f, 1.32f), new Vector3(0.42f, 0.22f, 0.15f), 8, 5);
                    }

                    using (pm.At(new Vector3(0f, 2.7f, -1.2f), new Vector3(-40f, 0f, 0f)))
                    {
                        pm.Crystal(_gold, 0.4f, 1.4f, 0.1f, 4);
                    }
                }

                using (pm.At(Vector3.zero, Vector3.zero, new Vector3(1f, 0.25f, 1f)))
                {
                    pm.Sphere(_sandstone, 2.4f, 12, 6);
                }

                using (pm.At(new Vector3(1.4f, 0.2f, 1.0f)))
                {
                    CoralClump(pm, 1.0f, 19);
                }

                Anc(r, "GiantHead", pm);
            }

            {
                // rubble: tumbled carved blocks and a column drum
                var pm = new ProcMesh();
                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(new Vector3(random.Range(-1.2f, 1.2f), 0.25f + (i == 5 ? 0.45f : 0f), random.Range(-1f, 1f)), new Vector3(random.Range(-12f, 12f), random.Range(0f, 90f), random.Range(-12f, 12f))))
                    {
                        pm.BevelBox(i % 2 == 0 ? _sandstone : _limestone, new Vector3(random.Range(0.5f, 0.9f), 0.5f, random.Range(0.4f, 0.7f)), 0.05f);
                    }
                }

                Anc(r, "Rubble", pm);
            }

            {
                // stele: a carved stone tablet with softly glowing glyph lines
                var pm = new ProcMesh();
                pm.BevelBox(_stoneShadow, new Vector3(1.4f, 0.3f, 0.8f), 0.04f);
                using (pm.At(new Vector3(0f, 1.3f, 0f)))
                {
                    pm.BevelBox(_sandstone, new Vector3(1.0f, 2.2f, 0.32f), 0.06f);
                    using (pm.At(new Vector3(0f, 1.15f, 0f), new Vector3(0f, 0f, 0f), new Vector3(1f, 0.5f, 0.32f)))
                    {
                        pm.Sphere(_sandstone, 0.5f, 10, 5);
                    }

                    using (pm.At(new Vector3(0f, 0.1f, 0.17f)))
                    {
                        Glyphs(pm, _glyphAqua, 0.7f, 1.2f, 4);
                    }
                }

                Anc(r, "Stele", pm);
            }
        }

        private static void AncientSanctuary(Result r, CampaignRandom random)
        {
            {
                // sanctuary pillar: a dark monolith with a relic-blue glyph band and a gold cap
                var pm = new ProcMesh();
                pm.NGon(_stoneShadow, 1.0f, 0.5f, 6, 0.1f);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.NGon(_stoneDark, 0.65f, 5.4f, 6, 0.18f);
                    using (pm.At(new Vector3(0f, 3.4f, 0f)))
                    {
                        pm.Torus(_relicBlue, 0.6f, 0.05f, 12, 3);
                    }

                    using (pm.At(new Vector3(0f, 5.4f, 0f)))
                    {
                        pm.Crystal(_gold, 0.35f, 0.7f, 0.05f, 6);
                    }
                }

                using (pm.At(new Vector3(0.7f, 0.4f, 0.5f)))
                {
                    CoralClump(pm, 0.7f, 23);
                }

                Anc(r, "SanctuaryPillar", pm);
            }

            {
                // crystal shrine: four stone posts and a lintel ring caging a relic crystal
                var pm = new ProcMesh();
                Podium(pm, _stoneShadow, 3.0f, 3.0f, 2, 0.3f, 0.3f);
                foreach (var (x, z) in new[] { (-1.0f, -1.0f), (1.0f, -1.0f), (-1.0f, 1.0f), (1.0f, 1.0f) })
                {
                    using (pm.At(new Vector3(x, 0.6f, z)))
                    {
                        pm.Cylinder(_sandstone, 0.18f, 0.15f, 2.6f, 6, false);
                    }
                }

                using (pm.At(new Vector3(0f, 3.2f, 0f)))
                {
                    pm.Torus(_gold, 1.42f, 0.12f, 16, 4);
                }

                using (pm.At(new Vector3(0f, 1.6f, 0f)))
                {
                    pm.Crystal(_relicBlue, 0.45f, 1.0f, 0.6f, 6, 0.3f);
                }

                Anc(r, "CrystalShrine", pm);
            }

            {
                // guardian statue: a spear-bearing alien warrior on a pedestal
                var pm = new ProcMesh();
                float top = Podium(pm, _stoneShadow, 2.0f, 2.0f, 2, 0.4f, 0.2f);
                using (pm.At(new Vector3(0f, top, 0f), Vector3.zero, Vector3.one * 1.1f))
                {
                    AlienFigure(pm, _sandstone, _gold, _glyphAqua, Pose.Spear);
                }

                Anc(r, "StatueGuardian", pm);
            }
        }

        private static void AncientRoad(Result r)
        {
            {
                // road bollard: a carved stone post with a tiny gold glyph
                var pm = new ProcMesh();
                pm.NGon(_stoneShadow, 0.28f, 0.15f, 6, 0.04f);
                using (pm.At(new Vector3(0f, 0.15f, 0f)))
                {
                    pm.Cylinder(_sandstone, 0.18f, 0.14f, 0.65f, 6, false);
                    using (pm.At(new Vector3(0f, 0.65f, 0f)))
                    {
                        pm.Cylinder(_limestone, 0.2f, 0.06f, 0.2f, 6, false);
                    }

                    using (pm.At(new Vector3(0f, 0.45f, 0.17f)))
                    {
                        pm.Box(_glyphGold, new Vector3(0.1f, 0.14f, 0.02f));
                    }
                }

                Anc(r, "Bollard", pm);
            }

            {
                // road arch: a stone arch over the lane (opening along Z, 7.4 m clear span) with a glyph keystone
                var pm = new ProcMesh();
                pm.Arch(_sandstone, 3.7f, 4.3f, 0.9f, 14, 0.5f);
                using (pm.At(new Vector3(0f, 4.1f, 0.46f)))
                {
                    pm.BevelBox(_limestone, new Vector3(0.7f, 0.8f, 0.1f), 0.03f);
                    using (pm.At(new Vector3(0f, 0f, 0.06f)))
                    {
                        pm.Box(_glyphGold, new Vector3(0.25f, 0.4f, 0.02f));
                    }
                }

                foreach (float x in new[] { -4.0f, 4.0f })
                {
                    using (pm.At(new Vector3(x, -0.5f, 0f)))
                    {
                        pm.BevelBox(_stoneShadow, new Vector3(1.2f, 0.4f, 1.3f), 0.05f);
                    }

                    using (pm.At(new Vector3(x, 0.4f, 0.5f)))
                    {
                        CoralClump(pm, 0.6f, (int)x + 30);
                    }
                }

                using (pm.At(new Vector3(-2.6f, 3.4f, 0f), Vector3.zero, new Vector3(1f, 0.4f, 1f)))
                {
                    pm.Sphere(_moss, 0.5f, 8, 5);
                }

                Anc(r, "RoadArch", pm);
            }
        }

        private static void AncientTowers(Result r, CampaignRandom random)
        {
            {
                // watch tower: tapering square stone tower, string courses, crenellated top
                var pm = new ProcMesh();
                pm.NGon(_stoneShadow, 2.1f, 0.6f, 4, 0.1f, 45f);
                using (pm.At(new Vector3(0f, 0.6f, 0f)))
                {
                    pm.NGon(_sandstone, 1.7f, 6.4f, 4, 0.25f, 45f);
                    for (int i = 1; i <= 2; i++)
                    {
                        using (pm.At(new Vector3(0f, i * 2.1f, 0f)))
                        {
                            pm.NGon(_limestone, 1.7f - i * 0.09f + 0.06f, 0.18f, 4, 0f, 45f);
                        }
                    }

                    using (pm.At(new Vector3(0f, 6.4f, 0f)))
                    {
                        pm.NGon(_limestone, 1.65f, 0.3f, 4, 0f, 45f);
                        for (int i = 0; i < 8; i++)
                        {
                            int side = i / 2;
                            Vector3 p = side switch
                            {
                                0 => new Vector3(-0.8f + (i % 2) * 1.6f, 0f, 1.0f),
                                1 => new Vector3(1.0f, 0f, -0.8f + (i % 2) * 1.6f),
                                2 => new Vector3(0.8f - (i % 2) * 1.6f, 0f, -1.0f),
                                _ => new Vector3(-1.0f, 0f, 0.8f - (i % 2) * 1.6f),
                            };
                            using (pm.At(p + Vector3.up * 0.55f))
                            {
                                pm.BevelBox(_sandstone, new Vector3(0.45f, 0.5f, 0.45f), 0.04f);
                            }
                        }
                    }

                    using (pm.At(new Vector3(0f, 4.4f, 1.18f)))
                    {
                        pm.Arch(_stoneDark, 0.22f, 0.36f, 0.06f, 6, 0.4f);
                    }
                }

                using (pm.At(new Vector3(1.4f, 0.6f, 1.2f)))
                {
                    CoralClump(pm, 1.0f, 29);
                }

                Anc(r, "WatchTower", pm);
            }

            {
                // lighthouse: round stone tower, gallery, a mystic-gold lantern under a bronze cap
                var pm = new ProcMesh();
                pm.Cylinder(_stoneShadow, 2.0f, 2.0f, 0.5f, 12, false);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.Cylinder(_limestone, 1.6f, 1.1f, 6.2f, 14, false);
                    foreach (float y in new[] { 2.0f, 4.0f })
                    {
                        using (pm.At(new Vector3(0f, y, 0f)))
                        {
                            pm.Torus(_sandstone, 1.6f - y * 0.08f, 0.1f, 16, 4);
                        }
                    }

                    using (pm.At(new Vector3(0f, 6.2f, 0f)))
                    {
                        pm.Cylinder(_sandstone, 1.5f, 1.5f, 0.25f, 14);
                        using (pm.At(new Vector3(0f, 0.25f, 0f)))
                        {
                            pm.Cylinder(_glyphGold, 0.65f, 0.65f, 0.9f, 10);
                            using (pm.At(new Vector3(0f, 0.9f, 0f)))
                            {
                                pm.Cylinder(_bronzeAged, 0.95f, 0.1f, 0.8f, 10, false);
                            }
                        }
                    }
                }

                Anc(r, "Lighthouse", pm);
            }

            {
                // giant broken column for the skyline (16 m)
                var pm = new ProcMesh();
                BrokenColumn(pm, _limestone, 15f, 1.3f, random);
                using (pm.At(new Vector3(0f, 6f, 0f), Vector3.zero, new Vector3(1f, 0.5f, 1f)))
                {
                    pm.Torus(_moss, 1.3f, 0.3f, 14, 4);
                }

                Anc(r, "GiantColumn", pm);
            }
        }

        // ------------------------------------------------------------------ landmarks

        private static void AncientLandmarks(Result r, CampaignRandom random)
        {
            {
                // THE GRAND ATLANTIS TEMPLE: three-tier podium, a front stair, a 6 x 8 peristyle, the cella, a pediment
                // roof with a gold UFO relief and acroteria, the ancient energy orb glowing between the front columns
                var pm = new ProcMesh();
                float top = Podium(pm, _sandstone, 13f, 17f, 3, 0.6f, 0.6f);
                using (pm.At(new Vector3(0f, 0f, 10.3f)))
                {
                    Stairs(pm, _limestone, 5.0f, 3, 0.6f, 0.6f);
                }

                float w = 13f - 3.6f, d = 17f - 3.6f;
                for (int i = 0; i < 6; i++)
                {
                    foreach (float z in new[] { -d * 0.5f + 0.6f, d * 0.5f - 0.6f })
                    {
                        using (pm.At(new Vector3(-w * 0.5f + 0.6f + i * (w - 1.2f) / 5f, top, z)))
                        {
                            Column(pm, _limestone, _gold, 6.0f, 0.42f, i % 2 == 0);
                        }
                    }
                }

                for (int i = 1; i < 7; i++)
                {
                    foreach (float x in new[] { -w * 0.5f + 0.6f, w * 0.5f - 0.6f })
                    {
                        using (pm.At(new Vector3(x, top, -d * 0.5f + 0.6f + i * (d - 1.2f) / 7f)))
                        {
                            Column(pm, _limestone, _gold, 6.0f, 0.42f);
                        }
                    }
                }

                using (pm.At(new Vector3(0f, top, -1.2f)))
                {
                    pm.BevelBlock(_marble, new Vector3(w - 3.4f, 5.0f, d - 6.0f), 0.1f);
                    using (pm.At(new Vector3(0f, 1.8f, (d - 6.0f) * 0.5f + 0.02f)))
                    {
                        pm.Arch(_gold, 1.1f, 1.35f, 0.1f, 10, 1.8f);
                        pm.Box(_stoneDark, new Vector3(2.2f, 2.0f, 0.04f));
                    }
                }

                using (pm.At(new Vector3(0f, top + 1.4f, 3.6f)))
                {
                    pm.Cylinder(_stoneShadow, 0.7f, 0.55f, 1.6f, 8, false);
                    using (pm.At(new Vector3(0f, 2.3f, 0f)))
                    {
                        pm.Sphere(_relicBlue, 0.8f, 14, 10);
                        pm.Torus(_gold, 0.95f, 0.08f, 16, 4);
                    }
                }

                using (pm.At(new Vector3(0f, top + 6.05f, 0f)))
                {
                    pm.BevelBox(_sandstone, new Vector3(w + 0.6f, 0.8f, d + 0.6f), 0.08f);
                    using (pm.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        Pediment(pm, _limestone, w + 0.8f, 2.6f, d + 0.8f);
                        using (pm.At(new Vector3(0f, 1.0f, (d + 0.8f) * 0.5f + 0.02f), new Vector3(90f, 0f, 0f)))
                        {
                            pm.Cylinder(_gold, 1.0f, 1.0f, 0.06f, 18);
                        }

                        using (pm.At(new Vector3(0f, 1.15f, (d + 0.8f) * 0.5f + 0.05f), Vector3.zero, new Vector3(1f, 0.55f, 0.2f)))
                        {
                            pm.Sphere(_gold, 0.5f, 10, 6);
                        }

                        foreach (float x in new[] { -(w + 0.8f) * 0.5f, 0f, (w + 0.8f) * 0.5f })
                        {
                            foreach (float z in new[] { -(d + 0.8f) * 0.5f, (d + 0.8f) * 0.5f })
                            {
                                using (pm.At(new Vector3(x, x == 0f ? 2.6f : 0f, z)))
                                {
                                    pm.Crystal(_gold, 0.3f, 0.8f, 0.05f, 4);
                                }
                            }
                        }
                    }
                }

                foreach (var (x, z) in new[] { (6.0f, 8.0f), (-6.2f, -8.2f), (-6.0f, 7.6f), (5.8f, -7.9f) })
                {
                    using (pm.At(new Vector3(x, top, z)))
                    {
                        CoralClump(pm, 1.6f, (int)(x + z));
                    }
                }

                Model(r, "Lm_GrandTemple", pm);
            }

            {
                // THE ANCIENT ROYAL PALACE: wide podium and stair, the great hall with a front colonnade and balconies,
                // a gold-banded stone dome, two side towers with small domes, flanking king statues and two sunken pools
                var pm = new ProcMesh();
                float top = Podium(pm, _limestone, 20f, 14f, 2, 0.6f, 0.5f);
                using (pm.At(new Vector3(0f, 0f, 8.4f)))
                {
                    Stairs(pm, _sandstone, 6f, 2, 0.6f, 0.7f);
                }

                using (pm.At(new Vector3(0f, top, -1.5f)))
                {
                    pm.BevelBlock(_sandstone, new Vector3(10f, 5.2f, 8f), 0.12f);
                    using (pm.At(new Vector3(0f, 5.2f, 0f)))
                    {
                        pm.BevelBox(_limestone, new Vector3(10.6f, 0.4f, 8.6f), 0.05f);
                        using (pm.At(new Vector3(0f, 0.2f, 0f)))
                        {
                            pm.Cylinder(_limestone, 3.4f, 3.4f, 1.0f, 18);
                            using (pm.At(new Vector3(0f, 1.0f, 0f)))
                            {
                                Dome(pm, _marble, 3.5f, 3.6f, 20);
                                pm.Torus(_gold, 3.45f, 0.14f, 22, 4);
                                using (pm.At(new Vector3(0f, 3.6f, 0f)))
                                {
                                    pm.Cylinder(_gold, 0.3f, 0.05f, 1.2f, 6, false);
                                }

                                using (pm.At(new Vector3(1.6f, 2.4f, 1.3f), Vector3.zero, new Vector3(1f, 0.45f, 1f)))
                                {
                                    pm.Sphere(_moss, 0.9f, 8, 5);
                                }
                            }
                        }
                    }

                    using (pm.At(new Vector3(0f, 2.0f, 4.02f)))
                    {
                        pm.Arch(_gold, 1.3f, 1.6f, 0.1f, 10, 2.0f);
                        pm.Box(_stoneDark, new Vector3(2.6f, 2.4f, 0.04f));
                    }

                    // balconies on the front face
                    foreach (float x in new[] { -3.4f, 3.4f })
                    {
                        using (pm.At(new Vector3(x, 3.4f, 4.4f)))
                        {
                            pm.BevelBox(_limestone, new Vector3(2.2f, 0.2f, 0.9f), 0.03f);
                            KitParts.Railing(pm, _gold, 2.0f, 0.5f);
                        }
                    }
                }

                for (int i = 0; i < 8; i++)
                {
                    using (pm.At(new Vector3(-4.6f + i * (9.2f / 7f), top, 3.6f)))
                    {
                        Column(pm, _limestone, _gold, 2.9f, 0.26f);
                    }
                }

                foreach (float x in new[] { -7.6f, 7.6f })
                {
                    using (pm.At(new Vector3(x, top, -2.5f)))
                    {
                        pm.Cylinder(_sandstone, 1.5f, 1.3f, 7.6f, 12, false);
                        using (pm.At(new Vector3(0f, 7.6f, 0f)))
                        {
                            pm.Torus(_gold, 1.32f, 0.09f, 14, 4);
                            Dome(pm, _marble, 1.4f, 1.5f, 14);
                            using (pm.At(new Vector3(0f, 1.5f, 0f)))
                            {
                                pm.Sphere(_glyphGold, 0.18f, 8, 5);
                            }
                        }

                        using (pm.At(new Vector3(0f, 5.0f, 1.32f)))
                        {
                            pm.Arch(_stoneDark, 0.25f, 0.4f, 0.06f, 6, 0.5f);
                        }
                    }

                    using (pm.At(new Vector3(x * 0.55f, top, 5.6f), Vector3.zero, Vector3.one * 0.9f))
                    {
                        AlienFigure(pm, _marble, _gold, _glyphAqua, Pose.Spear);
                    }

                    using (pm.At(new Vector3(x * 0.95f, top, 4.6f)))
                    {
                        pm.Extrude(_sandstone, ProcMesh.RoundedRect(3.0f, 2.2f, 0.3f), 0.35f, 0.05f);
                        using (pm.At(new Vector3(0f, 0.35f, 0f)))
                        {
                            pm.Extrude(_waterPool, ProcMesh.RoundedRect(2.5f, 1.7f, 0.25f), 0.02f);
                        }
                    }
                }

                foreach (var (x, z) in new[] { (9.4f, -6.2f), (-9.6f, 6.2f), (-9.2f, -6.4f) })
                {
                    using (pm.At(new Vector3(x, top, z)))
                    {
                        CoralClump(pm, 1.5f, (int)(x * 3f + z));
                    }
                }

                Model(r, "Lm_RoyalPalace", pm);
            }

            {
                // THE SUNKEN COLOSSEUM: two tiers of arches round a sand arena, a seating bowl inside, the north-east
                // stretch collapsed; warrior statues at the four gates, kelp in the arena
                var pm = new ProcMesh();
                const float radius = 9.5f;
                const int bays = 28;
                using (pm.At(new Vector3(0f, 0.02f, 0f)))
                {
                    pm.Cylinder(_sandstone, radius - 2.6f, radius - 2.6f, 0.08f, 32);
                }

                pm.Lathe(_limestone, Profile(radius - 2.6f, 0.1f, radius - 2.6f, 0.7f, radius - 1.9f, 0.7f, radius - 1.9f, 1.4f, radius - 1.2f, 1.4f,
                    radius - 1.2f, 2.1f, radius - 0.6f, 2.1f, radius - 0.6f, 2.6f, radius - 0.4f, 0.1f), 32, null, false);
                for (int i = 0; i < bays; i++)
                {
                    float a = i * 360f / bays;
                    bool collapsed = a > 30f && a < 85f;
                    float h = collapsed ? (a < 55f ? 1.2f : 2.4f) : 0f;
                    using (pm.At(Around(a, radius, 0f), new Vector3(0f, 90f - a, 0f)))
                    {
                        // pier
                        using (pm.At(new Vector3(-0.95f, 0f, 0f)))
                        {
                            float pier = collapsed ? h : 6.2f;
                            using (pm.At(new Vector3(0f, pier * 0.5f, 0f)))
                            {
                                pm.BevelBox(i % 4 == 0 ? _sandstone : _limestone, new Vector3(0.6f, pier, 1.1f), 0.05f);
                            }
                        }

                        if (!collapsed)
                        {
                            foreach (float y in new[] { 2.4f, 5.2f })
                            {
                                using (pm.At(new Vector3(0f, y, 0f)))
                                {
                                    pm.Arch(_limestone, 0.72f, 1.0f, 1.0f, 6, 0f);
                                }

                                using (pm.At(new Vector3(0f, y + 1.1f, 0f)))
                                {
                                    pm.Box(_sandstone, new Vector3(2.15f, 0.25f, 1.1f));
                                }
                            }
                        }
                        else
                        {
                            using (pm.At(new Vector3(0.3f, 0.25f, 0.9f), new Vector3(0f, a, 12f)))
                            {
                                pm.BevelBox(_sandstone, new Vector3(1.0f, 0.5f, 0.8f), 0.05f);
                            }
                        }
                    }
                }

                for (int g = 0; g < 4; g++)
                {
                    using (pm.At(Around(g * 90f + 135f, radius + 1.6f, 0f), new Vector3(0f, 90f - (g * 90f + 135f) + 180f, 0f)))
                    {
                        Podium(pm, _stoneShadow, 1.6f, 1.6f, 1, 0.5f, 0f);
                        using (pm.At(new Vector3(0f, 0.5f, 0f), Vector3.zero, Vector3.one * 0.95f))
                        {
                            AlienFigure(pm, _sandstone, _gold, _glyphAqua, Pose.Spear);
                        }
                    }
                }

                for (int k = 0; k < 6; k++)
                {
                    Vector3 p = Around(k * 60f + random.Range(-15f, 15f), random.Range(1.5f, 5.5f), 0.1f);
                    var stalk = new List<Vector3>();
                    for (int s = 0; s <= 5; s++)
                    {
                        stalk.Add(p + new Vector3(Mathf.Sin(s * 1.3f + k) * 0.25f, s * 0.55f, Mathf.Cos(s * 1.1f + k) * 0.2f));
                    }

                    pm.Tube(_moss, stalk, 0.08f, 5, true, 0.03f);
                }

                foreach (float a in new[] { 200f, 300f })
                {
                    using (pm.At(Around(a, radius - 0.2f, 6.4f)))
                    {
                        CoralClump(pm, 1.3f, (int)a);
                    }
                }

                Model(r, "Lm_Colosseum", pm);
            }

            {
                // THE ALIEN KING: a colossal seated king on his throne holding the mystic-gold orb, on a stepped dais
                var pm = new ProcMesh();
                float top = Podium(pm, _sandstone, 9f, 9f, 3, 0.7f, 0.6f);
                using (pm.At(new Vector3(0f, 0f, 6.0f)))
                {
                    Stairs(pm, _limestone, 3.6f, 3, 0.7f, 0.5f);
                }

                using (pm.At(new Vector3(0f, top, -0.4f), Vector3.zero, Vector3.one * 2.6f))
                {
                    AlienFigure(pm, _limestone, _gold, _glyphAqua, Pose.Seated);
                }

                foreach (float x in new[] { -3.6f, 3.6f })
                {
                    using (pm.At(new Vector3(x, top, 2.6f)))
                    {
                        pm.Cylinder(_bronzeAged, 0.5f, 0.4f, 1.4f, 8, false);
                        using (pm.At(new Vector3(0f, 1.4f, 0f)))
                        {
                            pm.Lathe(_bronzeAged, Profile(0.2f, 0f, 0.6f, 0.2f, 0.55f, 0.45f), 8, null, false);
                            using (pm.At(new Vector3(0f, 0.3f, 0f)))
                            {
                                pm.Sphere(_glyphGold, 0.3f, 8, 5);
                            }
                        }
                    }
                }

                using (pm.At(new Vector3(3.2f, top, -3.0f)))
                {
                    CoralClump(pm, 1.6f, 41);
                }

                using (pm.At(new Vector3(-3.4f, 0.2f, 4.4f)))
                {
                    CoralClump(pm, 1.2f, 43);
                }

                Model(r, "Lm_AlienKing", pm);
            }
        }
    }
}
