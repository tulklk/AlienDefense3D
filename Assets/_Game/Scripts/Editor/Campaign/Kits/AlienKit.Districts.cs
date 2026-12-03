using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>District models of the alien metropolis: Xenogen Hydroponic Farm, Neon Orbit Market, the Signal Nexus
    /// plaza, Celestial Bio-Park and Galaxy Fun Park. Alien flora lives here too (Tree* / Shrub* = soft scenery).</summary>
    public static partial class AlienKit
    {
        // =================================================================== XENOGEN HYDROPONIC FARM

        private static void Farm(Result r, CampaignRandom random)
        {
            // ---- hydroponic dome (9 x 9 m, 4.2 m): ring base, silver ribs over tinted glass, magenta grow-light ridge
            var dome = new ProcMesh();
            Foundation(dome, 9.6f, 9.6f);
            using (dome.At(new Vector3(0f, 0.22f, 0f)))
            {
                dome.Cylinder(_a.Alloy, 4.5f, 4.4f, 0.7f, 28);
                using (dome.At(new Vector3(0f, 0.7f, 0f)))
                {
                    Dome(dome, _a.GlassCyan, 4.4f, 3.3f, 28, 7);
                    Ring(dome, _a.GlowMagenta, 4.42f, 0.05f, 32);
                    for (int i = 0; i < 8; i++)
                    {
                        using (dome.At(Vector3.zero, new Vector3(0f, i * 45f, 0f)))
                        {
                            // one rib: arc of short boxes from the rim to the crown
                            for (int k = 0; k < 6; k++)
                            {
                                float t0 = k / 6f, t1 = (k + 1) / 6f;
                                float a0 = t0 * Mathf.PI * 0.5f, a1 = t1 * Mathf.PI * 0.5f;
                                Vector3 p0 = new Vector3(Mathf.Cos(a0) * 4.45f, Mathf.Sin(a0) * 3.35f, 0f);
                                Vector3 p1 = new Vector3(Mathf.Cos(a1) * 4.45f, Mathf.Sin(a1) * 3.35f, 0f);
                                Vector3 mid = (p0 + p1) * 0.5f, d = p1 - p0;
                                float pitch = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                                using (dome.At(mid, new Vector3(0f, 0f, -pitch)))
                                {
                                    dome.Box(_a.Silver, new Vector3(d.magnitude + 0.05f, 0.12f, 0.2f));
                                }
                            }
                        }
                    }

                    using (dome.At(new Vector3(0f, 3.3f, 0f)))
                    {
                        dome.Cylinder(_a.Silver, 0.7f, 0.55f, 0.35f, 14);
                        using (dome.At(new Vector3(0f, 0.35f, 0f)))
                        {
                            Ring(dome, _a.GlowMagenta, 0.6f, 0.06f, 16);
                            dome.Cylinder(_a.GlowMagenta, 0.2f, 0.2f, 0.5f, 10);
                        }
                    }

                    // glowing grow beds visible through the rim band
                    for (int i = 0; i < 12; i++)
                    {
                        using (dome.At(Vector3.zero, new Vector3(0f, i * 30f + 15f, 0f)))
                        {
                            using (dome.At(new Vector3(0f, -0.35f, 4.46f)))
                            {
                                dome.Box(_a.GlassMagenta, new Vector3(1.6f, 0.5f, 0.06f));
                            }
                        }
                    }
                }

                // airlock entrance
                using (dome.At(new Vector3(0f, 0f, 4.2f)))
                {
                    dome.BevelBlock(_a.Silver, new Vector3(2.4f, 2.8f, 1.6f), 0.4f);
                    using (dome.At(new Vector3(0f, 0f, 0.85f)))
                    {
                        GlowDoor(dome, _a.Alloy, _a.GlowMagenta, 1.2f, 2.2f);
                    }
                }

                // nutrient pipes round the base
                using (dome.At(new Vector3(0f, 0.35f, 5.1f)))
                {
                    Pipe(dome, _a.Silver, _a.GlowGreenSoft, 6f, 0.14f);
                }
            }

            Model(r, "HydroDome", dome);

            // ---- hydroponic tower (6 m): column with five ring trays of glowing plants
            var tower = new ProcMesh();
            Disc(tower, _a.Alloy, 1.5f, 0.3f, 18);
            using (tower.At(new Vector3(0f, 0.3f, 0f)))
            {
                tower.Cylinder(_a.Silver, 0.45f, 0.35f, 5.8f, 12);
                for (int t = 0; t < 5; t++)
                {
                    float y = 0.9f + t * 1.1f, radius = 1.5f - t * 0.12f;
                    using (tower.At(new Vector3(0f, y, 0f)))
                    {
                        FlatRing(tower, _a.White, radius, 0.45f, 0.16f, 20);
                        using (tower.At(new Vector3(0f, -0.04f, 0f)))
                        {
                            FlatRing(tower, _a.GlowMagenta, radius - 0.05f, radius - 0.2f, 0.03f, 20);
                        }

                        for (int i = 0; i < 8; i++)
                        {
                            float a = (i * 45f + t * 20f) * Mathf.Deg2Rad;
                            using (tower.At(new Vector3(Mathf.Cos(a) * (radius - 0.45f), 0.16f, Mathf.Sin(a) * (radius - 0.45f))))
                            {
                                tower.Sphere((i + t) % 3 == 0 ? _a.LeafPurple : _a.LeafTeal, 0.26f, 8, 5);
                            }
                        }
                    }
                }

                using (tower.At(new Vector3(0f, 5.8f, 0f)))
                {
                    tower.Sphere(_a.GlowCyan, 0.3f, 10, 6);
                }
            }

            Model(r, "HydroTower", tower);

            // ---- nutrient tank (3.6 m): big cylinder with a glowing liquid band, dome cap, feed pipes
            var tank = new ProcMesh();
            Disc(tank, _a.Alloy, 1.9f, 0.3f, 20);
            using (tank.At(new Vector3(0f, 0.3f, 0f)))
            {
                tank.Cylinder(_a.Silver, 1.6f, 1.6f, 2.8f, 20);
                using (tank.At(new Vector3(0f, 1.0f, 0f)))
                {
                    tank.Cylinder(_a.GlassCyan, 1.64f, 1.64f, 0.9f, 20);
                    tank.Cylinder(_a.GlowGreenSoft, 1.66f, 1.66f, 0.5f, 20);
                }

                using (tank.At(new Vector3(0f, 2.8f, 0f)))
                {
                    Dome(tank, _a.White, 1.6f, 0.7f, 20, 4);
                    Ring(tank, _a.GlowCyan, 1.62f, 0.05f, 24);
                }

                foreach (float a in new[] { 40f, 140f })
                {
                    using (tank.At(Vector3.zero, new Vector3(0f, a, 0f)))
                    {
                        using (tank.At(new Vector3(2.2f, 0.4f, 0f)))
                        {
                            Pipe(tank, _a.Silver, _a.GlowGreenSoft, 1.6f, 0.12f);
                        }
                    }
                }
            }

            Model(r, "NutrientTank", tank);

            // ---- bio lab (7 x 6 m, 4.6 m): barrel-vault body, glowing seam, door, rooftop pipes and a sample dome
            var lab = new ProcMesh();
            Foundation(lab, 7.8f, 6.8f);
            using (lab.At(new Vector3(0f, 0.22f, 0f)))
            {
                lab.BevelBlock(_a.White, new Vector3(7f, 2.6f, 6f), 0.3f);
                using (lab.At(new Vector3(0f, 2.6f, 0f), new Vector3(0f, 0f, 90f)))
                {
                    using (lab.At(new Vector3(0f, -3.5f, 0f)))
                    {
                        lab.Cylinder(_a.Silver, 2.9f, 2.9f, 7f, 20); // full cylinder; its lower half sits inside the block
                    }
                }

                using (lab.At(new Vector3(0f, 2.6f, 0f)))
                {
                    Seam(lab, _a.GlowGreenSoft, 7.05f, 0.08f, 6.05f);
                }

                using (lab.At(new Vector3(-1.5f, 0f, 2.95f)))
                {
                    GlowDoor(lab, _a.Alloy, _a.GlowGreenSoft, 1.3f, 2.3f);
                }

                using (lab.At(new Vector3(1.6f, 1.5f, 3.0f)))
                {
                    WindowBand(lab, _a.Alloy, _a.GlassLit, 2.6f, 1.0f, 2);
                }

                using (lab.At(new Vector3(0f, 1.5f, -3.0f), new Vector3(0f, 180f, 0f)))
                {
                    WindowBand(lab, _a.Alloy, _a.GlassLit, 4.6f, 1.0f, 4);
                }

                using (lab.At(new Vector3(0f, 5.4f, 0f)))
                {
                    Dome(lab, _a.GlassCyan, 1.0f, 0.7f, 14, 4);
                    Ring(lab, _a.GlowMagenta, 1.02f, 0.05f, 18);
                }

                using (lab.At(new Vector3(-2.2f, 4.9f, 0f), new Vector3(0f, 90f, 0f)))
                {
                    Pipe(lab, _a.Silver, _a.GlowGreenSoft, 4.6f, 0.14f);
                }
            }

            Model(r, "BioLab", lab);

            // ---- atmosphere processor (replaces the windmill): mast + spinning ring fan (dynamic part)
            var mast = new ProcMesh();
            Disc(mast, _a.Alloy, 1.3f, 0.3f, 14);
            using (mast.At(new Vector3(0f, 0.3f, 0f)))
            {
                mast.Cylinder(_a.Silver, 0.5f, 0.3f, 6.0f, 10);
                for (int i = 0; i < 3; i++)
                {
                    using (mast.At(Vector3.zero, new Vector3(0f, i * 120f, 0f)))
                    {
                        using (mast.At(new Vector3(0.9f, 0f, 0f), new Vector3(0f, 0f, 16f)))
                        {
                            mast.Cylinder(_a.Alloy, 0.1f, 0.08f, 2.6f, 6);
                        }
                    }
                }

                using (mast.At(new Vector3(0f, 6.0f, 0f)))
                {
                    mast.Cylinder(_a.Alloy, 0.4f, 0.4f, 0.5f, 10);
                }
            }

            var fan = new ProcMesh();
            fan.Torus(_a.Silver, 1.9f, 0.14f, 28, 8);
            fan.Torus(_a.GlowCyan, 1.9f, 0.05f, 28, 6);
            fan.Sphere(_a.Alloy, 0.35f, 10, 6);
            for (int i = 0; i < 5; i++)
            {
                using (fan.At(Vector3.zero, new Vector3(0f, 0f, i * 72f)))
                {
                    using (fan.At(new Vector3(1.0f, 0f, 0f), new Vector3(0f, 35f, 0f)))
                    {
                        fan.Box(_a.White, new Vector3(1.5f, 0.42f, 0.06f));
                    }
                }
            }

            r.Models["AtmosProcessor"] = SaveParts(r, "AtmosProcessor", Usage.Dynamic, new Part("Mast", mast),
                new Part("Fan", fan) { Position = new Vector3(0f, 6.55f, 0.3f), Euler = Vector3.zero, SpinAxis = Vector3.forward, SpinDegreesPerSecond = 40f });

            // ---- hydro beds (4 x 1.2 m): alloy trough, glow rail, three plant kinds
            for (int v = 0; v < 3; v++)
            {
                var bed = new ProcMesh();
                bed.BevelBlock(_a.Alloy, new Vector3(4f, 0.45f, 1.2f), 0.08f);
                using (bed.At(new Vector3(0f, 0.45f, 0f)))
                {
                    bed.Box(_a.Soil, new Vector3(3.8f, 0.04f, 1.0f));
                    foreach (float z in new[] { -0.6f, 0.6f })
                    {
                        using (bed.At(new Vector3(0f, 0f, z)))
                        {
                            bed.Box(v == 1 ? _a.GlowMagenta : _a.GlowCyan, new Vector3(3.9f, 0.03f, 0.05f));
                        }
                    }

                    for (int i = 0; i < 6; i++)
                    {
                        float x = -1.6f + i * 0.64f;
                        using (bed.At(new Vector3(x, 0f, 0f)))
                        {
                            switch (v)
                            {
                                case 0:
                                    SproutPlant(bed, _a.LeafTeal, 0.55f, random);
                                    break;
                                case 1:
                                    bed.Sphere(_a.LeafPurple, 0.22f, 8, 5);
                                    using (bed.At(new Vector3(0f, 0.22f, 0f)))
                                    {
                                        bed.Sphere(_a.GlowMagenta, 0.06f, 6, 4);
                                    }

                                    break;
                                default:
                                    bed.Crystal(_a.Crystal, 0.12f, 0.5f, 0.02f, 5, i * 0.4f);
                                    break;
                            }
                        }
                    }
                }

                Model(r, "HydroBed_" + v, bed);
            }

            // ---- mist pylon (static): slim post with three nozzle rings
            var mist = new ProcMesh();
            mist.Cylinder(_a.Silver, 0.12f, 0.08f, 2.4f, 8);
            for (int i = 0; i < 3; i++)
            {
                using (mist.At(new Vector3(0f, 1.2f + i * 0.5f, 0f)))
                {
                    Ring(mist, _a.GlowCyan, 0.22f + i * 0.04f, 0.025f, 14);
                }
            }

            Model(r, "MistPylon", mist);

            // ---- field fence (3 m): low alloy posts, floating magenta light rail
            var fence = new ProcMesh();
            foreach (float x in new[] { -1.4f, 1.4f })
            {
                using (fence.At(new Vector3(x, 0f, 0f)))
                {
                    fence.Cylinder(_a.Alloy, 0.07f, 0.05f, 0.7f, 6);
                }
            }

            using (fence.At(new Vector3(0f, 0.55f, 0f)))
            {
                fence.Box(_a.GlowMagenta, new Vector3(2.8f, 0.03f, 0.03f));
            }

            using (fence.At(new Vector3(0f, 0.25f, 0f)))
            {
                fence.Box(_a.Silver, new Vector3(2.8f, 0.03f, 0.03f));
            }

            Model(r, "FieldFence", fence);

            // ---- absorbable farm props: fruit pods, nutrient crates, spore sacks, sample jars
            for (int v = 0; v < 2; v++)
            {
                var pod = new ProcMesh();
                using (pod.At(new Vector3(0f, 0.3f, 0f)))
                {
                    Pod(pod, v == 0 ? _a.Purple : _a.Magenta, 0.34f, 0.3f, 0.34f, 12, 7);
                    for (int i = 0; i < 4; i++)
                    {
                        using (pod.At(Vector3.zero, new Vector3(0f, i * 90f, 0f)))
                        {
                            using (pod.At(new Vector3(0.3f, 0.02f, 0f)))
                            {
                                pod.Sphere(_a.GlowAmber, 0.05f, 6, 4);
                            }
                        }
                    }

                    using (pod.At(new Vector3(0f, 0.28f, 0f)))
                    {
                        pod.Cylinder(_a.LeafTeal, 0.05f, 0.03f, 0.25f, 5);
                    }
                }

                Prop(r, "FruitPod_" + v, pod);
            }

            for (int v = 0; v < 3; v++)
            {
                var crate = new ProcMesh();
                crate.BevelBlock(_a.AlloyLight, new Vector3(0.7f, 0.5f, 0.5f), 0.06f);
                using (crate.At(new Vector3(0f, 0.5f, 0f)))
                {
                    crate.Box(_a.Midnight, new Vector3(0.6f, 0.06f, 0.4f));
                    for (int i = 0; i < 4; i++)
                    {
                        using (crate.At(new Vector3(-0.2f + i * 0.13f, 0.08f, 0f)))
                        {
                            crate.Sphere(v == 0 ? _a.LeafTeal : v == 1 ? _a.Purple : _a.Amber, 0.08f, 6, 4);
                        }
                    }
                }

                using (crate.At(new Vector3(0f, 0.25f, 0.26f)))
                {
                    crate.Box(v == 2 ? _a.GlowAmber : _a.GlowCyan, new Vector3(0.4f, 0.04f, 0.02f));
                }

                Prop(r, "NutrientCrate_" + v, crate);
            }

            var sack = new ProcMesh();
            using (sack.At(new Vector3(0f, 0.4f, 0f)))
            {
                Pod(sack, _a.PurpleDark, 0.5f, 0.4f, 0.42f, 12, 7);
                using (sack.At(new Vector3(0f, 0.2f, 0f)))
                {
                    Ring(sack, _a.GlowNecro, 0.3f, 0.03f, 12);
                }
            }

            Prop(r, "SporeSack", sack);

            var jar = new ProcMesh();
            jar.Cylinder(_a.Alloy, 0.2f, 0.18f, 0.08f, 10);
            using (jar.At(new Vector3(0f, 0.08f, 0f)))
            {
                jar.Cylinder(_a.GlassCyan, 0.17f, 0.17f, 0.4f, 10);
                jar.Cylinder(_a.GlowGreenSoft, 0.12f, 0.12f, 0.3f, 10);
                using (jar.At(new Vector3(0f, 0.4f, 0f)))
                {
                    jar.Cylinder(_a.Silver, 0.19f, 0.16f, 0.08f, 10);
                }
            }

            Prop(r, "SampleJar", jar);

            // ---- alien flora
            Flora(r, random);
        }

        /// <summary>Alien trees (soft scenery, named Tree*): spiral trunk with stacked disc canopy, star-leaf tree,
        /// glowing bulb tree, crystal tree; shrubs and glow tufts (absorbable verge rows); crystal rock clusters.</summary>
        private static void Flora(Result r, CampaignRandom random)
        {
            // spiral tree: twisted trunk (helix tube) + three tilted canopy discs
            var spiral = new ProcMesh();
            spiral.Tube(_a.Trunk, ProcMesh.Helix(0.25f, 0f, 3.2f, 1.6f, 18), 0.16f, 7, true, 0.08f);
            spiral.Cylinder(_a.Trunk, 0.3f, 0.18f, 0.5f, 7);
            for (int i = 0; i < 3; i++)
            {
                float y = 2.1f + i * 0.55f, radius = 1.5f - i * 0.4f;
                using (spiral.At(new Vector3(0f, y, 0f), new Vector3(8f, i * 70f, 6f)))
                {
                    spiral.Cylinder(i == 1 ? _a.LeafPurple : _a.LeafTeal, radius, radius * 0.75f, 0.22f, 10, false);
                }
            }

            using (spiral.At(new Vector3(0f, 3.5f, 0f)))
            {
                spiral.Sphere(_a.GlowGreenSoft, 0.1f, 6, 4);
            }

            Model(r, "TreeSpiral", spiral);

            // star-leaf tree: straight trunk, four star planes (flat crosses) in two tiers
            var star = new ProcMesh();
            star.Cylinder(_a.Trunk, 0.22f, 0.12f, 3.0f, 7);
            for (int tier = 0; tier < 2; tier++)
            {
                using (star.At(new Vector3(0f, 2.0f + tier * 0.9f, 0f), new Vector3(0f, tier * 45f, 0f)))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        using (star.At(Vector3.zero, new Vector3(0f, i * 90f, 0f)))
                        {
                            using (star.At(new Vector3(0.75f - tier * 0.2f, 0f, 0f), new Vector3(0f, 0f, -14f)))
                            {
                                star.Box(tier == 0 ? _a.LeafBlue : _a.LeafTeal, new Vector3(1.4f - tier * 0.4f, 0.08f, 0.5f - tier * 0.1f));
                            }
                        }
                    }
                }
            }

            using (star.At(new Vector3(0f, 3.1f, 0f)))
            {
                star.Sphere(_a.LeafBlue, 0.3f, 8, 5);
            }

            Model(r, "TreeStar", star);

            // bulb tree: trunk + big purple sphere canopy with glowing seed dots
            var bulb = new ProcMesh();
            bulb.Cylinder(_a.Trunk, 0.26f, 0.14f, 2.2f, 7);
            using (bulb.At(new Vector3(0f, 3.0f, 0f)))
            {
                bulb.Sphere(_a.LeafPurple, 1.25f, 14, 9);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 51.4f * Mathf.Deg2Rad, b = (i * 37f) * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                    using (bulb.At(d * 1.22f))
                    {
                        bulb.Sphere(_a.GlowMagenta, 0.09f, 6, 4);
                    }
                }
            }

            Model(r, "TreeBulb", bulb);

            // crystal tree: stump with shard cluster
            var ct = new ProcMesh();
            ct.Cylinder(_a.Trunk, 0.45f, 0.3f, 0.6f, 7);
            using (ct.At(new Vector3(0f, 0.6f, 0f)))
            {
                ct.Crystal(_a.Crystal, 0.45f, 2.4f, 0.1f, 6);
                using (ct.At(new Vector3(0.45f, 0f, 0.1f), new Vector3(0f, 0f, -28f)))
                {
                    ct.Crystal(_a.CrystalPurple, 0.28f, 1.5f, 0.1f, 5, 0.3f);
                }

                using (ct.At(new Vector3(-0.35f, 0f, -0.25f), new Vector3(20f, 0f, 24f)))
                {
                    ct.Crystal(_a.Crystal, 0.24f, 1.2f, 0.1f, 5, 0.8f);
                }
            }

            Model(r, "TreeCrystal", ct);

            // crystal rock clusters (soft: *Rock*), three sizes
            for (int v = 0; v < 3; v++)
            {
                var rock = new ProcMesh();
                float s = 0.8f + v * 0.5f;
                rock.Crystal(_a.Alloy, 0.5f * s, 0.35f * s, 0.05f, 7);
                using (rock.At(new Vector3(0f, 0.1f * s, 0f)))
                {
                    rock.Crystal(v == 1 ? _a.CrystalPurple : _a.Crystal, 0.28f * s, 1.1f * s, 0.05f, 6, 0.2f);
                    using (rock.At(new Vector3(0.32f * s, 0f, 0.1f * s), new Vector3(0f, 0f, -30f)))
                    {
                        rock.Crystal(_a.Crystal, 0.16f * s, 0.7f * s, 0.05f, 5, 0.9f);
                    }

                    using (rock.At(new Vector3(-0.3f * s, 0f, -0.2f * s), new Vector3(25f, 0f, 20f)))
                    {
                        rock.Crystal(v == 2 ? _a.CrystalPurple : _a.Crystal, 0.14f * s, 0.6f * s, 0.05f, 5, 1.5f);
                    }
                }

                Model(r, "CrystalRock_" + v, rock);
            }

            // absorbable verge: neon shrub (2 XP) + glow tufts (1 XP)
            var shrub = new ProcMesh();
            using (shrub.At(new Vector3(0f, 0.28f, 0f)))
            {
                Pod(shrub, _a.LeafTeal, 0.42f, 0.3f, 0.4f, 10, 6);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f * Mathf.Deg2Rad;
                    using (shrub.At(new Vector3(Mathf.Cos(a) * 0.28f, 0.2f, Mathf.Sin(a) * 0.28f)))
                    {
                        shrub.Sphere(_a.GlowCyan, 0.05f, 5, 4);
                    }
                }
            }

            Prop(r, "ShrubNeon", shrub);

            for (int v = 0; v < 3; v++)
            {
                var tuft = new ProcMesh();
                Material leaf = v == 0 ? _a.LeafPurple : v == 1 ? _a.LeafBlue : _a.LeafTeal;
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 72f * Mathf.Deg2Rad;
                    using (tuft.At(new Vector3(Mathf.Cos(a) * 0.1f, 0f, Mathf.Sin(a) * 0.1f), new Vector3(Mathf.Sin(a) * 25f, 0f, Mathf.Cos(a) * 25f)))
                    {
                        tuft.Crystal(leaf, 0.06f, 0.34f, 0.02f, 4, i);
                    }
                }

                using (tuft.At(new Vector3(0f, 0.3f, 0f)))
                {
                    tuft.Sphere(v == 1 ? _a.GlowMagenta : _a.GlowAmber, 0.05f, 5, 4);
                }

                Prop(r, "GlowTuft_" + v, tuft);
            }

            // alien planter (hexagonal, static) with a sprout plant; crystal bed (low ring with shards, static)
            var planter = new ProcMesh();
            HexPrism(planter, _a.Alloy, 0.75f, 0.55f, 0.06f);
            using (planter.At(new Vector3(0f, 0.5f, 0f)))
            {
                HexPrism(planter, _a.GlowCyan, 0.66f, 0.03f);
                HexPrism(planter, _a.Soil, 0.6f, 0.06f);
                using (planter.At(new Vector3(0f, 0.06f, 0f)))
                {
                    SproutPlant(planter, _a.LeafPurple, 1.0f, random);
                    using (planter.At(new Vector3(0.3f, 0f, 0.2f)))
                    {
                        SproutPlant(planter, _a.LeafTeal, 0.7f, random);
                    }
                }
            }

            Model(r, "AlienPlanter", planter);

            var bed = new ProcMesh();
            FlatRing(bed, _a.Silver, 1.3f, 1.1f, 0.2f, 22);
            using (bed.At(new Vector3(0f, 0.16f, 0f)))
            {
                FlatRing(bed, _a.GlowBlue, 1.12f, 1.08f, 0.03f, 22);
                Disc(bed, _a.Soil, 1.1f, 0.12f, 22);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad, rad = 0.45f + (i % 2) * 0.3f;
                    using (bed.At(new Vector3(Mathf.Cos(a) * rad, 0.12f, Mathf.Sin(a) * rad), new Vector3(Mathf.Sin(a) * 12f, 0f, Mathf.Cos(a) * 12f)))
                    {
                        bed.Crystal(i % 2 == 0 ? _a.Crystal : _a.CrystalPurple, 0.12f, 0.5f + (i % 3) * 0.15f, 0.02f, 5, i * 0.5f);
                    }
                }
            }

            Model(r, "CrystalBed", bed);

            // energy hedge (3 m): alloy trough with a teal leaf top and a cyan light edge
            var hedge = new ProcMesh();
            hedge.BevelBlock(_a.Alloy, new Vector3(3f, 0.5f, 0.7f), 0.06f);
            using (hedge.At(new Vector3(0f, 0.5f, 0f)))
            {
                hedge.Box(_a.GlowCyan, new Vector3(2.9f, 0.03f, 0.6f));
                using (hedge.At(new Vector3(0f, 0.3f, 0f)))
                {
                    hedge.BevelBox(_a.LeafTeal, new Vector3(2.8f, 0.6f, 0.55f), 0.18f);
                }
            }

            Model(r, "EnergyHedge", hedge);
        }

        // =================================================================== NEON ORBIT MARKET

        private static void Commercial(Result r, CampaignRandom random)
        {
            Material[] accents = { _a.GlowCyan, _a.GlowMagenta, _a.GlowAmber, _a.GlowBlue, _a.GlowMagenta, _a.GlowCyan };
            for (int v = 0; v < 6; v++)
            {
                r.Shops.Add(Model(r, "Shop_" + v, AlienShop(v, accents[v], random)));
            }

            // ---- Orbit Mall (22 x 12 m, 2 floors, ~9 m): curved main body, glass atrium dome, ring canopy, holo ads
            var mall = new ProcMesh();
            Foundation(mall, 23f, 13f, 0.3f);
            using (mall.At(new Vector3(0f, 0.3f, 0f)))
            {
                mall.BevelBlock(_a.White, new Vector3(22f, 4.0f, 12f), 1.2f);
                using (mall.At(new Vector3(0f, 4.0f, 0f)))
                {
                    Seam(mall, _a.GlowCyan, 22.1f, 0.1f, 12.1f);
                    mall.BevelBlock(_a.Silver, new Vector3(19f, 3.6f, 10f), 1.0f);
                    using (mall.At(new Vector3(0f, 3.6f, 0f)))
                    {
                        Seam(mall, _a.GlowMagenta, 19.1f, 0.1f, 10.1f);
                    }

                    foreach (float side in new[] { 1f, -1f })
                    {
                        using (mall.At(new Vector3(0f, 1.8f, side * 5.0f), new Vector3(0f, side > 0f ? 0f : 180f, 0f)))
                        {
                            WindowBand(mall, _a.Alloy, _a.GlassLit, 15f, 1.6f, 8);
                        }
                    }

                    // atrium dome + ring
                    using (mall.At(new Vector3(0f, 3.6f, 0f)))
                    {
                        Dome(mall, _a.GlassCyan, 4.2f, 2.3f, 24, 6);
                        Ring(mall, _a.GlowCyan, 4.25f, 0.08f, 28);
                        using (mall.At(new Vector3(0f, 1.3f, 0f)))
                        {
                            Ring(mall, _a.GlowMagenta, 3.3f, 0.05f, 28);
                        }

                        RoofTech(mall, 14f, 8f, 2);
                        using (mall.At(new Vector3(-6.5f, 0f, 2.0f)))
                        {
                            RoofTech(mall, 4f, 3f, 1);
                        }
                    }
                }

                // ground floor: continuous glass front, two glow entrances, floating ring canopy
                using (mall.At(new Vector3(0f, 2.0f, 6.05f)))
                {
                    WindowBand(mall, _a.Alloy, _a.GlassLit, 19f, 2.4f, 9, 0.12f);
                }

                foreach (float x in new[] { -5.5f, 5.5f })
                {
                    using (mall.At(new Vector3(x, 0f, 6.1f)))
                    {
                        GlowDoor(mall, _a.Silver, _a.GlowMagenta, 2.2f, 2.8f);
                    }
                }

                using (mall.At(new Vector3(0f, 3.5f, 7.4f)))
                {
                    pmRingCanopy(mall, 20f, 2.6f, _a.Silver, _a.GlowCyan);
                }

                // holo advertisement panels on the upper facade
                foreach (float x in new[] { -7f, 0f, 7f })
                {
                    using (mall.At(new Vector3(x, 6.2f, 5.6f)))
                    {
                        HoloPanel(mall, _a.Alloy, x == 0f ? _a.GlowMagenta : _a.GlowCyan, 3.2f, 1.6f);
                    }
                }
            }

            Model(r, "OrbitMall", mall);

            // ---- Orbit Market Hall (14 x 7 m): columns, lens roof, glow rim, kiosks under it
            var hall = new ProcMesh();
            Foundation(hall, 15f, 8f);
            using (hall.At(new Vector3(0f, 0.22f, 0f)))
            {
                for (int i = 0; i < 4; i++)
                {
                    foreach (float z in new[] { -3f, 3f })
                    {
                        using (hall.At(new Vector3(-6f + i * 4f, 0f, z)))
                        {
                            hall.Cylinder(_a.Silver, 0.22f, 0.18f, 4.0f, 8);
                            using (hall.At(new Vector3(0f, 0.3f, 0f)))
                            {
                                hall.Box(_a.GlowAmber, new Vector3(0.05f, 3.2f, 0.4f));
                            }
                        }
                    }
                }

                using (hall.At(new Vector3(0f, 4.0f, 0f), Vector3.zero, new Vector3(7.6f, 1f, 4.2f)))
                {
                    Dome(hall, _a.White, 1f, 1.1f, 24, 5);
                }

                using (hall.At(new Vector3(0f, 4.0f, 0f), Vector3.zero, new Vector3(7.7f, 1f, 4.3f)))
                {
                    Ring(hall, _a.GlowAmber, 1f, 0.02f, 32);
                }

                using (hall.At(new Vector3(0f, 5.1f, 0f)))
                {
                    Ring(hall, _a.GlowMagenta, 2.0f, 0.05f, 24);
                    Antenna(hall, _a.Silver, _a.GlowMagenta, 1.2f);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (hall.At(new Vector3(-4f + i * 4f, 0f, 0f)))
                    {
                        KioskBody(hall, i == 1 ? _a.GlowMagenta : _a.GlowCyan, i);
                    }
                }
            }

            Model(r, "OrbitMarketHall", hall);

            // ---- holo kiosks (2.4 m), three colourways
            for (int v = 0; v < 3; v++)
            {
                var k = new ProcMesh();
                KioskBody(k, v == 0 ? _a.GlowCyan : v == 1 ? _a.GlowMagenta : _a.GlowAmber, v);
                Model(r, "HoloKiosk_" + v, k);
            }

            // ---- absorbable commerce props: vending pod, cargo pod, delivery drone, hover cart, energy cell crate
            var vend = new ProcMesh();
            vend.BevelBlock(_a.Alloy, new Vector3(0.9f, 1.9f, 0.7f), 0.12f);
            using (vend.At(new Vector3(0f, 1.1f, 0.36f)))
            {
                vend.Box(_a.GlassLit, new Vector3(0.7f, 1.2f, 0.04f));
                using (vend.At(new Vector3(0f, 0.75f, 0f)))
                {
                    vend.Box(_a.GlowMagenta, new Vector3(0.7f, 0.12f, 0.03f));
                }
            }

            Prop(r, "VendingPod", vend);

            var cargo = new ProcMesh();
            using (cargo.At(new Vector3(0f, 0.4f, 0f)))
            {
                cargo.BevelBox(_a.AlloyLight, new Vector3(1.1f, 0.8f, 0.8f), 0.18f);
                cargo.Box(_a.GlowAmber, new Vector3(1.12f, 0.05f, 0.05f));
                cargo.Box(_a.GlowAmber, new Vector3(0.05f, 0.05f, 0.82f));
            }

            Prop(r, "CargoPod", cargo);

            var dd = new ProcMesh();
            using (dd.At(new Vector3(0f, 0.35f, 0f)))
            {
                dd.BevelBox(_a.White, new Vector3(0.5f, 0.3f, 0.5f), 0.08f);
                for (int i = 0; i < 4; i++)
                {
                    float a = (45f + i * 90f) * Mathf.Deg2Rad;
                    using (dd.At(new Vector3(Mathf.Cos(a) * 0.45f, 0.1f, Mathf.Sin(a) * 0.45f)))
                    {
                        Ring(dd, _a.Alloy, 0.18f, 0.03f, 12);
                        Disc(dd, _a.GlowCyan, 0.14f, 0.02f, 10);
                    }
                }

                using (dd.At(new Vector3(0f, -0.3f, 0f)))
                {
                    dd.Box(_a.Amber, new Vector3(0.36f, 0.3f, 0.36f));
                }
            }

            Prop(r, "DeliveryDrone", dd);

            var cart = new ProcMesh();
            using (cart.At(new Vector3(0f, 0.45f, 0f)))
            {
                cart.BevelBox(_a.Silver, new Vector3(0.6f, 0.5f, 0.9f), 0.06f);
                using (cart.At(new Vector3(0f, -0.3f, 0f)))
                {
                    Disc(cart, _a.Alloy, 0.28f, 0.08f, 10);
                    cart.Cylinder(_a.GlowCyan, 0.22f, 0.22f, 0.02f, 10);
                }

                using (cart.At(new Vector3(0f, 0.5f, -0.45f)))
                {
                    cart.Cylinder(_a.Alloy, 0.03f, 0.03f, 0.5f, 5);
                }
            }

            Prop(r, "HoverCart", cart);
        }

        /// <summary>Half-ring canopy (the +Z half of a flat annulus) hanging off a facade: used by the mall entrance.</summary>
        private static void pmRingCanopy(ProcMesh pm, float width, float depth, Material body, Material glow)
        {
            pm.BevelBox(body, new Vector3(width, 0.25f, depth), 0.1f);
            using (pm.At(new Vector3(0f, -0.14f, 0f)))
            {
                pm.Box(glow, new Vector3(width - 0.6f, 0.02f, 0.12f));
            }

            using (pm.At(new Vector3(0f, 0.125f, depth * 0.5f - 0.1f)))
            {
                pm.Box(glow, new Vector3(width, 0.08f, 0.08f));
            }
        }

        /// <summary>Kiosk body: hexagonal counter, glass dome, floating sign panel.</summary>
        private static void KioskBody(ProcMesh pm, Material glow, int v)
        {
            HexPrism(pm, _a.Alloy, 1.1f, 0.9f, 0.05f);
            using (pm.At(new Vector3(0f, 0.9f, 0f)))
            {
                HexPrism(pm, glow, 1.0f, 0.03f);
                HexPrism(pm, _a.Silver, 0.95f, 0.1f);
                using (pm.At(new Vector3(0f, 0.1f, 0f)))
                {
                    Dome(pm, _a.GlassCyan, 0.85f, 0.9f, 14, 4);
                }

                using (pm.At(new Vector3(0f, 1.45f, 0f)))
                {
                    pm.Cylinder(_a.Silver, 0.06f, 0.05f, 0.5f, 6);
                    using (pm.At(new Vector3(0f, 0.75f, 0f)))
                    {
                        HoloPanel(pm, _a.Alloy, glow, 1.2f, 0.5f);
                    }
                }
            }

            using (pm.At(new Vector3(0f, 0.6f, 1.0f)))
            {
                pm.Box(v % 2 == 0 ? _a.GlassLit : _a.GlassMagenta, new Vector3(0.9f, 0.4f, 0.04f));
            }
        }

        /// <summary>One alien shop (6 x 5 m, 4.5-5.5 m): glass front, glow door, holo sign, roof icon per variant.</summary>
        private static ProcMesh AlienShop(int v, Material accent, CampaignRandom random)
        {
            var pm = new ProcMesh();
            Material shell = v % 2 == 0 ? _a.White : _a.Silver;
            Foundation(pm, 6.8f, 5.8f);
            using (pm.At(new Vector3(0f, 0.22f, 0f)))
            {
                pm.BevelBlock(shell, new Vector3(6f, 3.6f, 5f), 0.55f);
                using (pm.At(new Vector3(0.6f, 1.6f, 2.5f)))
                {
                    WindowBand(pm, _a.Alloy, _a.GlassLit, 3.4f, 1.8f, 3, 0.12f);
                }

                using (pm.At(new Vector3(-2.0f, 0f, 2.46f)))
                {
                    GlowDoor(pm, _a.Alloy, accent, 1.1f, 2.3f);
                }

                using (pm.At(new Vector3(0f, 3.6f, 0f)))
                {
                    Seam(pm, accent, 6.05f, 0.08f, 5.05f);
                    pm.Extrude(_a.AlloyLight, ProcMesh.RoundedRect(4.6f, 3.6f, 0.6f, 3), 0.05f); // dark roof panel: reads from the top-down camera
                }

                // floating sign over the door
                using (pm.At(new Vector3(0f, 3.0f, 2.9f)))
                {
                    HoloPanel(pm, _a.Alloy, accent, 3.0f, 0.6f);
                }

                // roof icon per variant
                using (pm.At(new Vector3(0f, 3.6f, 0f)))
                {
                    switch (v)
                    {
                        case 0: // tech store: hexagon chip
                            pm.Cylinder(_a.Alloy, 0.5f, 0.4f, 0.4f, 8);
                            using (pm.At(new Vector3(0f, 0.9f, 0f), new Vector3(90f, 0f, 0f)))
                            {
                                pm.NGon(accent, 0.75f, 0.14f, 6, 0f, 30f);
                                pm.NGon(_a.Midnight, 0.45f, 0.16f, 6, 0f, 30f);
                            }

                            break;
                        case 1: // food: floating ring platter with a glowing dome
                            using (pm.At(new Vector3(0f, 0.7f, 0f)))
                            {
                                Ring(pm, _a.Silver, 0.8f, 0.1f, 20);
                                Dome(pm, accent, 0.55f, 0.45f, 14, 4);
                            }

                            break;
                        case 2: // UFO parts: small saucer
                            using (pm.At(new Vector3(0f, 0.8f, 0f)))
                            {
                                Pod(pm, _a.Silver, 1.0f, 0.22f, 1.0f, 16, 6);
                                Dome(pm, _a.GlassCyan, 0.4f, 0.3f, 12, 3);
                                using (pm.At(new Vector3(0f, -0.12f, 0f)))
                                {
                                    Ring(pm, accent, 0.9f, 0.04f, 20);
                                }
                            }

                            break;
                        case 3: // robot shop: robot head
                            using (pm.At(new Vector3(0f, 0.6f, 0f)))
                            {
                                pm.BevelBox(_a.Silver, new Vector3(1.1f, 0.9f, 0.9f), 0.2f);
                                using (pm.At(new Vector3(0f, 0.1f, 0.46f)))
                                {
                                    pm.Box(accent, new Vector3(0.7f, 0.18f, 0.04f));
                                }

                                using (pm.At(new Vector3(0f, 0.45f, 0f)))
                                {
                                    Antenna(pm, _a.Alloy, accent, 0.5f);
                                }
                            }

                            break;
                        case 4: // energy cells: three capsules
                            for (int i = 0; i < 3; i++)
                            {
                                using (pm.At(new Vector3(-0.5f + i * 0.5f, 0f, 0f)))
                                {
                                    Capsule(pm, i == 1 ? accent : _a.Silver, 0.2f, 1.3f, 10, 3);
                                }
                            }

                            break;
                        default: // hologram cinema: tilted glowing lens
                            using (pm.At(new Vector3(0f, 0.9f, 0f), new Vector3(60f, 0f, 0f)))
                            {
                                Ring(pm, _a.Silver, 0.85f, 0.08f, 22);
                                Disc(pm, accent, 0.75f, 0.06f, 22);
                            }

                            break;
                    }

                    using (pm.At(new Vector3(-2.2f, 0f, -1.6f)))
                    {
                        RoofTech(pm, 2f, 1.5f, v);
                    }
                }
            }

            return pm;
        }

        // =================================================================== ALIEN SIGNAL NEXUS PLAZA

        private static void Plaza(Result r, CampaignRandom random)
        {
            // ---- orbit rings round the signal tower: two tilted counter-rotating rings (dynamic parts)
            var hub = new ProcMesh();
            hub.Cylinder(_a.Alloy, 0.01f, 0.01f, 0.02f, 3); // near-empty root so the prefab has a body
            var ringA = new ProcMesh();
            ringA.Torus(_a.Silver, 7.0f, 0.18f, 48, 8);
            ringA.Torus(_a.GlowCyan, 7.0f, 0.07f, 48, 6);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                using (ringA.At(new Vector3(Mathf.Cos(a) * 7f, 0f, Mathf.Sin(a) * 7f)))
                {
                    ringA.Sphere(_a.GlowWhite, 0.3f, 8, 6);
                }
            }

            var ringB = new ProcMesh();
            ringB.Torus(_a.Alloy, 5.4f, 0.14f, 40, 8);
            ringB.Torus(_a.GlowMagenta, 5.4f, 0.06f, 40, 6);
            r.Models["NexusRings"] = SaveParts(r, "NexusRings", Usage.Dynamic, new Part("Hub", hub),
                new Part("RingA", ringA) { Position = new Vector3(0f, 6.8f, 0f), Euler = new Vector3(12f, 0f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 9f },
                new Part("RingB", ringB) { Position = new Vector3(0f, 9.4f, 0f), Euler = new Vector3(-18f, 0f, 8f), SpinAxis = Vector3.up, SpinDegreesPerSecond = -14f });

            // ---- hologram crown (dynamic): spinning planet with a ring, placed above the tower
            var holoBase = new ProcMesh();
            holoBase.Cylinder(_a.GlowCyan, 0.25f, 0.05f, 0.6f, 10);
            var holo = new ProcMesh();
            holo.Sphere(_a.GlowCyan, 0.9f, 14, 9);
            using (holo.At(Vector3.zero, new Vector3(0f, 0f, 25f)))
            {
                Ring(holo, _a.GlowMagenta, 1.5f, 0.06f, 28);
            }

            for (int i = 0; i < 3; i++)
            {
                using (holo.At(Vector3.zero, new Vector3(0f, i * 120f, 0f)))
                {
                    using (holo.At(new Vector3(1.5f, 0f, 0f)))
                    {
                        holo.Sphere(_a.GlowWhite, 0.14f, 6, 4);
                    }
                }
            }

            r.Models["NexusHologram"] = SaveParts(r, "NexusHologram", Usage.Dynamic, new Part("Base", holoBase),
                new Part("Planet", holo) { Position = new Vector3(0f, 1.6f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 20f });

            // ---- holo pillar (5 m): base, glass column, floating panel + crown ring
            for (int v = 0; v < 2; v++)
            {
                var p = new ProcMesh();
                Material glow = v == 0 ? _a.GlowCyan : _a.GlowMagenta;
                HexPrism(p, _a.Alloy, 0.7f, 0.5f, 0.05f);
                using (p.At(new Vector3(0f, 0.5f, 0f)))
                {
                    HexPrism(p, glow, 0.6f, 0.03f);
                    p.Cylinder(_a.GlassCyan, 0.3f, 0.26f, 3.2f, 10);
                    using (p.At(new Vector3(0f, 0.6f, 0f)))
                    {
                        p.Box(glow, new Vector3(0.06f, 2.4f, 0.62f));
                    }

                    using (p.At(new Vector3(0f, 3.4f, 0f)))
                    {
                        Ring(p, glow, 0.5f, 0.05f, 16);
                        using (p.At(new Vector3(0f, 0.9f, 0f)))
                        {
                            HoloPanel(p, _a.Alloy, glow, 1.6f, 1.0f);
                        }
                    }
                }

                Model(r, "HoloPillar_" + v, p);
            }

            // ---- info pylon (2.8 m): slim post with a glowing display
            var info = new ProcMesh();
            Disc(info, _a.Alloy, 0.3f, 0.1f, 10);
            info.Cylinder(_a.Silver, 0.08f, 0.06f, 2.2f, 6);
            using (info.At(new Vector3(0f, 2.3f, 0f)))
            {
                HoloPanel(info, _a.Alloy, _a.GlowBlue, 0.7f, 0.9f);
            }

            Model(r, "InfoPylon", info);

            // ---- tech bench (absorbable): curved floating seat with a glow underside
            var bench = new ProcMesh();
            for (int i = -2; i <= 2; i++)
            {
                float a = i * 14f * Mathf.Deg2Rad;
                using (bench.At(new Vector3(Mathf.Sin(a) * 2.6f, 0.5f, -Mathf.Cos(a) * 2.6f + 2.6f), new Vector3(0f, -i * 14f, 0f)))
                {
                    bench.BevelBox(_a.Silver, new Vector3(0.62f, 0.1f, 0.5f), 0.04f);
                    using (bench.At(new Vector3(0f, -0.07f, 0f)))
                    {
                        bench.Box(_a.GlowCyan, new Vector3(0.5f, 0.02f, 0.3f));
                    }

                    using (bench.At(new Vector3(0f, 0.25f, -0.24f), new Vector3(-12f, 0f, 0f)))
                    {
                        bench.BevelBox(_a.Silver, new Vector3(0.62f, 0.45f, 0.06f), 0.03f);
                    }
                }
            }

            using (bench.At(new Vector3(0f, 0.22f, 0f)))
            {
                bench.Cylinder(_a.Alloy, 0.35f, 0.25f, 0.25f, 10);
            }

            Prop(r, "TechBench", bench);

            // ---- data terminal (absorbable, 1.5 m): angled console with a glowing screen
            var term = new ProcMesh();
            term.BevelBlock(_a.Alloy, new Vector3(0.7f, 1.0f, 0.5f), 0.08f);
            using (term.At(new Vector3(0f, 1.0f, 0f), new Vector3(-30f, 0f, 0f)))
            {
                term.BevelBlock(_a.Silver, new Vector3(0.8f, 0.5f, 0.1f), 0.03f);
                using (term.At(new Vector3(0f, 0.25f, 0.06f)))
                {
                    term.Box(_a.GlowCyan, new Vector3(0.64f, 0.36f, 0.02f));
                }
            }

            Prop(r, "DataTerminal", term);

            // ---- hover drone (dynamic, floats): disc body with a spinning rotor ring; placed with a y offset
            var droneBody = new ProcMesh();
            Pod(droneBody, _a.Silver, 0.5f, 0.16f, 0.5f, 14, 6);
            using (droneBody.At(new Vector3(0f, 0.1f, 0f)))
            {
                Dome(droneBody, _a.GlassCyan, 0.22f, 0.14f, 10, 3);
            }

            using (droneBody.At(new Vector3(0f, -0.12f, 0f)))
            {
                droneBody.Sphere(_a.GlowMagenta, 0.08f, 6, 4);
            }

            var rotor = new ProcMesh();
            rotor.Torus(_a.Alloy, 0.7f, 0.04f, 20, 6);
            rotor.Torus(_a.GlowCyan, 0.7f, 0.015f, 20, 5);
            for (int i = 0; i < 3; i++)
            {
                using (rotor.At(Vector3.zero, new Vector3(0f, i * 120f, 0f)))
                {
                    using (rotor.At(new Vector3(0.35f, 0f, 0f)))
                    {
                        rotor.Box(_a.Alloy, new Vector3(0.7f, 0.02f, 0.08f));
                    }
                }
            }

            r.Models["HoverDrone"] = SaveParts(r, "HoverDrone", Usage.Dynamic, new Part("Body", droneBody),
                new Part("Rotor", rotor) { Position = new Vector3(0f, 0.02f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 90f });

            // ---- holo advertisement on a mast (4.5 m): two colourways + one hijacked by the Necro signal
            for (int v = 0; v < 3; v++)
            {
                var ad = new ProcMesh();
                Disc(ad, _a.Alloy, 0.35f, 0.12f, 10);
                ad.Cylinder(_a.Silver, 0.1f, 0.08f, 3.2f, 8);
                using (ad.At(new Vector3(0f, 3.0f, 0.1f)))
                {
                    HoloPanel(ad, _a.Alloy, v == 2 ? _a.GlowNecro : v == 0 ? _a.GlowCyan : _a.GlowAmber, 2.2f, 1.3f);
                    if (v == 2)
                    {
                        // glitch bars on the hijacked board
                        using (ad.At(new Vector3(0.3f, 0.2f, 0.09f)))
                        {
                            ad.Box(_a.Midnight, new Vector3(1.2f, 0.12f, 0.02f));
                        }

                        using (ad.At(new Vector3(-0.4f, -0.4f, 0.09f)))
                        {
                            ad.Box(_a.GlowMagenta, new Vector3(0.8f, 0.08f, 0.02f));
                        }
                    }
                }

                Model(r, v == 2 ? "HoloAd_Hijacked" : "HoloAd_" + v, ad);
            }
        }

        // =================================================================== CELESTIAL BIO-PARK

        private static void Park(Result r, CampaignRandom random)
        {
            // ---- energy fountain (6 m): basin ring, three tiers, glowing water column, floating ring
            var f = new ProcMesh();
            FlatRing(f, _a.Silver, 3.0f, 2.6f, 0.5f, 28);
            Disc(f, _a.Alloy, 2.6f, 0.2f, 28);
            using (f.At(new Vector3(0f, 0.2f, 0f)))
            {
                Disc(f, _a.Water, 2.55f, 0.18f, 28);
                FlatRing(f, _a.GlowCyan, 2.62f, 2.58f, 0.52f, 28);
                f.Cylinder(_a.Silver, 0.7f, 0.5f, 1.4f, 14);
                using (f.At(new Vector3(0f, 1.4f, 0f)))
                {
                    Dome(f, _a.Silver, 1.3f, 0.3f, 18, 3);
                    using (f.At(new Vector3(0f, 0.3f, 0f)))
                    {
                        Disc(f, _a.Water, 1.2f, 0.08f, 18);
                        f.Cylinder(_a.GlowCyan, 0.25f, 0.15f, 2.2f, 10);
                        using (f.At(new Vector3(0f, 1.2f, 0f)))
                        {
                            Ring(f, _a.GlowMagenta, 0.8f, 0.05f, 20);
                        }

                        using (f.At(new Vector3(0f, 2.2f, 0f)))
                        {
                            f.Sphere(_a.GlowWhite, 0.32f, 10, 7);
                        }
                    }
                }
            }

            Model(r, "EnergyFountain", f);

            // ---- tech statue (5 m): stepped pedestal + chrome abstract alien figure + glow halo
            var st = new ProcMesh();
            HexPrism(st, _a.Alloy, 1.8f, 0.5f, 0.1f);
            using (st.At(new Vector3(0f, 0.5f, 0f)))
            {
                HexPrism(st, _a.GlowBlue, 1.5f, 0.03f);
                HexPrism(st, _a.Silver, 1.3f, 0.5f, 0.1f);
                using (st.At(new Vector3(0f, 0.5f, 0f)))
                {
                    st.Cylinder(_a.Bronze, 0.35f, 0.25f, 1.6f, 8);
                    using (st.At(new Vector3(0f, 1.5f, 0f)))
                    {
                        Pod(st, _a.Bronze, 0.75f, 0.55f, 0.6f, 14, 8); // torso
                        using (st.At(new Vector3(0f, 0.85f, 0f)))
                        {
                            Pod(st, _a.Bronze, 0.42f, 0.55f, 0.4f, 12, 8); // big alien head
                            using (st.At(new Vector3(0f, 0.08f, 0.36f)))
                            {
                                st.Box(_a.GlowCyan, new Vector3(0.5f, 0.12f, 0.04f));
                            }

                            using (st.At(new Vector3(0f, 0.9f, 0f), new Vector3(90f, 0f, 0f)))
                            {
                                Ring(st, _a.GlowCyan, 0.7f, 0.04f, 24);
                            }
                        }

                        foreach (float x in new[] { -0.8f, 0.8f })
                        {
                            using (st.At(new Vector3(x, 0.3f, 0.1f), new Vector3(-40f, 0f, x < 0f ? 35f : -35f)))
                            {
                                st.Cylinder(_a.Bronze, 0.12f, 0.08f, 1.2f, 6);
                            }
                        }
                    }
                }
            }

            Model(r, "TechStatue", st);

            // ---- observation deck (replaces the gazebo): round platform on columns, ring roof, glow rail
            var deck = new ProcMesh();
            Disc(deck, _a.Alloy, 3.2f, 0.3f, 24);
            using (deck.At(new Vector3(0f, 0.3f, 0f)))
            {
                FlatRing(deck, _a.GlowCyan, 3.1f, 2.95f, 0.03f, 24);
                Disc(deck, _a.Silver, 2.9f, 0.08f, 24);
                for (int i = 0; i < 6; i++)
                {
                    float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                    using (deck.At(new Vector3(Mathf.Cos(a) * 2.6f, 0f, Mathf.Sin(a) * 2.6f)))
                    {
                        deck.Cylinder(_a.Silver, 0.12f, 0.1f, 3.2f, 8);
                    }
                }

                using (deck.At(new Vector3(0f, 1.0f, 0f)))
                {
                    Ring(deck, _a.GlassCyan, 2.75f, 0.035f, 30);
                    Ring(deck, _a.GlowCyan, 2.75f, 0.02f, 30);
                }

                using (deck.At(new Vector3(0f, 3.2f, 0f)))
                {
                    FlatRing(deck, _a.White, 3.4f, 1.6f, 0.25f, 24);
                    using (deck.At(new Vector3(0f, -0.04f, 0f)))
                    {
                        FlatRing(deck, _a.GlowMagenta, 3.3f, 3.2f, 0.04f, 24);
                    }

                    using (deck.At(new Vector3(0f, 0.25f, 0f)))
                    {
                        Dome(deck, _a.GlassCyan, 1.6f, 0.8f, 18, 4);
                    }
                }
            }

            Model(r, "ObservationDeck", deck);

            // ---- park gate: two pylons and a floating glow arch
            var gate = new ProcMesh();
            foreach (float x in new[] { -2.6f, 2.6f })
            {
                using (gate.At(new Vector3(x, 0f, 0f)))
                {
                    HexPrism(gate, _a.Alloy, 0.5f, 0.4f, 0.05f);
                    gate.Cylinder(_a.Silver, 0.3f, 0.2f, 3.6f, 8);
                    using (gate.At(new Vector3(0f, 3.7f, 0f)))
                    {
                        gate.Sphere(_a.GlowCyan, 0.25f, 8, 6);
                    }
                }
            }

            using (gate.At(new Vector3(0f, 4.4f, 0f), new Vector3(0f, 0f, 0f)))
            {
                gate.Arch(_a.Silver, 2.3f, 2.6f, 0.3f, 12);
                gate.Arch(_a.GlowMagenta, 2.6f, 2.68f, 0.14f, 12);
            }

            Model(r, "ParkGate", gate);

            // ---- orb park lamp (2.2 m, soft: name StreetLamp*)
            var lamp = new ProcMesh();
            Disc(lamp, _a.Alloy, 0.22f, 0.08f, 8);
            lamp.Cylinder(_a.Silver, 0.07f, 0.05f, 1.9f, 6);
            using (lamp.At(new Vector3(0f, 2.05f, 0f)))
            {
                lamp.Sphere(_a.GlowWhite, 0.22f, 10, 7);
                Ring(lamp, _a.Alloy, 0.24f, 0.02f, 12);
            }

            Model(r, "StreetLampOrb", lamp);

            // ---- absorbable park props: crystal shard, light orb, hover bike, picnic pod
            var shard = new ProcMesh();
            shard.Crystal(_a.Crystal, 0.16f, 0.7f, 0.02f, 6);
            using (shard.At(new Vector3(0.18f, 0f, 0.08f), new Vector3(0f, 0f, -28f)))
            {
                shard.Crystal(_a.CrystalPurple, 0.1f, 0.42f, 0.02f, 5, 0.4f);
            }

            Prop(r, "CrystalShard", shard);

            var orb = new ProcMesh();
            Disc(orb, _a.Alloy, 0.16f, 0.06f, 8);
            using (orb.At(new Vector3(0f, 0.26f, 0f)))
            {
                orb.Sphere(_a.GlowAmber, 0.2f, 10, 7);
            }

            Prop(r, "LightOrb", orb);

            var bike = new ProcMesh();
            using (bike.At(new Vector3(0f, 0.45f, 0f)))
            {
                bike.BevelBox(_a.Blue, new Vector3(1.6f, 0.3f, 0.36f), 0.1f);
                using (bike.At(new Vector3(-0.2f, 0.2f, 0f)))
                {
                    bike.BevelBox(_a.Midnight, new Vector3(0.6f, 0.12f, 0.3f), 0.04f);
                }

                using (bike.At(new Vector3(0.6f, 0.3f, 0f), new Vector3(0f, 0f, -20f)))
                {
                    bike.Cylinder(_a.Silver, 0.04f, 0.04f, 0.5f, 6);
                }

                foreach (float x in new[] { -0.6f, 0.6f })
                {
                    using (bike.At(new Vector3(x, -0.28f, 0f)))
                    {
                        Disc(bike, _a.Alloy, 0.22f, 0.12f, 10);
                        bike.Cylinder(_a.GlowCyan, 0.16f, 0.16f, 0.02f, 10);
                    }
                }
            }

            Prop(r, "HoverBike", bike);

            var picnic = new ProcMesh();
            using (picnic.At(new Vector3(0f, 0.55f, 0f)))
            {
                Disc(picnic, _a.Silver, 0.7f, 0.08f, 14);
                using (picnic.At(new Vector3(0f, -0.3f, 0f)))
                {
                    picnic.Cylinder(_a.Alloy, 0.12f, 0.1f, 0.3f, 8);
                    using (picnic.At(new Vector3(0f, -0.25f, 0f)))
                    {
                        Disc(picnic, _a.Alloy, 0.4f, 0.1f, 12);
                        picnic.Cylinder(_a.GlowCyan, 0.3f, 0.3f, 0.02f, 12);
                    }
                }

                using (picnic.At(new Vector3(0f, 0.08f, 0f)))
                {
                    Ring(picnic, _a.GlowAmber, 0.62f, 0.02f, 16);
                }
            }

            Prop(r, "PicnicPod", picnic);

            // ---- maintenance bot (absorbable): boxy body on tracks-like pads, antenna
            var mb = new ProcMesh();
            using (mb.At(new Vector3(0f, 0.3f, 0f)))
            {
                mb.BevelBox(_a.Amber, new Vector3(0.7f, 0.5f, 0.6f), 0.08f);
                foreach (float z in new[] { -0.36f, 0.36f })
                {
                    using (mb.At(new Vector3(0f, -0.2f, z)))
                    {
                        mb.BevelBox(_a.Alloy, new Vector3(0.8f, 0.2f, 0.14f), 0.04f);
                    }
                }

                using (mb.At(new Vector3(0f, 0.1f, 0.31f)))
                {
                    mb.Box(_a.GlowCyan, new Vector3(0.4f, 0.1f, 0.03f));
                }

                using (mb.At(new Vector3(0.2f, 0.25f, 0f)))
                {
                    Antenna(mb, _a.Silver, _a.GlowRed, 0.45f, 0.02f);
                }
            }

            Prop(r, "MaintenanceBot", mb);
        }

        // =================================================================== GALAXY FUN PARK

        private static void FunPark(Result r, CampaignRandom random)
        {
            // ---- gravity wheel (~8.5 m): A-frame pylons + hub (static), spinning ring with six pods (dynamic part)
            var frame = new ProcMesh();
            Disc(frame, _a.Alloy, 2.6f, 0.3f, 20);
            foreach (float z in new[] { -1.1f, 1.1f })
            {
                foreach (float x in new[] { -1.6f, 1.6f })
                {
                    using (frame.At(new Vector3(x, 0.3f, z), new Vector3(0f, 0f, x < 0f ? -18f : 18f)))
                    {
                        frame.Cylinder(_a.Silver, 0.22f, 0.14f, 4.9f, 8);
                    }
                }

                using (frame.At(new Vector3(0f, 4.9f, z)))
                {
                    frame.Sphere(_a.Alloy, 0.45f, 10, 7);
                }
            }

            using (frame.At(new Vector3(0f, 4.9f, 0f), new Vector3(90f, 0f, 0f)))
            {
                frame.Cylinder(_a.Alloy, 0.3f, 0.3f, 2.6f, 10);
            }

            var wheel = new ProcMesh();
            wheel.Torus(_a.Silver, 3.4f, 0.16f, 40, 8);
            wheel.Torus(_a.GlowMagenta, 3.4f, 0.06f, 40, 6);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f;
                using (wheel.At(Vector3.zero, new Vector3(0f, 0f, a)))
                {
                    using (wheel.At(new Vector3(1.7f, 0f, 0f)))
                    {
                        wheel.Box(_a.Silver, new Vector3(3.4f, 0.12f, 0.12f));
                    }

                    using (wheel.At(new Vector3(3.4f, 0f, 0f), new Vector3(0f, 0f, -a)))
                    {
                        Pod(wheel, i % 2 == 0 ? _a.GlassCyan : _a.GlassMagenta, 0.55f, 0.45f, 0.5f, 10, 6);
                        Ring(wheel, i % 2 == 0 ? _a.GlowCyan : _a.GlowMagenta, 0.5f, 0.04f, 14);
                    }
                }
            }

            r.Models["GravityWheel"] = SaveParts(r, "GravityWheel", Usage.Dynamic, new Part("Frame", frame),
                new Part("Wheel", wheel) { Position = new Vector3(0f, 4.9f, 0f), SpinAxis = Vector3.forward, SpinDegreesPerSecond = 12f });

            // ---- holo playground: platform, floating glow steps, tube slide, ring crown
            var play = new ProcMesh();
            HexPrism(play, _a.Alloy, 2.6f, 0.4f, 0.1f);
            using (play.At(new Vector3(0f, 0.4f, 0f)))
            {
                HexPrism(play, _a.GlowBlue, 2.4f, 0.03f);
                for (int i = 0; i < 4; i++)
                {
                    using (play.At(new Vector3(-1.6f + i * 0.5f, 0.3f + i * 0.45f, 1.2f - i * 0.3f)))
                    {
                        play.BevelBox(_a.Silver, new Vector3(0.9f, 0.1f, 0.8f), 0.04f);
                        using (play.At(new Vector3(0f, -0.07f, 0f)))
                        {
                            play.Box(i % 2 == 0 ? _a.GlowCyan : _a.GlowMagenta, new Vector3(0.7f, 0.02f, 0.6f));
                        }
                    }
                }

                using (play.At(new Vector3(0.4f, 2.1f, 0f)))
                {
                    HexPrism(play, _a.Silver, 1.3f, 0.2f, 0.05f);
                    using (play.At(new Vector3(0f, 0.2f, 0f)))
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * 60f * Mathf.Deg2Rad;
                            using (play.At(new Vector3(Mathf.Cos(a) * 1.15f, 0f, Mathf.Sin(a) * 1.15f)))
                            {
                                play.Cylinder(_a.Alloy, 0.05f, 0.04f, 0.9f, 5);
                            }
                        }

                        using (play.At(new Vector3(0f, 0.9f, 0f)))
                        {
                            Ring(play, _a.GlowAmber, 1.15f, 0.04f, 20);
                            Dome(play, _a.GlassCyan, 1.2f, 0.9f, 16, 4);
                        }
                    }
                }

                // tube slide from the upper deck to the ground on the right
                Vector3[] slide = ProcMesh.Bezier(new Vector3(1.6f, 2.3f, 0f), new Vector3(3.2f, 2.3f, 0.4f), new Vector3(3.6f, 0.6f, 1.2f), new Vector3(3.9f, 0.3f, 2.6f), 14);
                play.Tube(_a.Magenta, slide, 0.42f, 10, true);
                play.Tube(_a.GlowMagenta, slide, 0.44f, 10, false, -1f);
            }

            Model(r, "HoloPlayground", play);

            // ---- anti-grav swing: arch frame, two floating seats on glow lines
            var swing = new ProcMesh();
            using (swing.At(new Vector3(0f, 0f, 0f)))
            {
                swing.Arch(_a.Silver, 2.6f, 2.9f, 0.3f, 14, 0.8f);
                using (swing.At(new Vector3(0f, 0.3f, 0f)))
                {
                    swing.Arch(_a.GlowCyan, 2.9f, 2.98f, 0.12f, 14, 0.5f);
                }
            }

            foreach (float x in new[] { -1.1f, 1.1f })
            {
                using (swing.At(new Vector3(x, 1.1f, 0f)))
                {
                    swing.BevelBox(_a.Magenta, new Vector3(0.7f, 0.1f, 0.45f), 0.04f);
                    using (swing.At(new Vector3(0f, 1.0f, 0f)))
                    {
                        swing.Box(_a.GlowCyan, new Vector3(0.03f, 2.0f, 0.03f));
                    }

                    using (swing.At(new Vector3(0f, -0.06f, 0f)))
                    {
                        swing.Box(_a.GlowCyan, new Vector3(0.5f, 0.02f, 0.3f));
                    }
                }
            }

            Model(r, "AntiGravSwing", swing);

            // ---- planet model: pedestal + sphere + spinning ring (dynamic)
            var ped = new ProcMesh();
            HexPrism(ped, _a.Alloy, 1.2f, 0.5f, 0.08f);
            using (ped.At(new Vector3(0f, 0.5f, 0f)))
            {
                HexPrism(ped, _a.GlowBlue, 1.05f, 0.03f);
                ped.Cylinder(_a.Silver, 0.35f, 0.2f, 1.0f, 10);
                using (ped.At(new Vector3(0f, 2.3f, 0f)))
                {
                    ped.Sphere(_a.Purple, 1.1f, 16, 10);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad, b = (i * 50f - 40f) * Mathf.Deg2Rad;
                        Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                        using (ped.At(d * 1.06f))
                        {
                            ped.Sphere(_a.GlowAmber, 0.18f, 6, 4);
                        }
                    }
                }
            }

            var planetRing = new ProcMesh();
            planetRing.Torus(_a.Silver, 1.7f, 0.08f, 32, 6);
            planetRing.Torus(_a.GlowCyan, 1.7f, 0.03f, 32, 5);
            r.Models["PlanetModel"] = SaveParts(r, "PlanetModel", Usage.Dynamic, new Part("Pedestal", ped),
                new Part("Ring", planetRing) { Position = new Vector3(0f, 2.8f, 0f), Euler = new Vector3(22f, 0f, 0f), SpinAxis = Vector3.up, SpinDegreesPerSecond = 25f });

            // ---- energy jump pad (1.8 m): disc with concentric glow rings
            var pad = new ProcMesh();
            Disc(pad, _a.Alloy, 0.9f, 0.12f, 20);
            using (pad.At(new Vector3(0f, 0.12f, 0f)))
            {
                FlatRing(pad, _a.GlowMagenta, 0.85f, 0.75f, 0.03f, 20);
                FlatRing(pad, _a.GlowCyan, 0.5f, 0.42f, 0.03f, 20);
                Disc(pad, _a.GlowWhite, 0.15f, 0.04f, 10);
            }

            Model(r, "JumpPad", pad);

            // ---- alien food kiosk (3.6 m): dome kiosk with a floating sign and a giant glowing cone on top
            var food = new ProcMesh();
            HexPrism(food, _a.Alloy, 1.6f, 0.8f, 0.06f);
            using (food.At(new Vector3(0f, 0.8f, 0f)))
            {
                HexPrism(food, _a.GlowAmber, 1.5f, 0.03f);
                Dome(food, _a.Magenta, 1.5f, 1.5f, 18, 5);
                using (food.At(new Vector3(0f, 0.3f, 1.42f)))
                {
                    food.Box(_a.GlassLit, new Vector3(1.4f, 0.6f, 0.08f));
                }

                using (food.At(new Vector3(0f, 1.5f, 0f)))
                {
                    food.Cylinder(_a.Amber, 0.0f, 0.4f, 1.0f, 12);
                    using (food.At(new Vector3(0f, 1.0f, 0f)))
                    {
                        food.Sphere(_a.GlowMagenta, 0.42f, 12, 8);
                        using (food.At(new Vector3(0f, 0.3f, 0f)))
                        {
                            food.Sphere(_a.GlowCyan, 0.3f, 10, 7);
                        }
                    }
                }
            }

            using (food.At(new Vector3(0f, 2.9f, 1.3f)))
            {
                HoloPanel(food, _a.Alloy, _a.GlowAmber, 1.4f, 0.5f);
            }

            Model(r, "FoodKiosk", food);

            // ---- fun gate: floating ring portal on two pylons
            var fg = new ProcMesh();
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                using (fg.At(new Vector3(x, 0f, 0f)))
                {
                    fg.Cylinder(_a.Alloy, 0.35f, 0.2f, 1.0f, 8);
                    using (fg.At(new Vector3(0f, 1.0f, 0f)))
                    {
                        fg.Cylinder(_a.Silver, 0.14f, 0.1f, 2.4f, 8);
                    }
                }
            }

            using (fg.At(new Vector3(0f, 3.6f, 0f), new Vector3(90f, 0f, 0f)))
            {
                fg.Torus(_a.Silver, 2.3f, 0.12f, 32, 8);
                fg.Torus(_a.GlowMagenta, 2.3f, 0.05f, 32, 6);
                fg.Torus(_a.GlowCyan, 1.9f, 0.03f, 32, 5);
            }

            Model(r, "FunGate", fg);

            // ---- light fence (3 m, low): posts + two glow rails (pastel colours)
            var lf = new ProcMesh();
            foreach (float x in new[] { -1.4f, 0f, 1.4f })
            {
                using (lf.At(new Vector3(x, 0f, 0f)))
                {
                    lf.Cylinder(_a.Silver, 0.06f, 0.05f, 0.8f, 6);
                    using (lf.At(new Vector3(0f, 0.8f, 0f)))
                    {
                        lf.Sphere(_a.GlowAmber, 0.07f, 6, 4);
                    }
                }
            }

            using (lf.At(new Vector3(0f, 0.6f, 0f)))
            {
                lf.Box(_a.GlowMagenta, new Vector3(2.9f, 0.03f, 0.03f));
            }

            using (lf.At(new Vector3(0f, 0.32f, 0f)))
            {
                lf.Box(_a.GlowCyan, new Vector3(2.9f, 0.03f, 0.03f));
            }

            Model(r, "LightFence", lf);

            // ---- absorbable fun props: glow ball, gift capsules, toy bot, balloon orbs, hover riders
            var ball = new ProcMesh();
            using (ball.At(new Vector3(0f, 0.3f, 0f)))
            {
                ball.Sphere(_a.Magenta, 0.3f, 12, 8);
                Ring(ball, _a.GlowCyan, 0.3f, 0.03f, 16);
            }

            Prop(r, "GlowBall", ball);

            for (int v = 0; v < 2; v++)
            {
                var gift = new ProcMesh();
                Capsule(gift, v == 0 ? _a.Blue : _a.Amber, 0.22f, 0.7f, 10, 3);
                using (gift.At(new Vector3(0f, 0.35f, 0f)))
                {
                    Ring(gift, v == 0 ? _a.GlowAmber : _a.GlowMagenta, 0.23f, 0.03f, 12);
                }

                using (gift.At(new Vector3(0f, 0.72f, 0f)))
                {
                    gift.Sphere(_a.GlowWhite, 0.06f, 6, 4);
                }

                Prop(r, "GiftCapsule_" + v, gift);
            }

            var toy = new ProcMesh();
            using (toy.At(new Vector3(0f, 0.3f, 0f)))
            {
                toy.BevelBox(_a.Blue, new Vector3(0.4f, 0.5f, 0.3f), 0.08f);
                using (toy.At(new Vector3(0f, 0.45f, 0f)))
                {
                    toy.Sphere(_a.Silver, 0.2f, 10, 7);
                    using (toy.At(new Vector3(0f, 0f, 0.17f)))
                    {
                        toy.Box(_a.GlowMagenta, new Vector3(0.22f, 0.06f, 0.04f));
                    }
                }

                foreach (float x in new[] { -0.28f, 0.28f })
                {
                    using (toy.At(new Vector3(x, 0f, 0f)))
                    {
                        toy.Sphere(_a.Amber, 0.1f, 6, 5);
                    }
                }
            }

            Prop(r, "ToyBot", toy);

            var balloons = new ProcMesh();
            balloons.Cylinder(_a.Silver, 0.02f, 0.02f, 1.4f, 4);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                Material m = i % 3 == 0 ? _a.GlowMagenta : i % 3 == 1 ? _a.GlowCyan : _a.GlowAmber;
                using (balloons.At(new Vector3(Mathf.Cos(a) * 0.22f, 1.5f + (i % 2) * 0.25f, Mathf.Sin(a) * 0.22f)))
                {
                    balloons.Sphere(m, 0.17f, 8, 6);
                }
            }

            Prop(r, "BalloonOrbs", balloons);

            for (int v = 0; v < 2; v++)
            {
                var rider = new ProcMesh();
                Disc(rider, _a.Alloy, 0.3f, 0.08f, 10);
                rider.Cylinder(_a.GlowCyan, 0.24f, 0.24f, 0.02f, 10);
                using (rider.At(new Vector3(0f, 0.55f, 0f)))
                {
                    Pod(rider, v == 0 ? _a.Amber : _a.Magenta, 0.42f, 0.22f, 0.3f, 10, 6);
                    using (rider.At(new Vector3(0.36f, 0.14f, 0f)))
                    {
                        rider.Sphere(_a.Silver, 0.16f, 8, 6);
                    }

                    using (rider.At(new Vector3(-0.1f, 0.16f, 0f), new Vector3(0f, 0f, 20f)))
                    {
                        rider.Cylinder(_a.Alloy, 0.03f, 0.03f, 0.3f, 5);
                    }
                }

                Prop(r, "HoverRider_" + v, rider);
            }
        }
    }
}
