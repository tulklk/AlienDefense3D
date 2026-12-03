using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>SeaKit part 2 (2026-11-19 visual overhaul): "Alien Atlantis" architecture for Level 05 - organic shell,
    /// dome, bubble, spiral and crystal buildings per district (prefabs PF_Sea_Atl_*), the transit-corridor pieces that
    /// replace the Level 04 street look (lane posts, glass conduits, transit gates) and the giant landmarks
    /// (PF_Sea_Lm_*). Same kit rules: front +Z, pivot = ground centre, no colliders, no transparency (glass = deep
    /// emissive lens material), emission instead of lights, every material SeaLit. District palettes:
    /// Coral = pearl white / coral orange / pink · Research = turquoise / violet / lens · Atlantis Neon = pearl / gold /
    /// violet · Industrial = copper / bronze / orange glow · Abyssal = violet / navy / ancient bronze.</summary>
    public static partial class SeaKit
    {
        private static Material _pearl, _pearlShade, _amber, _seaweed, _turq, _oceanTeal, _navy, _violet, _copper, _bronze, _silver,
            _lens, _lensViolet, _lensAmber, _glowJelly, _glowOrange, _glowPearl, _stoneAncient;

        private static void AtlantisPalette()
        {
            _pearl = M("Pearl", Hex(0xE5F7EC), 0.65f, 0.05f);
            _pearlShade = M("PearlShade", Hex(0xBFDCD3), 0.5f);
            _amber = M("Amber", Hex(0xFFC66D), 0.55f, 0.35f);
            _seaweed = M("Seaweed", Hex(0x54BA8C), 0.3f);
            _turq = M("Turquoise", Hex(0x128F91), 0.45f, 0.1f);
            _oceanTeal = M("OceanTeal", Hex(0x086F79), 0.4f, 0.1f);
            _navy = M("Navy", Hex(0x0B2C52), 0.4f, 0.25f);
            _violet = M("Violet", Hex(0x9D65FF), 0.45f, 0.1f);
            _copper = M("Copper", Hex(0xC9784A), 0.55f, 0.5f);
            _bronze = M("Bronze", Hex(0xA8743C), 0.45f, 0.5f);
            _silver = M("Silver", Hex(0xB8C6D6), 0.6f, 0.5f);
            _lens = M("Lens", Hex(0x1C6E86), 0.92f, 0f, Hex(0x45F4D3) * 0.38f);
            _lensViolet = M("LensViolet", Hex(0x4B2F86), 0.92f, 0f, Hex(0x9D65FF) * 0.45f);
            _lensAmber = M("LensAmber", Hex(0x8A5A20), 0.9f, 0f, Hex(0xFFC66D) * 0.75f);
            _glowJelly = G("GlowJelly", Hex(0x85CFFF), 2.2f);
            _glowOrange = G("GlowOrange", Hex(0xFF8A3D), 2.8f);
            _glowPearl = G("GlowPearl", Hex(0xFFF1D6), 1.8f);
            _stoneAncient = M("StoneAncient", Hex(0x5A5878), 0.15f);
        }

        // ------------------------------------------------------------------ helpers

        private static void Ellipsoid(ProcMesh pm, Material m, Vector3 centre, Vector3 radii, int segments = 12, int rings = 8)
        {
            using (pm.At(centre, Vector3.zero, radii))
            {
                pm.Sphere(m, 1f, segments, rings);
            }
        }

        /// <summary>Upper half sphere (dome) of radius r and height h at the current origin.</summary>
        private static void Dome(ProcMesh pm, Material m, float r, float h, int segments = 16)
        {
            var p = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f * Mathf.PI * 0.5f;
                p[i] = new Vector2(Mathf.Cos(t) * r, Mathf.Sin(t) * h);
            }

            p[5].x = 0f;
            pm.Lathe(m, p, segments);
        }

        /// <summary>Round porthole flush on a surface: lens disc + rim, facing +Z at the current origin.</summary>
        private static void Porthole(ProcMesh pm, Material lens, Material rim, float r)
        {
            using (pm.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
            {
                pm.Cylinder(lens, r, r, 0.08f, 10, false);
                pm.Torus(rim, r, r * 0.18f, 12, 4);
            }
        }

        /// <summary>Vertical fin in the YZ plane (thin along X). outline = (up, forward) points.</summary>
        private static void VFin(ProcMesh pm, Material m, Vector2[] outline, float thickness)
        {
            using (pm.At(new Vector3(thickness * 0.5f, 0f, 0f), new Vector3(0f, 0f, 90f)))
            {
                pm.Extrude(m, outline, thickness);
            }
        }

        private static Vector3 Around(float degrees, float radius, float y)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }

        private static GameObject Building(Result r, string name, ProcMesh pm) => Model(r, "Atl_" + name, pm);

        // ------------------------------------------------------------------ district buildings

        private static void Atlantis(Result r, CampaignRandom random)
        {
            CoralDistrict(r, random);
            ResearchDistrict(r);
            NeonDistrict(r);
            IndustrialDistrict(r);
            AbyssalDistrict(r, random);
            Corridor(r);
        }

        private static void CoralDistrict(Result r, CampaignRandom random)
        {
            {
                // nautilus shell house: a big pearl chamber with a spiral of shrinking coral chambers rolling over it
                var pm = new ProcMesh();
                pm.NGon(_pearlShade, 2.7f, 0.3f, 12, 0.15f);
                Ellipsoid(pm, _pearl, new Vector3(0f, 2.0f, 0f), new Vector3(2.0f, 1.85f, 1.8f), 14, 9);
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f;
                    float a = Mathf.Lerp(200f, -150f, t) * Mathf.Deg2Rad;
                    float rad = Mathf.Lerp(2.0f, 0.55f, t);
                    var c = new Vector3(Mathf.Cos(a) * rad * 0.9f - 0.4f, 2.0f + Mathf.Sin(a) * rad * 1.05f + 0.6f, -0.2f);
                    Ellipsoid(pm, i % 2 == 0 ? _coralOrange : _pearl, c, Vector3.one * Mathf.Lerp(0.95f, 0.32f, t), 10, 6);
                }

                using (pm.At(new Vector3(0f, 1.05f, 1.75f)))
                {
                    pm.Arch(_coralPink, 0.55f, 0.75f, 0.25f, 8, 0.6f);
                }

                using (pm.At(new Vector3(0f, 0.85f, 1.72f), new Vector3(90f, 0f, 0f)))
                {
                    pm.Cylinder(_lensAmber, 0.56f, 0.56f, 0.1f, 10, false);
                }

                foreach (float x in new[] { -1.1f, 1.1f })
                {
                    using (pm.At(new Vector3(x, 2.4f, 1.5f), new Vector3(0f, x * 25f, 0f)))
                    {
                        Porthole(pm, _lensAmber, _amber, 0.32f);
                    }
                }

                pm.Tube(_coralPink, new[] { new Vector3(1.4f, 3.2f, -0.8f), new Vector3(1.7f, 4.3f, -1f), new Vector3(1.6f, 4.9f, -0.9f) }, 0.16f, 6);
                using (pm.At(new Vector3(1.6f, 5.0f, -0.9f)))
                {
                    pm.Sphere(_glowPearl, 0.22f, 8, 5);
                }

                Building(r, "ShellHouse", pm);
            }

            {
                // pearl dome home with coral ribs and a glowing crown pearl
                var pm = new ProcMesh();
                pm.NGon(_coralOrange, 2.95f, 0.45f, 16, 0.12f);
                using (pm.At(new Vector3(0f, 0.45f, 0f)))
                {
                    Dome(pm, _pearl, 2.6f, 2.7f, 18);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f + 30f;
                        var rib = new List<Vector3>();
                        for (int k = 0; k <= 6; k++)
                        {
                            float t = k / 6f * Mathf.PI * 0.5f;
                            rib.Add(Around(a, Mathf.Cos(t) * 2.68f, Mathf.Sin(t) * 2.78f));
                        }

                        pm.Tube(_coralPink, rib, 0.13f, 5, true, 0.07f);
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = Around(i * 90f + 45f, 2.25f, 1.15f);
                        using (pm.At(p, new Vector3(0f, 90f - (i * 90f + 45f), 0f)))
                        {
                            Porthole(pm, _lensAmber, _amber, 0.36f);
                        }
                    }

                    using (pm.At(new Vector3(0f, 2.62f, 0f)))
                    {
                        pm.Torus(_amber, 0.5f, 0.12f, 14, 5);
                        using (pm.At(new Vector3(0f, 0.35f, 0f)))
                        {
                            pm.Sphere(_glowPearl, 0.38f, 10, 7);
                        }
                    }

                    using (pm.At(new Vector3(0f, 0f, 2.45f)))
                    {
                        pm.Arch(_amber, 0.6f, 0.8f, 0.5f, 8, 0.55f);
                    }
                }

                Building(r, "PearlDome", pm);
            }

            {
                // bubble home: three pearl bubbles of different sizes, amber window belts, glass link tubes
                var pm = new ProcMesh();
                pm.NGon(_pearlShade, 3.1f, 0.25f, 10, 0.1f);
                var bubbles = new[] { (new Vector3(-0.9f, 1.6f, 0.3f), 1.55f), (new Vector3(1.3f, 1.15f, -0.6f), 1.1f), (new Vector3(0.6f, 0.9f, 1.6f), 0.85f) };
                foreach (var (c, rad) in bubbles)
                {
                    Ellipsoid(pm, _pearl, c, new Vector3(rad, rad * 0.95f, rad), 14, 9);
                    using (pm.At(c + Vector3.down * rad * 0.1f))
                    {
                        pm.Torus(_lensAmber, rad * 0.99f, rad * 0.12f, 18, 4);
                    }

                    using (pm.At(c + Vector3.up * rad * 0.92f))
                    {
                        pm.Sphere(_coralOrange, rad * 0.22f, 8, 5);
                    }
                }

                pm.Tube(_lens, new[] { bubbles[0].Item1, bubbles[1].Item1 }, 0.28f, 8);
                pm.Tube(_lens, new[] { bubbles[0].Item1, bubbles[2].Item1 }, 0.24f, 8);
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = Around(i * 72f + 15f, 2.8f, 0.25f);
                    using (pm.At(p))
                    {
                        pm.Sphere(i % 2 == 0 ? _glowPink : _glowTeal, 0.16f, 6, 4);
                    }
                }

                Building(r, "BubbleHome", pm);
            }

            {
                // clam house: scalloped lower shell, an upper shell opened over a glowing pearl lounge
                var pm = new ProcMesh();
                System.Func<float, float> scallop = a => 1f + 0.07f * Mathf.Cos(a * 14f);
                pm.Lathe(_coralPink, Profile(0f, 0f, 2.2f, 0.25f, 2.75f, 0.9f, 2.9f, 1.15f), 28, scallop, false);
                using (pm.At(new Vector3(0f, 1.15f, -2.4f), new Vector3(-38f, 0f, 0f)))
                using (pm.At(new Vector3(0f, 0f, 2.4f)))
                {
                    pm.Lathe(_pearl, Profile(2.95f, 0f, 2.7f, 0.55f, 1.9f, 1.15f, 0.8f, 1.5f, 0f, 1.6f), 28, scallop, false);
                }

                using (pm.At(new Vector3(0f, 1.15f, 0.2f)))
                {
                    pm.NGon(_pearlShade, 2.3f, 0.12f, 14);
                    using (pm.At(new Vector3(0f, 0.85f, -0.3f)))
                    {
                        pm.Sphere(_glowPearl, 0.72f, 14, 9);
                    }
                }

                Building(r, "ClamHouse", pm);
            }

            {
                // oxygen station: seaweed-green tank, pearl bands, glowing aqua oxygen dome (bubbles placed by the recipe)
                var pm = new ProcMesh();
                pm.NGon(_navy, 1.9f, 0.35f, 8, 0.1f);
                using (pm.At(new Vector3(0f, 0.35f, 0f)))
                {
                    pm.Cylinder(_seaweed, 1.25f, 1.1f, 4.2f, 14);
                    foreach (float y in new[] { 0.6f, 2.1f, 3.6f })
                    {
                        using (pm.At(new Vector3(0f, y, 0f)))
                        {
                            pm.Torus(_pearl, 1.22f, 0.14f, 16, 5);
                        }
                    }

                    using (pm.At(new Vector3(0f, 4.2f, 0f)))
                    {
                        Dome(pm, _lens, 1.1f, 1.0f, 14);
                        using (pm.At(new Vector3(0f, 0.45f, 0f)))
                        {
                            pm.Sphere(_glowTeal, 0.45f, 10, 6);
                        }
                    }

                    foreach (float s in new[] { -1f, 1f })
                    {
                        pm.Tube(_silver, new[] { new Vector3(s * 1.1f, 1.2f, 0.4f), new Vector3(s * 1.9f, 1.0f, 0.6f), new Vector3(s * 2.0f, 0.1f, 0.6f) }, 0.16f, 6);
                    }
                }

                Building(r, "OxygenStation", pm);
            }

            {
                // sea garden: pearl ring planter full of coral, kelp tufts and glow pods
                var pm = new ProcMesh();
                pm.Torus(_pearl, 2.3f, 0.3f, 24, 6);
                pm.NGon(_seaweed, 2.2f, 0.18f, 16);
                Material[] tips = { _glowPink, _glowGold, _glowTeal };
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = Around(i * 60f + random.Range(-15f, 15f), random.Range(0.6f, 1.6f), 0.15f);
                    Material m = i % 3 == 0 ? _coralOrange : i % 3 == 1 ? _coralPink : _coralPurple;
                    Branch(pm, m, tips[i % 3], p, new Vector3(random.Range(-0.3f, 0.3f), 1f, random.Range(-0.3f, 0.3f)), random.Range(0.7f, 1.1f), 0.1f, 1, random);
                }

                Building(r, "SeaGarden", pm);
            }
        }

        private static void ResearchDistrict(Result r)
        {
            {
                // glass lab: turquoise ring base, big lens dome with a glowing specimen jelly inside, catwalk ring
                var pm = new ProcMesh();
                pm.NGon(_turq, 3.2f, 0.7f, 16, 0.2f);
                using (pm.At(new Vector3(0f, 0.7f, 0f)))
                {
                    Dome(pm, _lens, 2.75f, 2.9f, 18);
                    using (pm.At(new Vector3(0f, 1.3f, 0f)))
                    {
                        pm.Lathe(_jelly, Profile(0f, 0f, 0.8f, 0.05f, 0.85f, 0.4f, 0.5f, 0.85f, 0f, 0.95f), 12);
                    }

                    pm.Torus(_silver, 3.05f, 0.12f, 24, 4);
                    using (pm.At(new Vector3(0f, 1.6f, 0f)))
                    {
                        pm.Torus(_glowPurple, 2.62f, 0.06f, 24, 4);
                    }

                    pm.Tube(_silver, new[] { new Vector3(0f, 2.85f, 0f), new Vector3(0f, 4.3f, 0f) }, 0.07f, 5);
                    using (pm.At(new Vector3(0f, 4.35f, 0f)))
                    {
                        pm.Sphere(_glowTeal, 0.18f, 8, 5);
                    }
                }

                Building(r, "GlassLab", pm);
            }

            {
                // specimen tubes: five lens capsules holding glowing sea creatures on a navy plinth
                var pm = new ProcMesh();
                pm.Extrude(_navy, ProcMesh.RoundedRect(5.2f, 2.4f, 0.8f), 0.45f, 0.1f);
                for (int i = 0; i < 5; i++)
                {
                    var c = new Vector3(-2f + i, 0.45f, (i % 2) * 0.5f - 0.25f);
                    float h = 2.2f + (i % 3) * 0.5f;
                    using (pm.At(c))
                    {
                        pm.Cylinder(_silver, 0.45f, 0.45f, 0.2f, 10);
                        using (pm.At(new Vector3(0f, 0.2f, 0f)))
                        {
                            pm.Cylinder(_lens, 0.38f, 0.38f, h, 12);
                        }

                        using (pm.At(new Vector3(0f, 0.2f + h, 0f)))
                        {
                            pm.Cylinder(_silver, 0.45f, 0.3f, 0.25f, 10);
                        }

                        using (pm.At(new Vector3(0f, 0.2f + h * 0.55f, 0f)))
                        {
                            pm.Sphere(i % 2 == 0 ? _glowPurple : _glowJelly, 0.22f, 8, 5);
                        }
                    }
                }

                Building(r, "SpecimenTubes", pm);
            }

            {
                // spiral lab tower: tapering violet / turquoise tiers wrapped by a glowing helix
                var pm = new ProcMesh();
                pm.NGon(_turq, 2.2f, 0.4f, 10, 0.12f);
                float y = 0.4f;
                for (int i = 0; i < 4; i++)
                {
                    float rad = Mathf.Lerp(1.7f, 0.9f, i / 3f);
                    using (pm.At(new Vector3(0f, y, 0f), new Vector3(0f, i * 18f, 0f)))
                    {
                        pm.Cylinder(i % 2 == 0 ? _violet : _turq, rad, rad * 0.88f, 1.7f, 10, false);
                        using (pm.At(new Vector3(0f, 0.85f, 0f)))
                        {
                            pm.Torus(_lensViolet, rad * 0.95f, 0.14f, 14, 4);
                        }
                    }

                    y += 1.7f;
                }

                pm.Tube(_glowTeal, ProcMesh.Helix(1.95f, 0.5f, y - 0.4f, 2.6f, 48), 0.07f, 4);
                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    pm.Crystal(_glowPurple, 0.45f, 1.3f, 0.3f, 6);
                }

                Building(r, "SpiralLab", pm);
            }

            {
                // water hologram pedestal: floating aqua rings round a lens sphere (rings spin)
                var basePm = new ProcMesh();
                basePm.NGon(_navy, 1.5f, 0.5f, 8, 0.15f);
                using (basePm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    basePm.Cylinder(_silver, 0.5f, 0.3f, 1.4f, 8, false);
                    using (basePm.At(new Vector3(0f, 2.3f, 0f)))
                    {
                        basePm.Sphere(_lens, 0.65f, 12, 8);
                    }
                }

                var rings = new ProcMesh();
                using (rings.At(Vector3.zero, new Vector3(20f, 0f, 0f)))
                {
                    rings.Torus(_glowTeal, 1.05f, 0.05f, 24, 4);
                }

                using (rings.At(Vector3.zero, new Vector3(-25f, 60f, 0f)))
                {
                    rings.Torus(_glowJelly, 1.3f, 0.04f, 24, 4);
                }

                ModelParts(r, "Atl_HoloWater", Usage.Dynamic, new Part("Body", basePm),
                    new Part("Rings", rings) { Position = new Vector3(0f, 2.8f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 35f });
            }
        }

        private static void NeonDistrict(Result r)
        {
            {
                // curved shell tower: a stack of pearl / gold discs bending along an arc, crystal tip
                var pm = new ProcMesh();
                pm.NGon(_navy, 2.3f, 0.4f, 12, 0.12f);
                Vector3 prev = new Vector3(0f, 0.4f, 0f);
                for (int i = 0; i < 11; i++)
                {
                    float t = i / 10f;
                    var c = new Vector3(Mathf.Sin(t * 1.4f) * 1.1f, 0.4f + t * 6.9f, 0f);
                    float rad = Mathf.Lerp(1.8f, 0.6f, t);
                    using (pm.At(c, new Vector3(0f, 0f, -t * 22f)))
                    {
                        pm.Cylinder(i % 3 == 2 ? _amber : _pearl, rad, rad * 0.92f, 0.72f, 14);
                        if (i % 3 == 1)
                        {
                            using (pm.At(new Vector3(0f, 0.36f, 0f)))
                            {
                                pm.Torus(_lensViolet, rad * 0.97f, 0.11f, 16, 4);
                            }
                        }
                    }

                    prev = c;
                }

                using (pm.At(prev + new Vector3(0.2f, 0.75f, 0f)))
                {
                    pm.Crystal(_glowGold, 0.32f, 1.1f, 0.2f, 5);
                }

                Building(r, "CurvedTower", pm);
            }

            {
                // conch arcade: a spiral conch market hall with a gold-lit arched front
                var pm = new ProcMesh();
                pm.NGon(_amber, 2.9f, 0.3f, 14, 0.1f);
                using (pm.At(new Vector3(0f, 0.3f, 0f)))
                {
                    pm.Lathe(_coralPink, Profile(2.4f, 0f, 2.6f, 1.2f, 2.2f, 2.3f, 1.4f, 3.4f, 0.7f, 4.6f, 0.15f, 5.6f, 0f, 5.75f), 16,
                        a => 1f + 0.09f * Mathf.Sin(a * 3f), false);
                    pm.Tube(_pearl, ProcMesh.Helix(2.45f, 0.4f, 5.2f, 2.2f, 40), 0.16f, 5, true, 0.05f);
                    using (pm.At(new Vector3(0f, 0f, 2.25f)))
                    {
                        pm.Arch(_pearl, 1.0f, 1.3f, 0.6f, 10, 0.8f);
                        using (pm.At(new Vector3(0f, 0.9f, 0.05f), new Vector3(90f, 0f, 0f)))
                        {
                            pm.Cylinder(_lensAmber, 1.0f, 1.0f, 0.1f, 12, false);
                        }
                    }
                }

                Building(r, "ConchArcade", pm);
            }

            {
                // plaza fountain: gold paver disc, a ring of pearl columns with glowing caps, a floating magenta crystal
                var pm = new ProcMesh();
                pm.NGon(_amber, 3.2f, 0.15f, 18);
                pm.NGon(_pearl, 1.4f, 0.5f, 12, 0.1f);
                for (int i = 0; i < 6; i++)
                {
                    using (pm.At(Around(i * 60f, 2.6f, 0.15f)))
                    {
                        pm.Cylinder(_pearl, 0.2f, 0.16f, 2.4f, 8);
                        using (pm.At(new Vector3(0f, 2.4f, 0f)))
                        {
                            pm.Sphere(i % 2 == 0 ? _glowGold : _glowPink, 0.24f, 8, 5);
                        }
                    }
                }

                using (pm.At(new Vector3(0f, 2.1f, 0f)))
                {
                    pm.Crystal(_glowPink, 0.55f, 1.0f, 0.8f, 6);
                }

                Building(r, "PlazaFountain", pm);
            }

            {
                // market pod: violet dome kiosk with four coral petal awnings and gold lanterns
                var pm = new ProcMesh();
                pm.NGon(_pearlShade, 2.0f, 0.2f, 12);
                pm.Cylinder(_pearl, 1.2f, 1.1f, 1.6f, 14);
                using (pm.At(new Vector3(0f, 1.6f, 0f)))
                {
                    Dome(pm, _violet, 1.35f, 1.2f, 14);
                    using (pm.At(new Vector3(0f, 1.2f, 0f)))
                    {
                        pm.Sphere(_glowGold, 0.22f, 8, 5);
                    }
                }

                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f;
                    using (pm.At(Around(a, 1.2f, 1.55f), new Vector3(0f, 90f - a, 0f)))
                    using (pm.At(Vector3.zero, new Vector3(-25f, 0f, 0f)))
                    {
                        pm.Extrude(i % 2 == 0 ? _coralOrange : _coralPink, new[] { new Vector2(-0.7f, 0f), new Vector2(0.7f, 0f), new Vector2(0.4f, 1.1f), new Vector2(0f, 1.3f), new Vector2(-0.4f, 1.1f) }, 0.07f);
                    }

                    using (pm.At(Around(a + 45f, 1.65f, 1.0f)))
                    {
                        pm.Sphere(_glowGold, 0.14f, 6, 4);
                    }
                }

                Building(r, "MarketPod", pm);
            }
        }

        private static void IndustrialDistrict(Result r)
        {
            {
                // heat pipes: copper arches with glowing orange heat bands and valves
                var pm = new ProcMesh();
                for (int k = 0; k < 3; k++)
                {
                    float z = -1.2f + k * 1.2f;
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = i / 10f;
                        path.Add(new Vector3(Mathf.Lerp(-2.4f, 2.4f, t), 0.3f + Mathf.Sin(t * Mathf.PI) * (2.2f - k * 0.4f), z));
                    }

                    pm.Tube(_copper, path, 0.24f, 8);
                    for (int i = 2; i <= 8; i += 3)
                    {
                        using (pm.At(path[i], Quaternion.FromToRotation(Vector3.up, path[i + 1] - path[i - 1]), Vector3.one))
                        {
                            pm.Torus(_glowOrange, 0.27f, 0.06f, 12, 4);
                        }
                    }
                }

                foreach (float x in new[] { -2.4f, 2.4f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.Extrude(_bronze, ProcMesh.RoundedRect(0.9f, 3.4f, 0.2f), 0.6f, 0.08f);
                    }
                }

                Building(r, "HeatPipes", pm);
            }

            {
                // repair bay: cradle with a half-built hull and two robot arms
                var pm = new ProcMesh();
                pm.Extrude(_navy, ProcMesh.RoundedRect(5.4f, 3.2f, 0.4f), 0.3f, 0.06f);
                foreach (float z in new[] { -1.0f, 1.0f })
                {
                    using (pm.At(new Vector3(0f, 0.3f, z)))
                    {
                        pm.Arch(_copper, 1.15f, 1.4f, 0.3f, 8, 0f);
                    }
                }

                using (pm.At(new Vector3(0f, 1.5f, 0f), new Vector3(90f, 0f, 0f), new Vector3(1f, 1f, 0.85f)))
                {
                    pm.Lathe(_hullYellow, Profile(0f, -2.4f, 0.7f, -2f, 1.05f, -0.8f, 1.05f, 1.2f, 0.75f, 2.1f, 0f, 2.4f), 12);
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    pm.Tube(_silver, new[] { new Vector3(s * 2.4f, 0.3f, 1.3f), new Vector3(s * 2.4f, 2.6f, 1.3f), new Vector3(s * 1.2f, 3.1f, 0.6f), new Vector3(s * 0.7f, 2.6f, 0.4f) }, 0.12f, 6);
                    using (pm.At(new Vector3(s * 0.7f, 2.55f, 0.4f)))
                    {
                        pm.Sphere(_glowOrange, 0.14f, 6, 4);
                    }
                }

                Building(r, "RepairBay", pm);
            }

            {
                // drill rig: copper tripod with a spinning turbine wheel and a glowing bore
                var basePm = new ProcMesh();
                for (int i = 0; i < 3; i++)
                {
                    basePm.Tube(_copper, new[] { Around(i * 120f, 2.0f, 0f), new Vector3(0f, 4.6f, 0f) }, 0.16f, 6);
                }

                basePm.NGon(_bronze, 0.9f, 0.4f, 8);
                using (basePm.At(new Vector3(0f, 0.4f, 0f)))
                {
                    basePm.Cylinder(_glowOrange, 0.45f, 0.45f, 0.2f, 10);
                }

                using (basePm.At(new Vector3(0f, 4.6f, 0f)))
                {
                    basePm.Cylinder(_bronze, 0.5f, 0.35f, 0.6f, 8);
                }

                var wheel = new ProcMesh();
                using (wheel.At(Vector3.zero, new Vector3(90f, 0f, 0f)))
                {
                    wheel.Gear(_amber, 1.0f, 0.18f, 10, 0.22f, 0.3f, _bronze);
                }

                ModelParts(r, "Atl_DrillRig", Usage.Dynamic, new Part("Body", basePm),
                    new Part("Wheel", wheel) { Position = new Vector3(0f, 3.4f, 0.75f), SpinAxis = Vector3.forward, SpinDegreesPerSecond = 60f });
            }
        }

        private static void AbyssalDistrict(Result r, CampaignRandom random)
        {
            {
                // ancient alien statue: robed figure with an elongated head and violet eyes on a stepped pedestal
                var pm = new ProcMesh();
                pm.NGon(_stoneAncient, 1.8f, 0.5f, 8, 0.2f);
                using (pm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    pm.NGon(_bronze, 1.3f, 0.4f, 8, 0.12f);
                    using (pm.At(new Vector3(0f, 0.4f, 0f)))
                    {
                        pm.Lathe(_stoneAncient, Profile(1.0f, 0f, 0.95f, 1.2f, 0.75f, 2.6f, 0.55f, 3.4f, 0.3f, 3.7f), 10, null, false);
                        Ellipsoid(pm, _stoneAncient, new Vector3(0f, 4.45f, 0.05f), new Vector3(0.55f, 0.85f, 0.6f), 10, 7);
                        foreach (float s in new[] { -1f, 1f })
                        {
                            Ellipsoid(pm, _glowPurple, new Vector3(s * 0.24f, 4.55f, 0.52f), new Vector3(0.14f, 0.09f, 0.06f), 6, 4);
                            pm.Tube(_stoneAncient, new[] { new Vector3(s * 0.7f, 3.2f, 0f), new Vector3(s * 0.95f, 2.4f, 0.3f), new Vector3(s * 0.5f, 1.9f, 0.6f) }, 0.18f, 6);
                        }

                        using (pm.At(new Vector3(0f, 2.0f, 0.75f)))
                        {
                            pm.Crystal(_glowPurple, 0.25f, 0.5f, 0.3f, 5);
                        }
                    }
                }

                Building(r, "AlienStatue", pm);
            }

            {
                // crystal cluster: violet / magenta shards round a dark rock
                var pm = new ProcMesh();
                pm.NGon(_rockAbyss, 1.3f, 0.6f, 6, 0.5f, random.Range(0f, 60f));
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 51f + random.Range(-10f, 10f);
                    using (pm.At(Around(a, random.Range(0.2f, 1.0f), 0.4f), new Vector3(random.Range(-25f, 25f), a, random.Range(-25f, 25f))))
                    {
                        pm.Crystal(i % 3 == 0 ? _glowPink : _glowPurple, random.Range(0.18f, 0.32f), random.Range(0.9f, 2.0f), 0.2f, 5);
                    }
                }

                Building(r, "CrystalCluster", pm);
            }

            {
                // ancient wreck: a half-buried alien saucer hull with broken ribs and violet seams
                var pm = new ProcMesh();
                using (pm.At(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0f, 18f)))
                {
                    pm.Lathe(_bronze, Profile(0f, -0.6f, 2.4f, -0.2f, 3.0f, 0.2f, 2.2f, 0.7f, 0.9f, 1.15f, 0f, 1.25f), 18, a => 1f - 0.08f * Mathf.Abs(Mathf.Sin(a * 2.5f)), false);
                    pm.Torus(_glowPurple, 2.75f, 0.06f, 24, 4);
                }

                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(-0.8f + i * 0.9f, 0f, -2.4f), new Vector3(0f, 0f, random.Range(-15f, 15f))))
                    {
                        pm.Arch(_stoneAncient, 0.9f - i * 0.1f, 1.1f - i * 0.1f, 0.25f, 6, 0.3f);
                    }
                }

                Building(r, "Wreck", pm);
            }
        }

        // ------------------------------------------------------------------ transit corridor pieces

        private static void Corridor(Result r)
        {
            {
                // lane post: slim pearl post, aqua glowing ring and tip
                var pm = new ProcMesh();
                pm.Cylinder(_pearlShade, 0.16f, 0.16f, 0.12f, 8);
                pm.Cylinder(_pearl, 0.1f, 0.07f, 0.85f, 8);
                using (pm.At(new Vector3(0f, 0.6f, 0f)))
                {
                    pm.Torus(_glowCyan, 0.11f, 0.035f, 10, 4);
                }

                using (pm.At(new Vector3(0f, 0.9f, 0f)))
                {
                    pm.Sphere(_glowCyan, 0.09f, 8, 5);
                }

                Building(r, "LanePost", pm);
            }

            {
                // glass conduit: a 6 m lens tube on pearl cradles with an inner glowing energy core (along +Z)
                var pm = new ProcMesh();
                pm.Tube(_lens, new[] { new Vector3(0f, 0.45f, -3f), new Vector3(0f, 0.45f, 3f) }, 0.26f, 10);
                pm.Tube(_glowCyan, new[] { new Vector3(0f, 0.45f, -2.95f), new Vector3(0f, 0.45f, 2.95f) }, 0.08f, 5);
                foreach (float z in new[] { -2.6f, 0f, 2.6f })
                {
                    using (pm.At(new Vector3(0f, 0f, z)))
                    {
                        pm.Extrude(_pearl, ProcMesh.RoundedRect(0.7f, 0.3f, 0.12f), 0.3f, 0.05f);
                        using (pm.At(new Vector3(0f, 0.45f, 0f), new Vector3(90f, 0f, 0f)))
                        {
                            pm.Torus(_pearlShade, 0.3f, 0.06f, 12, 4);
                        }
                    }
                }

                Building(r, "GlassConduit", pm);
            }

            {
                // transit gate: a pearl arch over the lane (opening along Z, 7.4 m clear span) with aqua light ribs
                var pm = new ProcMesh();
                pm.Arch(_pearl, 3.7f, 4.2f, 0.7f, 16, 0.4f);
                using (pm.At(new Vector3(0f, 0f, 0.38f)))
                {
                    pm.Arch(_glowCyan, 3.72f, 3.84f, 0.06f, 16, 0.4f);
                }

                using (pm.At(new Vector3(0f, 0f, -0.38f)))
                {
                    pm.Arch(_glowPink, 3.72f, 3.84f, 0.06f, 16, 0.4f);
                }

                using (pm.At(new Vector3(0f, 4.25f, 0f)))
                {
                    pm.Sphere(_glowPearl, 0.32f, 10, 6);
                }

                foreach (float x in new[] { -3.95f, 3.95f })
                {
                    using (pm.At(new Vector3(x, -0.4f, 0f)))
                    {
                        pm.NGon(_pearlShade, 0.55f, 0.5f, 8, 0.1f);
                    }
                }

                Building(r, "TransitGate", pm);
            }
        }

        // ------------------------------------------------------------------ giant landmarks (PF_Sea_Lm_*)

        private static void Landmarks(Result r, CampaignRandom random)
        {
            {
                // THE GRAND PEARL PALACE: tiered pearl terraces, a giant scalloped clam opened over a warm glowing pearl,
                // ringed by coral columns with amber capitals
                var pm = new ProcMesh();
                pm.NGon(_pearlShade, 6.4f, 0.4f, 24, 0.2f);
                using (pm.At(new Vector3(0f, 0.4f, 0f)))
                {
                    pm.NGon(_pearl, 5.4f, 0.45f, 24, 0.2f);
                }

                System.Func<float, float> scallop = a => 1f + 0.06f * Mathf.Cos(a * 16f);
                using (pm.At(new Vector3(0f, 0.85f, 0f)))
                {
                    pm.Lathe(_coralPink, Profile(0f, 0f, 3.4f, 0.3f, 4.3f, 1.4f, 4.5f, 1.8f), 32, scallop, false);
                    using (pm.At(new Vector3(0f, 1.8f, -3.8f), new Vector3(-42f, 0f, 0f)))
                    using (pm.At(new Vector3(0f, 0f, 3.8f)))
                    {
                        pm.Lathe(_pearl, Profile(4.55f, 0f, 4.2f, 0.9f, 3.0f, 1.8f, 1.2f, 2.4f, 0f, 2.55f), 32, scallop, false);
                    }

                    using (pm.At(new Vector3(0f, 3.1f, 0.4f)))
                    {
                        pm.Sphere(_glowPearl, 1.6f, 18, 12);
                    }
                }

                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f + 18f;
                    if (a > 60f && a < 120f)
                    {
                        continue; // open front towards the pearl
                    }

                    using (pm.At(Around(a, 5.9f, 0.4f)))
                    {
                        pm.Cylinder(_coralOrange, 0.32f, 0.26f, 4.2f, 10);
                        using (pm.At(new Vector3(0f, 4.2f, 0f)))
                        {
                            pm.Cylinder(_amber, 0.3f, 0.5f, 0.35f, 10);
                            using (pm.At(new Vector3(0f, 0.55f, 0f)))
                            {
                                pm.Sphere(_glowGold, 0.22f, 8, 5);
                            }
                        }
                    }
                }

                Model(r, "Lm_PearlPalace", pm);
            }

            {
                // THE DNA SPIRAL OBSERVATORY: lens dome, a glowing double helix with pearl rungs, tilted energy rings
                var basePm = new ProcMesh();
                basePm.NGon(_turq, 4.6f, 0.6f, 16, 0.2f);
                using (basePm.At(new Vector3(0f, 0.6f, 0f)))
                {
                    Dome(basePm, _lens, 3.6f, 2.4f, 18);
                }

                Vector3[] a1 = ProcMesh.Helix(1.7f, 2.4f, 13.5f, 2.4f, 72);
                var a2 = new Vector3[a1.Length];
                for (int i = 0; i < a1.Length; i++)
                {
                    a2[i] = new Vector3(-a1[i].x, a1[i].y, -a1[i].z);
                }

                basePm.Tube(_glowCyan, a1, 0.22f, 6);
                basePm.Tube(_glowPink, a2, 0.22f, 6);
                for (int i = 2; i < a1.Length - 1; i += 3)
                {
                    basePm.Tube(i % 2 == 0 ? _pearl : _amber, new[] { a1[i], a2[i] }, 0.08f, 5);
                }

                var rings = new ProcMesh();
                float[] heights = { 4.5f, 8.2f, 11.6f };
                for (int i = 0; i < heights.Length; i++)
                {
                    using (rings.At(new Vector3(0f, heights[i], 0f), new Vector3(12f + i * 6f, i * 60f, 0f)))
                    {
                        rings.Torus(i == 1 ? _glowPink : _glowPurple, 3.1f - i * 0.35f, 0.09f, 32, 4);
                    }
                }

                ModelParts(r, "Lm_DnaObservatory", Usage.Dynamic, new Part("Body", basePm),
                    new Part("Rings", rings) { SpinAxis = Vector3.up, SpinDegreesPerSecond = 14f });
            }

            {
                // THE OCEAN CRYSTAL SPIRE: stepped navy / gold platform, a tall gold crystal, violet shards, a slow halo
                var basePm = new ProcMesh();
                basePm.NGon(_navy, 5.2f, 0.5f, 8, 0.25f);
                using (basePm.At(new Vector3(0f, 0.5f, 0f)))
                {
                    basePm.NGon(_amber, 4.0f, 0.5f, 8, 0.25f, 22.5f);
                    using (basePm.At(new Vector3(0f, 0.5f, 0f)))
                    {
                        basePm.NGon(_pearl, 2.8f, 0.6f, 8, 0.2f);
                        using (basePm.At(new Vector3(0f, 0.6f, 0f)))
                        {
                            basePm.Crystal(Level05Atmosphere.SeaGlow("CrystalGold", Hex(0xFFC66D), 1.25f), 1.5f, 11.5f, 0.6f, 6, 0.2f);
                            for (int i = 0; i < 6; i++)
                            {
                                float a = i * 60f + 30f;
                                using (basePm.At(Around(a, 1.9f, 0f), new Vector3(0f, -a, 18f)))
                                {
                                    basePm.Crystal(i % 2 == 0 ? _glowPurple : _glowPink, 0.45f, 3.6f + (i % 3) * 0.8f, 0.3f, 5);
                                }
                            }
                        }
                    }
                }

                var halo = new ProcMesh();
                for (int i = 0; i < 8; i++)
                {
                    using (halo.At(Around(i * 45f, 3.4f, Mathf.Sin(i * 1.3f) * 0.6f), new Vector3(0f, i * 45f, 25f)))
                    {
                        halo.Crystal(i % 2 == 0 ? _glowGold : _glowPurple, 0.22f, 0.6f, 0.6f, 4);
                    }
                }

                ModelParts(r, "Lm_CrystalSpire", Usage.Dynamic, new Part("Body", basePm),
                    new Part("Halo", halo) { Position = new Vector3(0f, 8.5f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = -18f });
            }

            {
                // THE HYDROTHERMAL REACTOR: copper drum, caged orange core, chimneys (bubble anchors), spinning turbine ring
                var basePm = new ProcMesh();
                basePm.NGon(_navy, 6.2f, 0.4f, 16, 0.15f);
                using (basePm.At(new Vector3(0f, 0.4f, 0f)))
                {
                    basePm.Cylinder(_copper, 4.6f, 4.2f, 3.2f, 20);
                    foreach (float y in new[] { 0.8f, 2.4f })
                    {
                        using (basePm.At(new Vector3(0f, y, 0f)))
                        {
                            basePm.Torus(_glowOrange, 4.45f - y * 0.1f, 0.1f, 32, 4);
                        }
                    }

                    using (basePm.At(new Vector3(0f, 3.2f, 0f)))
                    {
                        basePm.Cylinder(_bronze, 3.0f, 2.2f, 1.2f, 16);
                        using (basePm.At(new Vector3(0f, 2.6f, 0f)))
                        {
                            basePm.Sphere(_glowOrange, 1.4f, 14, 9);
                            for (int i = 0; i < 6; i++)
                            {
                                var bar = new List<Vector3>();
                                for (int k = 0; k <= 6; k++)
                                {
                                    float t = (k / 6f - 0.5f) * Mathf.PI;
                                    bar.Add(Around(i * 60f, Mathf.Cos(t) * 1.75f, Mathf.Sin(t) * 1.75f));
                                }

                                basePm.Tube(_bronze, bar, 0.1f, 5);
                            }
                        }
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        using (basePm.At(Around(i * 90f + 45f, 5.0f, -0.4f)))
                        {
                            basePm.Cylinder(_copper, 0.6f, 0.45f, 7.2f, 10);
                            using (basePm.At(new Vector3(0f, 6.2f, 0f)))
                            {
                                basePm.Torus(_glowOrange, 0.48f, 0.08f, 12, 4);
                            }
                        }
                    }
                }

                var turbine = new ProcMesh();
                turbine.Torus(_amber, 5.4f, 0.16f, 40, 5);
                for (int i = 0; i < 12; i++)
                {
                    using (turbine.At(Around(i * 30f, 5.4f, 0f), new Vector3(30f, -i * 30f, 0f)))
                    {
                        turbine.Box(_silver, new Vector3(0.12f, 0.9f, 0.6f));
                    }
                }

                ModelParts(r, "Lm_Reactor", Usage.Dynamic, new Part("Body", basePm),
                    new Part("Turbine", turbine) { Position = new Vector3(0f, 2.2f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 22f });
            }

            {
                // THE ABYSSAL RIFT GATE: a colossal ancient ring standing on stepped bronze footings, rune glows, violet portal
                var pm = new ProcMesh();
                pm.Extrude(_sandstone, ProcMesh.RoundedRect(17f, 7f, 1.5f), 0.8f, 0.3f);
                using (pm.At(new Vector3(0f, 0.8f, 0f)))
                {
                    pm.Extrude(_stoneShadow, ProcMesh.RoundedRect(13f, 5f, 1.2f), 0.6f, 0.2f);
                }

                using (pm.At(new Vector3(0f, 8.4f, 0f), new Vector3(90f, 0f, 0f)))
                {
                    pm.Torus(_sandstone, 6.6f, 0.95f, 40, 8);
                    pm.Torus(_glyphAqua, 5.55f, 0.16f, 40, 4);
                    pm.Cylinder(_waterPool, 5.5f, 5.5f, 0.12f, 32, false);
                }

                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    using (pm.At(new Vector3(Mathf.Cos(a) * 6.6f, 8.4f + Mathf.Sin(a) * 6.6f, 0.95f), new Vector3(0f, 0f, i * 30f)))
                    {
                        pm.Box(i % 3 == 0 ? _glyphGold : _glyphAqua, new Vector3(0.6f, 0.25f, 0.12f));
                    }
                }

                foreach (float x in new[] { -6.2f, 6.2f })
                {
                    using (pm.At(new Vector3(x, 1.4f, 0f)))
                    {
                        pm.NGon(_stoneShadow, 1.4f, 2.4f, 6, 0.4f);
                        using (pm.At(new Vector3(0f, 2.4f, 0f)))
                        {
                            pm.Crystal(_glyphAqua, 0.5f, 1.6f, 0.2f, 5);
                        }
                    }
                }

                Model(r, "Lm_RiftGate", pm);
            }

            {
                // background giant: a habitat dome cage (pearl ribs, lens panels, glowing crown) for the skyline
                var pm = new ProcMesh();
                pm.NGon(_pearlShade, 15f, 1.2f, 24, 0.5f);
                using (pm.At(new Vector3(0f, 1.2f, 0f)))
                {
                    Dome(pm, _lens, 13.4f, 10.5f, 24);
                    for (int i = 0; i < 12; i++)
                    {
                        var rib = new List<Vector3>();
                        for (int k = 0; k <= 8; k++)
                        {
                            float t = k / 8f * Mathf.PI * 0.5f;
                            rib.Add(Around(i * 30f, Mathf.Cos(t) * 13.6f, Mathf.Sin(t) * 10.7f));
                        }

                        pm.Tube(_pearl, rib, 0.32f, 6, true, 0.18f);
                    }

                    foreach (float y in new[] { 3.5f, 7.2f })
                    {
                        float rr = 13.6f * Mathf.Cos(Mathf.Asin(y / 10.7f));
                        using (pm.At(new Vector3(0f, y, 0f)))
                        {
                            pm.Torus(_amber, rr, 0.22f, 40, 5);
                        }
                    }

                    using (pm.At(new Vector3(0f, 10.6f, 0f)))
                    {
                        pm.Sphere(_glowPearl, 1.3f, 14, 9);
                    }

                    using (pm.At(new Vector3(0f, 0f, 0f)))
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            Vector3 p = Around(i * 72f + 10f, random.Range(3f, 8f), 0f);
                            using (pm.At(p))
                            {
                                pm.Cylinder(i % 2 == 0 ? _pearl : _coralOrange, 1.4f, 0.9f, random.Range(3f, 6.5f), 10);
                            }
                        }
                    }
                }

                Model(r, "Lm_HabitatDome", pm);
            }

            {
                // background giant: an energy column - a pylon of stacked rings rising out of the sea floor
                var pm = new ProcMesh();
                pm.NGon(_navy, 3.4f, 1.0f, 8, 0.4f);
                using (pm.At(new Vector3(0f, 1f, 0f)))
                {
                    pm.Cylinder(_silver, 1.3f, 0.7f, 16f, 10);
                    for (int i = 0; i < 6; i++)
                    {
                        using (pm.At(new Vector3(0f, 2f + i * 2.4f, 0f)))
                        {
                            pm.Torus(i % 2 == 0 ? _glowCyan : _glowPink, 1.6f - i * 0.12f, 0.16f, 20, 4);
                        }
                    }

                    using (pm.At(new Vector3(0f, 16f, 0f)))
                    {
                        pm.Crystal(_glowCyan, 1.0f, 2.6f, 0.6f, 6);
                    }
                }

                Model(r, "Lm_EnergyColumn", pm);
            }

            {
                // background giant: pressure pipe works - three huge copper pipes arching out of the ridge
                var pm = new ProcMesh();
                for (int k = 0; k < 3; k++)
                {
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 14; i++)
                    {
                        float t = i / 14f;
                        path.Add(new Vector3(Mathf.Lerp(-14f, 14f, t), Mathf.Sin(t * Mathf.PI) * (8f - k * 1.6f), -3f + k * 3f));
                    }

                    pm.Tube(_copper, path, 1.0f - k * 0.15f, 10);
                    for (int i = 2; i <= 12; i += 2)
                    {
                        using (pm.At(path[i], Quaternion.FromToRotation(Vector3.up, path[i + 1] - path[i - 1]), Vector3.one))
                        {
                            pm.Torus(i % 4 == 0 ? _glowOrange : _bronze, 1.05f - k * 0.15f, 0.16f, 16, 4);
                        }
                    }
                }

                Model(r, "Lm_PressurePipes", pm);
            }
        }
    }
}
