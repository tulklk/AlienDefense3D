using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>SeaKit part 3 (2026-11-19 visual overhaul): Level 05 ambient marine life - 28 species with their own
    /// silhouettes (PF_Sea_Fauna_*) and three extra city vehicles (PF_Sea_Veh_*). Low-poly stylised, forward +Z,
    /// pivot = body centre. Moving parts are separate children named for AlienDefense.Environment.MarineSwimmer
    /// (Tail / FinL / FinR / WingL / WingR / Bell / Seg_N / Leg_N / Arm_N), so one component animates a whole school
    /// with transform rotations only (no Animator, no skinning). All decorative: no colliders, never enemies.
    ///   Reef fish (school): Clownfish, BlueTang, Angelfish, Butterflyfish, Parrotfish, Lionfish
    ///   Medium: SeaTurtle, Stingray, Manta, Seahorse, Pufferfish, Octopus, Squid, Crab
    ///   Deep: Anglerfish, Lanternfish, GiantJelly, MorayEel, Hammerhead, ReefShark
    ///   Alien: CrystalJelly, SpiralFish, SeaDragon, Nautilus, MoonRay, PlasmaSeahorse, PearlLeviathan, SeaButterfly</summary>
    public static partial class SeaKit
    {
        private static Material _fOrange, _fWhite, _fBlack, _fBlue, _fYellow, _fTeal, _fRed, _fTurtle, _fTurtleDark, _fSand, _fSharkBlue,
            _fShark, _fBelly, _fAngler, _fMouth, _fOctopus, _fSquid, _fCrab, _fMoray, _fMoraySpot, _fManta, _fMoon, _fLeviathan;

        public static readonly string[] FaunaSpecies =
        {
            "Clownfish", "BlueTang", "Angelfish", "Butterflyfish", "Parrotfish", "Lionfish",
            "SeaTurtle", "Stingray", "Manta", "Seahorse", "Pufferfish", "Octopus", "Squid", "Crab",
            "Anglerfish", "Lanternfish", "GiantJelly", "MorayEel", "Hammerhead", "ReefShark",
            "CrystalJelly", "SpiralFish", "SeaDragon", "Nautilus", "MoonRay", "PlasmaSeahorse", "PearlLeviathan", "SeaButterfly",
        };

        private static void FaunaPalette()
        {
            _fOrange = M("F_Orange", Hex(0xFF7A2A), 0.55f, 0f, Hex(0xFF7A2A) * 0.08f);
            _fWhite = M("F_White", Hex(0xF4F8FA), 0.6f);
            _fBlack = M("F_Black", Hex(0x1A1E2A), 0.5f);
            _fBlue = M("F_Blue", Hex(0x2E6BEA), 0.55f, 0f, Hex(0x2E6BEA) * 0.1f);
            _fYellow = M("F_Yellow", Hex(0xFFD23F), 0.55f, 0f, Hex(0xFFD23F) * 0.08f);
            _fTeal = M("F_Teal", Hex(0x2FC6A8), 0.5f);
            _fRed = M("F_Red", Hex(0xD9433B), 0.5f);
            _fTurtle = M("F_Turtle", Hex(0x6E9A5C), 0.45f);
            _fTurtleDark = M("F_TurtleDark", Hex(0x3D5E3E), 0.4f);
            _fSand = M("F_Sand", Hex(0x9AA6B2), 0.35f);
            _fSharkBlue = M("F_SharkBlue", Hex(0x7C8FA6), 0.45f);
            _fShark = M("F_Shark", Hex(0x8C9AAA), 0.45f);
            _fBelly = M("F_Belly", Hex(0xE8EEF2), 0.45f);
            _fAngler = M("F_Angler", Hex(0x2A2F4A), 0.35f);
            _fMouth = M("F_Mouth", Hex(0x6E1F2E), 0.3f);
            _fOctopus = M("F_Octopus", Hex(0xE06A50), 0.45f);
            _fSquid = M("F_Squid", Hex(0xF2B8C8), 0.55f, 0f, Hex(0xF2B8C8) * 0.1f);
            _fCrab = M("F_Crab", Hex(0xE85A3A), 0.45f);
            _fMoray = M("F_Moray", Hex(0x6A8F3A), 0.4f);
            _fMoraySpot = M("F_MoraySpot", Hex(0xD9CF62), 0.4f);
            _fManta = M("F_Manta", Hex(0x22385A), 0.4f);
            _fMoon = M("F_Moon", Hex(0x3B2470), 0.45f, 0f, Hex(0x9D65FF) * 0.12f);
            _fLeviathan = M("F_Leviathan", Hex(0xD9ECF2), 0.65f, 0.05f);
        }

        // ------------------------------------------------------------------ helpers

        private static readonly Vector2[] FishProfile = Profile(0f, -1f, 0.45f, -0.75f, 0.85f, -0.35f, 1f, 0.05f, 0.85f, 0.45f, 0.5f, 0.8f, 0f, 1f);
        private static readonly Vector2[] SharkProfile = Profile(0f, -1f, 0.3f, -0.7f, 0.72f, -0.2f, 1f, 0.2f, 0.82f, 0.6f, 0.38f, 0.9f, 0f, 1f);

        /// <summary>Body of revolution along +Z: length L, width W, height H, centred on c.</summary>
        private static void Body(ProcMesh pm, Material m, float length, float width, float height, Vector3 c, Vector2[] profile = null, int segments = 10)
        {
            using (pm.At(c, new Vector3(90f, 0f, 0f), new Vector3(width * 0.5f, length * 0.5f, height * 0.5f)))
            {
                pm.Lathe(m, profile ?? FishProfile, segments);
            }
        }

        private static void Eyes(ProcMesh pm, Material m, float x, float y, float z, float r)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * x, y, z)))
                {
                    pm.Sphere(m, r, 6, 4);
                }
            }
        }

        /// <summary>Forked tail fin in the YZ plane, pointing back from the pivot (size = fin height).</summary>
        private static ProcMesh Tail(Material m, float size, float fork = 0.35f)
        {
            var pm = new ProcMesh();
            VFin(pm, m, new[] { new Vector2(0f, 0.04f), new Vector2(size * 0.55f, -size * 0.62f), new Vector2(0f, -size * fork),
                new Vector2(-size * 0.55f, -size * 0.62f) }, Mathf.Max(0.015f, size * 0.05f));
            return pm;
        }

        /// <summary>Flat horizontal flap (pectoral fin / wing) along +X (side = +1) or -X from the pivot.</summary>
        private static ProcMesh Flap(Material m, float span, float chord, float side, float thickness = 0.03f)
        {
            var pm = new ProcMesh();
            pm.Extrude(m, new[] { new Vector2(0f, chord * 0.5f), new Vector2(side * span, -chord * 0.1f), new Vector2(side * span * 0.85f, -chord * 0.45f),
                new Vector2(0f, -chord * 0.5f) }, thickness);
            return pm;
        }

        private static GameObject Creature(Result r, string name, params Part[] parts)
        {
            return ModelParts(r, "Fauna_" + name, Usage.Dynamic, parts);
        }

        private static Part P(string name, ProcMesh mesh, Vector3 position, Vector3 euler = default)
        {
            return new Part(name, mesh) { Position = position, Euler = euler };
        }

        /// <summary>A reef fish: lathe body + decorate(body), forked tail child, two pectoral fin children.</summary>
        private static void Fish(Result r, string name, Material body, Material fin, float length, float width, float height,
            System.Action<ProcMesh> decorate, float tailSize = -1f)
        {
            var pm = new ProcMesh();
            Body(pm, body, length, width, height, Vector3.zero);
            decorate?.Invoke(pm);
            Eyes(pm, _fBlack, width * 0.38f, height * 0.12f, length * 0.3f, Mathf.Max(0.025f, height * 0.08f));
            float ts = tailSize > 0f ? tailSize : height * 0.85f;
            Creature(r, name, new Part("Body", pm),
                P("Tail", Tail(fin, ts), new Vector3(0f, 0f, -length * 0.46f)),
                P("FinL", Flap(fin, height * 0.32f, height * 0.3f, 1f, 0.015f), new Vector3(width * 0.45f, -height * 0.1f, length * 0.12f)),
                P("FinR", Flap(fin, height * 0.32f, height * 0.3f, -1f, 0.015f), new Vector3(-width * 0.45f, -height * 0.1f, length * 0.12f)));
        }

        private static void Band(ProcMesh pm, Material m, float z, float rx, float ry, float thickness)
        {
            Ellipsoid(pm, m, new Vector3(0f, 0f, z), new Vector3(rx, ry, thickness), 10, 6);
        }

        // ------------------------------------------------------------------ species

        private static void Fauna(Result r)
        {
            ReefFish(r);
            MediumAnimals(r);
            DeepSea(r);
            AlienLife(r);
        }

        private static void ReefFish(Result r)
        {
            Fish(r, "Clownfish", _fOrange, _fOrange, 0.55f, 0.2f, 0.28f, pm =>
            {
                Band(pm, _fWhite, 0.13f, 0.095f, 0.135f, 0.035f);
                Band(pm, _fWhite, -0.04f, 0.104f, 0.142f, 0.035f);
                Band(pm, _fWhite, -0.2f, 0.07f, 0.1f, 0.03f);
                VFin(pm, _fOrange, new[] { new Vector2(0.12f, 0.12f), new Vector2(0.22f, 0f), new Vector2(0.12f, -0.18f) }, 0.015f);
            });

            Fish(r, "BlueTang", _fBlue, _fYellow, 0.6f, 0.15f, 0.42f, pm =>
            {
                Ellipsoid(pm, _fBlack, new Vector3(0f, 0.06f, -0.02f), new Vector3(0.078f, 0.07f, 0.2f), 8, 5);
                VFin(pm, _fBlue, new[] { new Vector2(0.18f, 0.15f), new Vector2(0.27f, -0.05f), new Vector2(0.18f, -0.24f) }, 0.015f);
            });

            Fish(r, "Angelfish", _fYellow, _fYellow, 0.42f, 0.1f, 0.52f, pm =>
            {
                Band(pm, _fBlack, 0.08f, 0.053f, 0.26f, 0.03f);
                Band(pm, _fBlack, -0.08f, 0.05f, 0.25f, 0.03f);
                VFin(pm, _fYellow, new[] { new Vector2(0.2f, 0.05f), new Vector2(0.62f, -0.42f), new Vector2(0.18f, -0.2f) }, 0.012f);
                VFin(pm, _fYellow, new[] { new Vector2(-0.2f, 0.05f), new Vector2(-0.6f, -0.4f), new Vector2(-0.18f, -0.2f) }, 0.012f);
            });

            Fish(r, "Butterflyfish", _fYellow, _fWhite, 0.4f, 0.11f, 0.38f, pm =>
            {
                Band(pm, _fBlack, 0.1f, 0.056f, 0.19f, 0.03f);
                Ellipsoid(pm, _fBlack, new Vector3(0f, 0.08f, -0.1f), new Vector3(0.058f, 0.05f, 0.05f), 8, 5);
                VFin(pm, _fYellow, new[] { new Vector2(0.16f, 0.1f), new Vector2(0.24f, -0.06f), new Vector2(0.14f, -0.18f) }, 0.012f);
            });

            Fish(r, "Parrotfish", _fTeal, _coralPink, 0.9f, 0.3f, 0.4f, pm =>
            {
                Ellipsoid(pm, _pearl, new Vector3(0f, -0.02f, 0.44f), new Vector3(0.09f, 0.08f, 0.06f), 8, 5);
                Band(pm, _coralPink, 0.18f, 0.13f, 0.17f, 0.03f);
                VFin(pm, _coralPink, new[] { new Vector2(0.17f, 0.25f), new Vector2(0.27f, 0f), new Vector2(0.17f, -0.3f) }, 0.015f);
            });

            {
                // lionfish: red / white stripes and two fans of venomous spines (the fans flap slowly)
                var pm = new ProcMesh();
                Body(pm, _fRed, 0.6f, 0.2f, 0.3f, Vector3.zero);
                for (int i = 0; i < 4; i++)
                {
                    Band(pm, _fWhite, 0.18f - i * 0.12f, 0.09f - i * 0.008f, 0.135f - i * 0.012f, 0.025f);
                }

                for (int i = 0; i < 7; i++)
                {
                    float z = 0.14f - i * 0.05f;
                    pm.Tube(i % 2 == 0 ? _fRed : _fWhite, new[] { new Vector3(0f, 0.12f, z), new Vector3(0f, 0.42f - i * 0.025f, z - 0.08f) }, 0.012f, 3);
                }

                Eyes(pm, _fBlack, 0.08f, 0.04f, 0.18f, 0.025f);
                ProcMesh Fan(float side)
                {
                    var f = new ProcMesh();
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (-60f + i * 22f) * Mathf.Deg2Rad;
                        f.Tube(i % 2 == 0 ? _fRed : _fWhite, new[] { Vector3.zero, new Vector3(side * Mathf.Cos(a) * 0.38f, -0.05f, Mathf.Sin(a) * 0.38f - 0.1f) }, 0.014f, 3, true, 0.004f);
                    }

                    return f;
                }

                Creature(r, "Lionfish", new Part("Body", pm),
                    P("Tail", Tail(_fRed, 0.24f), new Vector3(0f, 0f, -0.28f)),
                    P("FinL", Fan(1f), new Vector3(0.08f, -0.03f, 0.08f)),
                    P("FinR", Fan(-1f), new Vector3(-0.08f, -0.03f, 0.08f)));
            }
        }

        private static void MediumAnimals(Result r)
        {
            {
                // sea turtle: domed patterned shell, head, front flippers flapping, small rear flippers
                var pm = new ProcMesh();
                using (pm.At(Vector3.zero, Vector3.zero, new Vector3(0.85f, 1f, 1.1f)))
                {
                    pm.Lathe(_fTurtle, Profile(0.62f, -0.08f, 0.6f, 0.06f, 0.48f, 0.22f, 0.26f, 0.32f, 0f, 0.35f), 12, a => 1f + 0.05f * Mathf.Cos(a * 6f), false);
                    pm.Lathe(_fBelly, Profile(0f, -0.14f, 0.5f, -0.12f, 0.62f, -0.08f), 12);
                    for (int i = 0; i < 6; i++)
                    {
                        using (pm.At(Around(i * 60f, 0.36f, 0.24f), new Vector3(0f, 0f, 0f), new Vector3(1f, 0.3f, 1f)))
                        {
                            pm.Sphere(_fTurtleDark, 0.13f, 6, 4);
                        }
                    }
                }

                Ellipsoid(pm, _fTurtle, new Vector3(0f, 0.02f, 0.8f), new Vector3(0.15f, 0.13f, 0.2f), 8, 5);
                Eyes(pm, _fBlack, 0.1f, 0.06f, 0.9f, 0.025f);
                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * 0.4f, -0.04f, -0.55f), new Vector3(0f, s * 35f, 0f)))
                    {
                        pm.Extrude(_fTurtle, new[] { new Vector2(0f, 0.1f), new Vector2(s * 0.25f, -0.05f), new Vector2(0f, -0.12f) }, 0.04f);
                    }
                }

                Creature(r, "SeaTurtle", new Part("Body", pm),
                    P("FinL", Flap(_fTurtle, 0.62f, 0.26f, 1f, 0.05f), new Vector3(0.42f, -0.02f, 0.35f), new Vector3(0f, -20f, 0f)),
                    P("FinR", Flap(_fTurtle, 0.62f, 0.26f, -1f, 0.05f), new Vector3(-0.42f, -0.02f, 0.35f), new Vector3(0f, 20f, 0f)));
            }

            {
                // stingray: flat sand-coloured disc, rippling wing edges, long whip tail
                var pm = new ProcMesh();
                var disc = new List<Vector2>();
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI * 2f / 16f;
                    disc.Add(new Vector2(Mathf.Cos(a) * 0.42f, Mathf.Sin(a) * 0.55f));
                }

                pm.Extrude(_fSand, disc, 0.09f, 0.08f);
                pm.Tube(_fSand, new[] { new Vector3(0f, 0.04f, -0.5f), new Vector3(0f, 0.05f, -1.1f), new Vector3(0f, 0.08f, -1.6f) }, 0.035f, 4, true, 0.006f);
                Eyes(pm, _fBlack, 0.1f, 0.1f, 0.3f, 0.03f);
                for (int i = 0; i < 5; i++)
                {
                    using (pm.At(new Vector3(-0.2f + i * 0.1f, 0.095f, -0.1f + (i % 2) * 0.2f), Vector3.zero, new Vector3(1f, 0.2f, 1f)))
                    {
                        pm.Sphere(_glowJelly, 0.04f, 6, 4);
                    }
                }

                Creature(r, "Stingray", new Part("Body", pm),
                    P("WingL", Flap(_fSand, 0.4f, 0.75f, 1f, 0.06f), new Vector3(0.38f, 0.02f, 0f)),
                    P("WingR", Flap(_fSand, 0.4f, 0.75f, -1f, 0.06f), new Vector3(-0.38f, 0.02f, 0f)));
            }

            {
                // manta ray: navy diamond with pearl cephalic horns and huge flapping wings
                var pm = new ProcMesh();
                pm.Extrude(_fManta, new[] { new Vector2(0f, 1.0f), new Vector2(0.55f, 0.2f), new Vector2(0.4f, -0.6f), new Vector2(0f, -0.8f),
                    new Vector2(-0.4f, -0.6f), new Vector2(-0.55f, 0.2f) }, 0.22f, 0.12f);
                foreach (float s in new[] { -1f, 1f })
                {
                    pm.Tube(_fBelly, new[] { new Vector3(s * 0.3f, 0.1f, 0.85f), new Vector3(s * 0.32f, 0.04f, 1.25f) }, 0.07f, 5, true, 0.03f);
                }

                pm.Tube(_fManta, new[] { new Vector3(0f, 0.1f, -0.75f), new Vector3(0f, 0.12f, -2.0f) }, 0.05f, 4, true, 0.01f);
                Eyes(pm, _glowCyan, 0.42f, 0.14f, 0.55f, 0.05f);
                Creature(r, "Manta", new Part("Body", pm),
                    P("WingL", Flap(_fManta, 1.9f, 1.2f, 1f, 0.1f), new Vector3(0.5f, 0.06f, 0.05f)),
                    P("WingR", Flap(_fManta, 1.9f, 1.2f, -1f, 0.1f), new Vector3(-0.5f, 0.06f, 0.05f)));
            }

            Seahorse(r, "Seahorse", _coralYellow, _coralOrange, _fBlack);

            {
                // pufferfish: spiky round body, big eyes, tiny tail
                var pm = new ProcMesh();
                Ellipsoid(pm, _fYellow, Vector3.zero, new Vector3(0.32f, 0.3f, 0.36f), 12, 8);
                Ellipsoid(pm, _fBelly, new Vector3(0f, -0.12f, 0.02f), new Vector3(0.26f, 0.2f, 0.3f), 10, 6);
                for (int i = 0; i < 14; i++)
                {
                    float a = i * 137.5f * Mathf.Deg2Rad;
                    float y = 1f - (i + 0.5f) / 14f * 2f;
                    float rr = Mathf.Sqrt(1f - y * y);
                    var n = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                    using (pm.At(Vector3.Scale(n, new Vector3(0.31f, 0.29f, 0.35f)), Quaternion.FromToRotation(Vector3.up, n), Vector3.one))
                    {
                        pm.Cylinder(_fOrange, 0.025f, 0f, 0.12f, 4, false);
                    }
                }

                Eyes(pm, _fBlack, 0.15f, 0.1f, 0.26f, 0.06f);
                Creature(r, "Pufferfish", new Part("Body", pm),
                    P("Tail", Tail(_fYellow, 0.22f, 0.15f), new Vector3(0f, 0f, -0.34f)),
                    P("FinL", Flap(_fYellow, 0.12f, 0.12f, 1f, 0.012f), new Vector3(0.3f, 0f, 0.05f)),
                    P("FinR", Flap(_fYellow, 0.12f, 0.12f, -1f, 0.012f), new Vector3(-0.3f, 0f, 0.05f)));
            }

            {
                // octopus: rounded mantle, eyes, eight curling arms (each arm sways on its own)
                var pm = new ProcMesh();
                Ellipsoid(pm, _fOctopus, new Vector3(0f, 0.55f, -0.15f), new Vector3(0.36f, 0.42f, 0.42f), 12, 8);
                Ellipsoid(pm, _fOctopus, new Vector3(0f, 0.25f, 0.05f), new Vector3(0.3f, 0.2f, 0.3f), 10, 6);
                Eyes(pm, _fWhite, 0.18f, 0.38f, 0.2f, 0.07f);
                Eyes(pm, _fBlack, 0.19f, 0.38f, 0.25f, 0.035f);
                var parts = new List<Part> { new Part("Body", pm) };
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f + 22.5f;
                    var arm = new ProcMesh();
                    var path = new List<Vector3>();
                    for (int k = 0; k <= 6; k++)
                    {
                        float t = k / 6f;
                        path.Add(new Vector3(0f, -0.04f * t + Mathf.Sin(t * 3f) * 0.06f, t * 0.75f) + new Vector3(Mathf.Sin(t * 4f) * 0.08f * t, 0f, 0f));
                    }

                    arm.Tube(_fOctopus, path, 0.07f, 5, true, 0.015f);
                    parts.Add(P("Arm_" + i, arm, Around(a, 0.2f, 0.12f), new Vector3(10f, 90f - a, 0f)));
                }

                Creature(r, "Octopus", parts.ToArray());
            }

            {
                // squid: long pink mantle with a diamond fin, tentacles pulsing behind (swims arms-last)
                var pm = new ProcMesh();
                Body(pm, _fSquid, 1.1f, 0.26f, 0.26f, new Vector3(0f, 0f, 0.15f), SharkProfile);
                VFin(pm, _fSquid, new[] { new Vector2(0f, 0.75f), new Vector2(0.3f, 0.55f), new Vector2(0f, 0.3f), new Vector2(-0.3f, 0.55f) }, 0.02f);
                using (pm.At(Vector3.zero, new Vector3(0f, 0f, 90f)))
                {
                    VFin(pm, _fSquid, new[] { new Vector2(0f, 0.75f), new Vector2(0.3f, 0.55f), new Vector2(0f, 0.3f), new Vector2(-0.3f, 0.55f) }, 0.02f);
                }

                Eyes(pm, _fBlack, 0.12f, 0.03f, -0.3f, 0.05f);
                var parts = new List<Part> { new Part("Body", pm) };
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f;
                    var arm = new ProcMesh();
                    arm.Tube(_fSquid, new[] { Vector3.zero, new Vector3(0f, 0f, -0.35f), new Vector3(0f, 0.03f, -0.7f) }, 0.03f, 4, true, 0.008f);
                    parts.Add(P("Arm_" + i, arm, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.07f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.07f, -0.4f)));
                }

                Creature(r, "Squid", parts.ToArray());
            }

            {
                // crab: wide shell, eye stalks, two claws, six stepping legs (walks sideways)
                var pm = new ProcMesh();
                Ellipsoid(pm, _fCrab, new Vector3(0f, 0.22f, 0f), new Vector3(0.36f, 0.14f, 0.28f), 12, 7);
                foreach (float s in new[] { -1f, 1f })
                {
                    pm.Tube(_fCrab, new[] { new Vector3(s * 0.08f, 0.3f, 0.2f), new Vector3(s * 0.1f, 0.42f, 0.24f) }, 0.022f, 4);
                    using (pm.At(new Vector3(s * 0.1f, 0.44f, 0.24f)))
                    {
                        pm.Sphere(_fBlack, 0.035f, 6, 4);
                    }

                    pm.Tube(_fCrab, new[] { new Vector3(s * 0.25f, 0.2f, 0.18f), new Vector3(s * 0.4f, 0.2f, 0.38f), new Vector3(s * 0.32f, 0.22f, 0.55f) }, 0.045f, 5);
                    Ellipsoid(pm, _fCrab, new Vector3(s * 0.32f, 0.23f, 0.6f), new Vector3(0.09f, 0.07f, 0.12f), 8, 5);
                }

                var parts = new List<Part> { new Part("Body", pm) };
                for (int i = 0; i < 6; i++)
                {
                    float s = i < 3 ? 1f : -1f;
                    float z = -0.15f + (i % 3) * 0.14f;
                    var leg = new ProcMesh();
                    leg.Tube(_fCrab, new[] { Vector3.zero, new Vector3(s * 0.22f, 0.08f, 0f), new Vector3(s * 0.34f, -0.18f, 0f) }, 0.025f, 4, true, 0.012f);
                    parts.Add(P("Leg_" + i, leg, new Vector3(s * 0.3f, 0.2f, z)));
                }

                Creature(r, "Crab", parts.ToArray());
            }
        }

        private static void Seahorse(Result r, string name, Material body, Material fin, Material eye)
        {
            var pm = new ProcMesh();
            var spine = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                if (t < 0.65f)
                {
                    spine.Add(new Vector3(0f, 0.55f - t * 1.2f, Mathf.Sin(t * 3.2f) * 0.12f));
                }
                else
                {
                    float a = (t - 0.65f) / 0.35f * Mathf.PI * 1.4f;
                    spine.Add(new Vector3(0f, -0.23f - Mathf.Sin(a) * 0.12f, 0.08f - (1f - Mathf.Cos(a)) * 0.12f));
                }
            }

            pm.Tube(body, spine, 0.1f, 6, true, 0.025f);
            Ellipsoid(pm, body, new Vector3(0f, 0.62f, 0.06f), new Vector3(0.09f, 0.1f, 0.13f), 8, 5);
            pm.Tube(body, new[] { new Vector3(0f, 0.6f, 0.12f), new Vector3(0f, 0.57f, 0.3f) }, 0.035f, 4);
            Eyes(pm, eye, 0.07f, 0.65f, 0.1f, 0.025f);
            for (int i = 0; i < 3; i++)
            {
                using (pm.At(new Vector3(0f, 0.74f, 0.02f - i * 0.04f)))
                {
                    pm.Cylinder(fin, 0.025f, 0f, 0.1f, 4, false);
                }
            }

            Creature(r, name, new Part("Body", pm),
                P("Tail", Tail(fin, 0.22f, 0.05f), new Vector3(0f, 0.2f, -0.1f), new Vector3(0f, 0f, 0f)));
        }

        private static void DeepSea(Result r)
        {
            {
                // anglerfish: dark round body, a big jaw with pearl fangs, glowing lure on a stalk
                var pm = new ProcMesh();
                Ellipsoid(pm, _fAngler, Vector3.zero, new Vector3(0.42f, 0.4f, 0.5f), 12, 8);
                Ellipsoid(pm, _fMouth, new Vector3(0f, -0.06f, 0.38f), new Vector3(0.3f, 0.2f, 0.12f), 10, 6);
                for (int i = 0; i < 7; i++)
                {
                    float x = -0.24f + i * 0.08f;
                    using (pm.At(new Vector3(x, 0.08f, 0.45f), new Vector3(180f, 0f, 0f)))
                    {
                        pm.Cylinder(_fWhite, 0.02f, 0f, 0.1f, 4, false);
                    }

                    using (pm.At(new Vector3(x + 0.04f, -0.2f, 0.45f)))
                    {
                        pm.Cylinder(_fWhite, 0.018f, 0f, 0.09f, 4, false);
                    }
                }

                pm.Tube(_fAngler, new[] { new Vector3(0f, 0.36f, 0.15f), new Vector3(0f, 0.7f, 0.35f), new Vector3(0f, 0.6f, 0.7f) }, 0.025f, 4);
                using (pm.At(new Vector3(0f, 0.58f, 0.72f)))
                {
                    pm.Sphere(_glowJelly, 0.09f, 8, 5);
                }

                Eyes(pm, _glowJelly, 0.22f, 0.17f, 0.32f, 0.04f);
                Creature(r, "Anglerfish", new Part("Body", pm),
                    P("Tail", Tail(_fAngler, 0.45f), new Vector3(0f, 0f, -0.45f)),
                    P("FinL", Flap(_fAngler, 0.22f, 0.2f, 1f, 0.02f), new Vector3(0.38f, -0.1f, 0f)),
                    P("FinR", Flap(_fAngler, 0.22f, 0.2f, -1f, 0.02f), new Vector3(-0.38f, -0.1f, 0f)));
            }

            Fish(r, "Lanternfish", _fAngler, _fAngler, 0.36f, 0.1f, 0.13f, pm =>
            {
                for (int i = 0; i < 5; i++)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        using (pm.At(new Vector3(s * 0.045f, -0.03f, 0.12f - i * 0.06f)))
                        {
                            pm.Sphere(_glowJelly, 0.014f, 4, 3);
                        }
                    }
                }
            });

            {
                // giant jellyfish: a big pulsing bell (child) over long glowing oral arms and tentacles
                var pm = new ProcMesh();
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad;
                    Vector3 top = new Vector3(Mathf.Cos(a) * 0.9f, 0f, Mathf.Sin(a) * 0.9f);
                    pm.Tube(i % 2 == 0 ? _glowPink : _glowJelly, new[] { top, top * 0.9f + new Vector3(0f, -1.3f, 0f), top * 0.6f + new Vector3(0f, -2.8f, 0.2f) }, 0.04f, 3, true, 0.01f);
                }

                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f * Mathf.Deg2Rad;
                    pm.Tube(_jelly, new[] { new Vector3(Mathf.Cos(a) * 0.2f, 0f, Mathf.Sin(a) * 0.2f), new Vector3(Mathf.Cos(a) * 0.3f, -1.1f, Mathf.Sin(a) * 0.3f),
                        new Vector3(Mathf.Cos(a) * 0.15f, -2.0f, Mathf.Sin(a) * 0.15f) }, 0.12f, 5, true, 0.04f);
                }

                var bell = new ProcMesh();
                bell.Lathe(_jelly, Profile(0f, -0.05f, 1.1f, -0.05f, 1.2f, 0.2f, 1.0f, 0.75f, 0.55f, 1.15f, 0f, 1.25f), 14);
                using (bell.At(new Vector3(0f, 0.05f, 0f)))
                {
                    bell.Torus(_glowPink, 1.12f, 0.05f, 18, 4);
                }

                Creature(r, "GiantJelly", new Part("Body", pm), P("Bell", bell, Vector3.zero));
            }

            {
                // moray eel: six overlapping green segments with yellow spots, gaping head first (serpentine sway)
                var parts = new List<Part>();
                for (int i = 0; i < 6; i++)
                {
                    var seg = new ProcMesh();
                    float rad = i == 0 ? 0.13f : Mathf.Lerp(0.13f, 0.05f, i / 5f);
                    Body(seg, _fMoray, 0.55f, rad * 2f, rad * 2.3f, Vector3.zero, null, 8);
                    using (seg.At(new Vector3(rad * 0.7f, rad * 0.3f, 0f)))
                    {
                        seg.Sphere(_fMoraySpot, rad * 0.25f, 4, 3);
                    }

                    if (i == 0)
                    {
                        Eyes(seg, _fYellow, 0.08f, 0.07f, 0.18f, 0.025f);
                        Ellipsoid(seg, _fMouth, new Vector3(0f, -0.04f, 0.22f), new Vector3(0.07f, 0.04f, 0.06f), 6, 4);
                    }

                    if (i == 5)
                    {
                        VFin(seg, _fMoray, new[] { new Vector2(0.1f, 0f), new Vector2(0f, -0.4f), new Vector2(-0.1f, 0f) }, 0.015f);
                    }

                    parts.Add(i == 0 ? new Part("Body", seg) : P("Seg_" + i, seg, new Vector3(0f, 0f, -i * 0.42f)));
                }

                Creature(r, "MorayEel", parts.ToArray());
            }

            Shark(r, "ReefShark", _fShark, false);
            Shark(r, "Hammerhead", _fSharkBlue, true);
        }

        private static void Shark(Result r, string name, Material body, bool hammer)
        {
            var pm = new ProcMesh();
            Body(pm, body, 2.4f, 0.5f, 0.55f, Vector3.zero, SharkProfile, 12);
            Body(pm, _fBelly, 2.0f, 0.42f, 0.32f, new Vector3(0f, -0.12f, 0.1f), SharkProfile, 10);
            VFin(pm, body, new[] { new Vector2(0.2f, 0.25f), new Vector2(0.75f, -0.15f), new Vector2(0.2f, -0.3f) }, 0.04f);
            if (hammer)
            {
                using (pm.At(new Vector3(0f, 0f, 1.15f), Vector3.zero, new Vector3(0.75f, 0.1f, 0.2f)))
                {
                    pm.Sphere(body, 1f, 12, 6);
                }

                Eyes(pm, _fBlack, 0.72f, 0f, 1.15f, 0.05f);
            }
            else
            {
                Eyes(pm, _fBlack, 0.17f, 0.08f, 0.85f, 0.04f);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * 0.2f, -0.12f, 0.35f), new Vector3(0f, 0f, s * -18f)))
                {
                    pm.Extrude(body, new[] { new Vector2(0f, 0.15f), new Vector2(s * 0.55f, -0.25f), new Vector2(0f, -0.15f) }, 0.035f);
                }
            }

            Creature(r, name, new Part("Body", pm), P("Tail", Tail(body, 0.95f, 0.25f), new Vector3(0f, 0.05f, -1.15f)));
        }

        private static void AlienLife(Result r)
        {
            {
                // crystal jellyfish: a faceted glowing crystal bell (pulsing child) with jelly-blue tendrils
                var pm = new ProcMesh();
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    Vector3 top = new Vector3(Mathf.Cos(a) * 0.32f, 0f, Mathf.Sin(a) * 0.32f);
                    pm.Tube(_glowJelly, new[] { top, top + new Vector3(0f, -0.6f, 0.05f), top * 0.5f + new Vector3(0f, -1.15f, 0f) }, 0.02f, 3, true, 0.005f);
                }

                var bell = new ProcMesh();
                bell.Crystal(_glowCyan, 0.5f, 0.45f, 0.12f, 7, 0.2f);
                using (bell.At(new Vector3(0f, 0.05f, 0f)))
                {
                    bell.Crystal(_lens, 0.62f, 0.25f, 0.1f, 7);
                }

                Creature(r, "CrystalJelly", new Part("Body", pm), P("Bell", bell, Vector3.zero));
            }

            Fish(r, "SpiralFish", _violet, _glowPink, 0.6f, 0.13f, 0.17f, pm =>
            {
                Vector3[] helix = ProcMesh.Helix(0.09f, -0.26f, 0.24f, 2.5f, 30);
                var path = new Vector3[helix.Length];
                for (int i = 0; i < helix.Length; i++)
                {
                    path[i] = new Vector3(helix[i].x, helix[i].z, helix[i].y);
                }

                pm.Tube(_glowCyan, path, 0.016f, 4);
            });

            {
                // bioluminescent sea dragon: a long serpent of eight segments, glowing spine crystals, horned head
                var parts = new List<Part>();
                for (int i = 0; i < 8; i++)
                {
                    var seg = new ProcMesh();
                    float rad = i == 0 ? 0.42f : Mathf.Lerp(0.38f, 0.12f, i / 7f);
                    Body(seg, i % 2 == 0 ? _oceanTeal : _turq, 1.3f, rad * 2f, rad * 2f, Vector3.zero, null, 10);
                    using (seg.At(new Vector3(0f, rad * 0.9f, 0f), new Vector3(-25f, 0f, 0f)))
                    {
                        seg.Crystal(i % 2 == 0 ? _glowCyan : _glowPink, rad * 0.35f, rad * 1.1f, 0.05f, 4);
                    }

                    if (i == 0)
                    {
                        foreach (float s in new[] { -1f, 1f })
                        {
                            seg.Tube(_pearl, new[] { new Vector3(s * 0.2f, 0.3f, 0.2f), new Vector3(s * 0.35f, 0.6f, -0.2f), new Vector3(s * 0.3f, 0.75f, -0.5f) }, 0.05f, 4, true, 0.01f);
                        }

                        Eyes(seg, _glowCyan, 0.3f, 0.12f, 0.4f, 0.07f);
                        foreach (float s in new[] { -1f, 1f })
                        {
                            using (seg.At(new Vector3(s * 0.4f, -0.1f, 0f)))
                            {
                                seg.Extrude(_glowPink, new[] { new Vector2(0f, 0.2f), new Vector2(s * 0.9f, -0.2f), new Vector2(0f, -0.3f) }, 0.04f);
                            }
                        }
                    }

                    if (i == 7)
                    {
                        VFin(seg, _glowPink, new[] { new Vector2(0.45f, -0.3f), new Vector2(0f, -1.0f), new Vector2(-0.45f, -0.3f) }, 0.04f);
                    }

                    parts.Add(i == 0 ? new Part("Body", seg) : P("Seg_" + i, seg, new Vector3(0f, 0f, -i * 1.0f)));
                }

                Creature(r, "SeaDragon", parts.ToArray());
            }

            {
                // glowing nautilus: striped spiral shell of shrinking chambers, glowing tentacles
                var pm = new ProcMesh();
                for (int i = 0; i < 9; i++)
                {
                    float t = i / 8f;
                    float a = Mathf.Lerp(-40f, 330f, t) * Mathf.Deg2Rad;
                    float rad = Mathf.Lerp(0.42f, 0.08f, t);
                    var c = new Vector3(0f, Mathf.Sin(a) * rad * 0.9f + 0.05f, -Mathf.Cos(a) * rad * 0.9f - 0.05f);
                    Ellipsoid(pm, i % 2 == 0 ? _pearl : _amber, c, new Vector3(rad * 0.65f, rad, rad), 10, 6);
                }

                Ellipsoid(pm, _glowGold, new Vector3(0f, -0.05f, 0.38f), new Vector3(0.18f, 0.16f, 0.12f), 8, 5);
                for (int i = 0; i < 6; i++)
                {
                    float a = (i - 2.5f) * 18f * Mathf.Deg2Rad;
                    pm.Tube(_glowPink, new[] { new Vector3(Mathf.Sin(a) * 0.08f, -0.08f + Mathf.Cos(a) * 0.04f, 0.42f),
                        new Vector3(Mathf.Sin(a) * 0.2f, -0.15f, 0.7f) }, 0.018f, 3, true, 0.005f);
                }

                Creature(r, "Nautilus", new Part("Body", pm));
            }

            {
                // abyssal moon ray: violet ray with a pearl moon disc on its back, glowing wing rims
                var pm = new ProcMesh();
                pm.Extrude(_fMoon, new[] { new Vector2(0f, 0.9f), new Vector2(0.5f, 0.15f), new Vector2(0.35f, -0.55f), new Vector2(0f, -0.7f),
                    new Vector2(-0.35f, -0.55f), new Vector2(-0.5f, 0.15f) }, 0.2f, 0.1f);
                using (pm.At(new Vector3(0f, 0.2f, 0.05f)))
                {
                    pm.Cylinder(_glowPearl, 0.3f, 0.3f, 0.04f, 14);
                    pm.Torus(_glowPurple, 0.36f, 0.03f, 16, 4);
                }

                pm.Tube(_glowPurple, new[] { new Vector3(0f, 0.1f, -0.65f), new Vector3(0f, 0.14f, -1.8f) }, 0.04f, 4, true, 0.01f);
                ProcMesh Wing(float side)
                {
                    ProcMesh w = Flap(_fMoon, 1.6f, 1.05f, side, 0.08f);
                    w.Tube(_glowPink, new[] { new Vector3(0f, 0.09f, 0.52f), new Vector3(side * 1.6f, 0.09f, -0.1f), new Vector3(side * 1.36f, 0.09f, -0.47f) }, 0.03f, 3);
                    return w;
                }

                Creature(r, "MoonRay", new Part("Body", pm),
                    P("WingL", Wing(1f), new Vector3(0.45f, 0.05f, 0.05f)),
                    P("WingR", Wing(-1f), new Vector3(-0.45f, 0.05f, 0.05f)));
            }

            Seahorse(r, "PlasmaSeahorse", _glowPink, _glowCyan, _glowWhite);

            {
                // pearl leviathan (juvenile): a 14 m pearl whale-like giant with violet glowing plates, for the far ring
                var pm = new ProcMesh();
                Body(pm, _fLeviathan, 9f, 2.8f, 2.6f, new Vector3(0f, 0f, 1f), SharkProfile, 16);
                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(new Vector3(0f, 1.15f - Mathf.Abs(i - 2.5f) * 0.1f, 3.2f - i * 1.1f), new Vector3(-10f, 0f, 0f)))
                    {
                        pm.Crystal(i % 2 == 0 ? _glowPurple : _glowCyan, 0.35f, 0.7f, 0.1f, 5);
                    }
                }

                for (int i = 0; i < 8; i++)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        using (pm.At(new Vector3(s * 1.2f, 0.1f, 3f - i * 0.75f)))
                        {
                            pm.Sphere(_glowJelly, 0.12f, 6, 4);
                        }
                    }
                }

                Eyes(pm, _glowCyan, 1.0f, 0.3f, 4.2f, 0.18f);
                var tail = new ProcMesh();
                Body(tail, _fLeviathan, 4f, 1.2f, 1.1f, new Vector3(0f, 0f, -2f), SharkProfile, 10);
                using (tail.At(new Vector3(0f, 0f, -4f)))
                {
                    tail.Extrude(_fLeviathan, new[] { new Vector2(0f, 0.3f), new Vector2(2.2f, -0.8f), new Vector2(0f, -0.4f), new Vector2(-2.2f, -0.8f) }, 0.18f);
                }

                Creature(r, "PearlLeviathan", new Part("Body", pm),
                    P("Tail", tail, new Vector3(0f, 0f, -3.3f)),
                    P("FinL", Flap(_fLeviathan, 2.6f, 1.6f, 1f, 0.15f), new Vector3(1.2f, -0.6f, 2f)),
                    P("FinR", Flap(_fLeviathan, 2.6f, 1.6f, -1f, 0.15f), new Vector3(-1.2f, -0.6f, 2f)));
            }

            {
                // alien sea butterfly: tiny pearl body with two big glowing wings
                var pm = new ProcMesh();
                Ellipsoid(pm, _pearl, Vector3.zero, new Vector3(0.05f, 0.05f, 0.18f), 8, 5);
                ProcMesh Wing(float side, Material m)
                {
                    var w = new ProcMesh();
                    w.Extrude(m, new[] { new Vector2(0f, 0.12f), new Vector2(side * 0.32f, 0.2f), new Vector2(side * 0.36f, -0.05f), new Vector2(side * 0.12f, -0.16f) }, 0.012f);
                    return w;
                }

                Creature(r, "SeaButterfly", new Part("Body", pm),
                    P("WingL", Wing(1f, _glowJelly), new Vector3(0.04f, 0.02f, 0f)),
                    P("WingR", Wing(-1f, _glowPink), new Vector3(-0.04f, 0.02f, 0f)));
            }
        }

        // ------------------------------------------------------------------ city vehicles

        private static void Vehicles(Result r)
        {
            {
                // jellyfish hover pod: pearl passenger capsule under a lens dome, glowing tendril skirt (bell pulses)
                var pm = new ProcMesh();
                Ellipsoid(pm, _pearl, Vector3.zero, new Vector3(0.9f, 0.45f, 1.2f), 14, 8);
                using (pm.At(new Vector3(0f, 0.2f, 0.1f)))
                {
                    Dome(pm, _lens, 0.7f, 0.55f, 14);
                }

                pm.Torus(_glowCyan, 0.92f, 0.05f, 20, 4);
                var bell = new ProcMesh();
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Vector3 top = new Vector3(Mathf.Cos(a) * 0.65f, 0f, Mathf.Sin(a) * 0.85f);
                    bell.Tube(i % 2 == 0 ? _glowPink : _glowJelly, new[] { top, top * 0.85f + Vector3.down * 0.6f, top * 0.5f + Vector3.down * 1.0f }, 0.03f, 3, true, 0.008f);
                }

                ModelParts(r, "Veh_JellyPod", Usage.Dynamic, new Part("Body", pm), P("Bell", bell, new Vector3(0f, -0.25f, 0f)));
            }

            {
                // maintenance drone: silver sphere, four spinning rotor rings, a tool arm and a work light
                var pm = new ProcMesh();
                pm.Sphere(_silver, 0.35f, 12, 8);
                pm.Torus(_hullYellow, 0.36f, 0.05f, 16, 4);
                using (pm.At(new Vector3(0f, 0f, 0.33f)))
                {
                    pm.Sphere(_glowCyan, 0.09f, 6, 4);
                }

                pm.Tube(_alloyDark, new[] { new Vector3(0f, -0.3f, 0.1f), new Vector3(0f, -0.55f, 0.35f), new Vector3(0f, -0.5f, 0.55f) }, 0.04f, 4);
                var rotors = new ProcMesh();
                for (int i = 0; i < 4; i++)
                {
                    Vector3 c = Around(i * 90f + 45f, 0.55f, 0.05f);
                    rotors.Tube(_alloyDark, new[] { Vector3.zero, c }, 0.035f, 4);
                    using (rotors.At(c))
                    {
                        rotors.Torus(_glowTeal, 0.18f, 0.025f, 12, 3);
                    }
                }

                ModelParts(r, "Veh_MaintenanceDrone", Usage.Dynamic, new Part("Body", pm),
                    new Part("Rotors", rotors) { SpinAxis = Vector3.up, SpinDegreesPerSecond = 90f });
            }

            {
                // research submersible: yellow mini sub with a bubble cockpit, lamps and a spinning prop
                var pm = new ProcMesh();
                Body(pm, _hullYellow, 2.2f, 0.9f, 0.9f, Vector3.zero, SharkProfile, 12);
                using (pm.At(new Vector3(0f, 0.15f, 0.55f)))
                {
                    pm.Sphere(_lens, 0.42f, 12, 8);
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * 0.42f, -0.2f, 0.7f)))
                    {
                        pm.Sphere(_glowWhite, 0.08f, 6, 4);
                    }

                    using (pm.At(new Vector3(s * 0.45f, 0f, -0.3f)))
                    {
                        pm.Box(_alloyDark, new Vector3(0.3f, 0.05f, 0.5f));
                    }
                }

                VFin(pm, _alloyDark, new[] { new Vector2(0.4f, -0.6f), new Vector2(0.75f, -0.95f), new Vector2(0.35f, -1.0f) }, 0.04f);
                var prop = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    using (prop.At(Vector3.zero, new Vector3(0f, 0f, i * 120f)))
                    {
                        prop.Box(_alloyDark, new Vector3(0.06f, 0.42f, 0.03f));
                    }
                }

                ModelParts(r, "Veh_ResearchSub", Usage.Dynamic, new Part("Body", pm),
                    new Part("Prop", prop) { Position = new Vector3(0f, 0f, -1.12f), SpinAxis = Vector3.forward, SpinDegreesPerSecond = 300f });
            }
        }
    }
}
