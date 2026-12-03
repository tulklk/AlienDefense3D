using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using static AlienDefense.EditorTools.Campaign.CampaignAssets;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Infrastructure of the alien metropolis: hover vehicles (traffic + parked), street furniture, the
    /// monorail train, skyline towers, shared tech props and the Necro invasion storytelling props.</summary>
    public static partial class AlienKit
    {
        // =================================================================== ALIEN TRANSPORTATION SYSTEM

        private static void Transport(Result r, CampaignRandom random)
        {
            // traffic (forward +Z, dynamic, never absorbable)
            r.Vehicles.Add(Save(r, "HoverCar_0", Usage.Dynamic, HoverCar(_a.Blue, _a.GlowCyan, false)));
            r.Vehicles.Add(Save(r, "HoverCar_1", Usage.Dynamic, HoverCar(_a.Silver, _a.GlowBlue, false)));
            r.Vehicles.Add(Save(r, "TaxiPod", Usage.Dynamic, HoverCar(_a.Amber, _a.GlowMagenta, true)));
            r.Vehicles.Add(Save(r, "HoverVan", Usage.Dynamic, HoverVan()));
            r.Vehicles.Add(Save(r, "HoverBus", Usage.Dynamic, HoverBus()));
            r.Vehicles.Add(Save(r, "HoverCar_2", Usage.Dynamic, HoverCar(_a.Purple, _a.GlowAmber, false)));
            r.Vehicles.Add(Save(r, "EnergyHauler", Usage.Dynamic, EnergyHauler()));

            // parked variants (absorbable, forward +Z like the traffic cars; CarPark turns them into the bays)
            r.Props["ParkedHover_0"] = Save(r, "ParkedHover_0", Usage.Absorbable, HoverCar(_a.Magenta, _a.GlowCyan, false));
            r.Props["ParkedHover_1"] = Save(r, "ParkedHover_1", Usage.Absorbable, HoverCar(_a.White, _a.GlowAmber, false));

            // ---- monorail train (dynamic, forward +Z, 9 m): three segments on a magnetic rail skid
            var train = new ProcMesh();
            for (int seg = 0; seg < 3; seg++)
            {
                using (train.At(new Vector3(0f, 0f, -3f + seg * 3f)))
                {
                    using (train.At(new Vector3(0f, 0.9f, 0f)))
                    {
                        train.BevelBox(_a.White, new Vector3(1.9f, 1.5f, 2.8f), 0.4f);
                        foreach (float x in new[] { -0.96f, 0.96f })
                        {
                            using (train.At(new Vector3(x, 0.2f, 0f), new Vector3(0f, x < 0f ? -90f : 90f, 0f)))
                            {
                                WindowBand(train, _a.Alloy, _a.GlassLit, 2.0f, 0.5f, 3, 0.06f);
                            }
                        }

                        using (train.At(new Vector3(0f, -0.6f, 0f)))
                        {
                            train.Box(_a.GlowCyan, new Vector3(1.6f, 0.03f, 2.6f));
                        }

                        using (train.At(new Vector3(0f, 0.76f, 0f)))
                        {
                            train.Box(_a.GlowMagenta, new Vector3(0.06f, 0.02f, 2.4f));
                        }
                    }

                    using (train.At(new Vector3(0f, 0.1f, 0f)))
                    {
                        train.Box(_a.Alloy, new Vector3(0.9f, 0.3f, 2.6f));
                    }
                }
            }

            // nose + tail lights
            using (train.At(new Vector3(0f, 0.9f, 4.4f)))
            {
                Pod(train, _a.GlassCyan, 0.9f, 0.7f, 0.5f, 12, 6);
                using (train.At(new Vector3(0f, -0.3f, 0.3f)))
                {
                    train.Box(_a.GlowWhite, new Vector3(1.2f, 0.1f, 0.06f));
                }
            }

            using (train.At(new Vector3(0f, 0.6f, -4.42f)))
            {
                train.Box(_a.GlowRed, new Vector3(1.2f, 0.1f, 0.06f));
            }

            r.Models["MonoTrain"] = Save(r, "MonoTrain", Usage.Dynamic, train);

            // ---- monorail station: elevated platform + canopy (static, 10 x 4 m, deck at 8 m)
            var station = new ProcMesh();
            foreach (float x in new[] { -3.5f, 3.5f })
            {
                using (station.At(new Vector3(x, 0f, 1.6f)))
                {
                    station.Cylinder(_a.Alloy, 0.5f, 0.35f, 8f, 10);
                    using (station.At(new Vector3(0f, 0.5f, 0f)))
                    {
                        station.Box(_a.GlowCyan, new Vector3(0.06f, 7.0f, 0.72f));
                    }
                }
            }

            using (station.At(new Vector3(0f, 8f, 1.8f)))
            {
                station.BevelBox(_a.Silver, new Vector3(10f, 0.4f, 3.2f), 0.1f);
                using (station.At(new Vector3(0f, 0.2f, -1.6f)))
                {
                    station.Box(_a.GlowAmber, new Vector3(10f, 0.04f, 0.12f));
                }

                foreach (float x in new[] { -4.2f, 0f, 4.2f })
                {
                    using (station.At(new Vector3(x, 0.2f, 1.3f)))
                    {
                        station.Cylinder(_a.Silver, 0.12f, 0.1f, 3.0f, 8);
                    }
                }

                using (station.At(new Vector3(0f, 3.2f, 0.3f), new Vector3(0f, 0f, 90f)))
                {
                    using (station.At(new Vector3(0f, -5.2f, 0f)))
                    {
                        station.Cylinder(_a.White, 2.2f, 2.2f, 10.4f, 14, true, false, false); // vault canopy (its lower half is hidden by the deck)
                    }
                }

                using (station.At(new Vector3(0f, 1.6f, 1.2f)))
                {
                    HoloPanel(station, _a.Alloy, _a.GlowCyan, 2.4f, 0.8f);
                }
            }

            Model(r, "MonoStation", station);

            // ---- hover stop (bus stop): two posts, floating canopy, holo timetable, glow bench
            var stop = new ProcMesh();
            foreach (float x in new[] { -1.6f, 1.6f })
            {
                using (stop.At(new Vector3(x, 0f, -0.8f)))
                {
                    stop.Cylinder(_a.Silver, 0.1f, 0.08f, 2.8f, 8);
                }
            }

            using (stop.At(new Vector3(0f, 2.9f, -0.3f)))
            {
                stop.BevelBox(_a.White, new Vector3(4.2f, 0.2f, 1.9f), 0.08f);
                using (stop.At(new Vector3(0f, -0.11f, 0f)))
                {
                    stop.Box(_a.GlowCyan, new Vector3(3.6f, 0.02f, 1.2f));
                }

                using (stop.At(new Vector3(0f, 0.1f, 0.95f)))
                {
                    stop.Box(_a.GlowAmber, new Vector3(4.2f, 0.08f, 0.06f));
                }
            }

            using (stop.At(new Vector3(1.0f, 1.5f, -0.78f)))
            {
                HoloPanel(stop, _a.Alloy, _a.GlowBlue, 1.0f, 1.2f);
            }

            using (stop.At(new Vector3(-0.7f, 0.5f, -0.5f)))
            {
                stop.BevelBox(_a.Silver, new Vector3(2.0f, 0.1f, 0.5f), 0.04f);
                using (stop.At(new Vector3(0f, -0.07f, 0f)))
                {
                    stop.Box(_a.GlowCyan, new Vector3(1.8f, 0.02f, 0.3f));
                }
            }

            Model(r, "HoverStop", stop);

            // ---- alien street lamp (soft: StreetLamp*): curved post, floating glow ring head
            var lamp = new ProcMesh();
            Disc(lamp, _a.Alloy, 0.25f, 0.1f, 8);
            lamp.Tube(_a.Silver, ProcMesh.Bezier(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 3.4f, 0f), new Vector3(0f, 4.6f, 0.4f), new Vector3(0f, 4.9f, 1.4f), 8), 0.07f, 6, true, 0.05f);
            using (lamp.At(new Vector3(0f, 4.85f, 1.5f)))
            {
                Ring(lamp, _a.Silver, 0.36f, 0.05f, 16);
                Disc(lamp, _a.GlowWhite, 0.3f, 0.06f, 16);
                using (lamp.At(new Vector3(0f, 0.08f, 0f)))
                {
                    Dome(lamp, _a.Alloy, 0.33f, 0.16f, 12, 3);
                }
            }

            using (lamp.At(new Vector3(0f, 2.2f, 0.06f)))
            {
                lamp.Box(_a.GlowCyan, new Vector3(0.03f, 1.6f, 0.03f));
            }

            Model(r, "StreetLampAlien", lamp);

            // ---- alien traffic signal (soft: TrafficLight*): post with a floating three-orb bar
            var sig = new ProcMesh();
            Disc(sig, _a.Alloy, 0.25f, 0.1f, 8);
            sig.Cylinder(_a.Silver, 0.09f, 0.07f, 3.4f, 8);
            using (sig.At(new Vector3(0f, 3.4f, 0f)))
            {
                sig.BevelBox(_a.Alloy, new Vector3(0.4f, 1.3f, 0.3f), 0.06f);
                for (int i = 0; i < 3; i++)
                {
                    using (sig.At(new Vector3(0f, -0.4f + i * 0.4f, 0.17f)))
                    {
                        sig.Sphere(i == 0 ? _a.GlowRed : i == 1 ? _a.GlowAmber : _a.GlowCyan, 0.12f, 8, 6);
                    }
                }
            }

            Model(r, "TrafficLightAlien", sig);

            // ---- charging dock (static, 2 m): post with a glowing coil ring and a hover pad
            var dock = new ProcMesh();
            Disc(dock, _a.Pad, 1.3f, 0.06f, 16);
            using (dock.At(new Vector3(0f, 0.06f, 0f)))
            {
                FlatRing(dock, _a.GlowCyan, 1.25f, 1.15f, 0.02f, 16);
            }

            using (dock.At(new Vector3(0f, 0f, -1.1f)))
            {
                dock.BevelBlock(_a.Alloy, new Vector3(0.6f, 1.8f, 0.4f), 0.06f);
                using (dock.At(new Vector3(0f, 1.2f, 0.22f)))
                {
                    dock.Box(_a.GlowAmber, new Vector3(0.4f, 0.5f, 0.03f));
                }

                using (dock.At(new Vector3(0f, 1.9f, 0f)))
                {
                    Ring(dock, _a.GlowCyan, 0.3f, 0.04f, 14);
                }
            }

            Model(r, "ChargingDock", dock);

            // ---- hover vehicle dock (static): two glow pads side by side with a sign
            var vdock = new ProcMesh();
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                using (vdock.At(new Vector3(x, 0f, 0f)))
                {
                    Disc(vdock, _a.Pad, 1.4f, 0.05f, 16);
                    using (vdock.At(new Vector3(0f, 0.05f, 0f)))
                    {
                        FlatRing(vdock, _a.GlowBlue, 1.35f, 1.25f, 0.02f, 16);
                    }
                }
            }

            using (vdock.At(new Vector3(0f, 0f, -1.8f)))
            {
                vdock.Cylinder(_a.Silver, 0.08f, 0.06f, 2.4f, 6);
                using (vdock.At(new Vector3(0f, 2.5f, 0f)))
                {
                    HoloPanel(vdock, _a.Alloy, _a.GlowBlue, 1.2f, 0.5f);
                }
            }

            Model(r, "HoverDock", vdock);
        }

        /// <summary>Hover car (4.2 m, forward +Z): lens body, canopy, light bars, two thruster pads.</summary>
        private static ProcMesh HoverCar(Material paint, Material glow, bool taxi)
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.62f, 0f)))
            {
                using (pm.At(Vector3.zero, Vector3.zero, new Vector3(1.0f, 0.42f, 2.1f)))
                {
                    pm.Sphere(paint, 1f, 16, 8);
                }

                using (pm.At(new Vector3(0f, 0.3f, -0.1f), Vector3.zero, new Vector3(0.72f, 0.42f, 1.15f)))
                {
                    pm.Sphere(_a.GlassCyan, 1f, 14, 7);
                }

                using (pm.At(new Vector3(0f, -0.05f, 2.0f)))
                {
                    pm.Box(_a.GlowWhite, new Vector3(0.9f, 0.08f, 0.1f));
                }

                using (pm.At(new Vector3(0f, -0.05f, -2.0f)))
                {
                    pm.Box(_a.GlowRed, new Vector3(0.9f, 0.08f, 0.1f));
                }

                foreach (float x in new[] { -1.0f, 1.0f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        pm.Box(glow, new Vector3(0.04f, 0.03f, 2.6f));
                    }
                }

                if (taxi)
                {
                    using (pm.At(new Vector3(0f, 0.72f, -0.1f)))
                    {
                        pm.BevelBox(_a.White, new Vector3(0.7f, 0.2f, 0.4f), 0.05f);
                        using (pm.At(new Vector3(0f, 0.12f, 0f)))
                        {
                            pm.Box(_a.GlowMagenta, new Vector3(0.5f, 0.04f, 0.3f));
                        }
                    }
                }

                foreach (float z in new[] { -1.2f, 1.2f })
                {
                    using (pm.At(new Vector3(0f, -0.5f, z)))
                    {
                        pm.Cylinder(_a.Alloy, 0.6f, 0.5f, 0.2f, 14);
                        pm.Cylinder(glow, 0.44f, 0.44f, 0.04f, 14);
                    }
                }
            }

            return pm;
        }

        /// <summary>Hover van (5 m): box cabin with a lens nose, cargo pod, thruster pads.</summary>
        private static ProcMesh HoverVan()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.75f, 0f)))
            {
                pm.BevelBox(_a.Silver, new Vector3(2.0f, 1.5f, 4.6f), 0.35f);
                using (pm.At(new Vector3(0f, 0.3f, 1.9f), Vector3.zero, new Vector3(0.9f, 0.5f, 0.7f)))
                {
                    pm.Sphere(_a.GlassCyan, 1f, 12, 6);
                }

                foreach (float x in new[] { -1.0f, 1.0f })
                {
                    using (pm.At(new Vector3(x, 0.2f, -0.6f), new Vector3(0f, x < 0f ? -90f : 90f, 0f)))
                    {
                        pm.Box(_a.Purple, new Vector3(2.6f, 0.6f, 0.04f));
                        pm.Box(_a.GlowMagenta, new Vector3(2.6f, 0.04f, 0.05f));
                    }
                }

                using (pm.At(new Vector3(0f, -0.1f, 2.3f)))
                {
                    pm.Box(_a.GlowWhite, new Vector3(1.4f, 0.08f, 0.08f));
                }

                using (pm.At(new Vector3(0f, -0.1f, -2.3f)))
                {
                    pm.Box(_a.GlowRed, new Vector3(1.4f, 0.08f, 0.08f));
                }

                foreach (float z in new[] { -1.4f, 1.4f })
                {
                    using (pm.At(new Vector3(0f, -0.65f, z)))
                    {
                        pm.Cylinder(_a.Alloy, 0.7f, 0.6f, 0.2f, 14);
                        pm.Cylinder(_a.GlowCyan, 0.5f, 0.5f, 0.04f, 14);
                    }
                }
            }

            return pm;
        }

        /// <summary>Hover bus (8 m): long capsule cabin with window strips and three thruster pads.</summary>
        private static ProcMesh HoverBus()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.75f, 0f)))
            {
                using (pm.At(new Vector3(0f, 1.1f, -4f), new Vector3(90f, 0f, 0f)))
                {
                    Capsule(pm, _a.White, 1.1f, 8f, 16, 4);
                }

                foreach (float x in new[] { -1.08f, 1.08f })
                {
                    using (pm.At(new Vector3(x, 1.25f, 0f), new Vector3(0f, x < 0f ? -90f : 90f, 0f)))
                    {
                        pm.Box(_a.GlassLit, new Vector3(6.0f, 0.5f, 0.06f));
                    }

                    using (pm.At(new Vector3(x, 0.55f, 0f), new Vector3(0f, x < 0f ? -90f : 90f, 0f)))
                    {
                        pm.Box(_a.GlowCyan, new Vector3(6.4f, 0.05f, 0.05f));
                    }
                }

                using (pm.At(new Vector3(0f, 1.1f, 3.4f)))
                {
                    pm.Box(_a.GlassCyan, new Vector3(1.6f, 0.8f, 0.3f));
                }

                using (pm.At(new Vector3(0f, 0.3f, 3.95f)))
                {
                    pm.Box(_a.GlowWhite, new Vector3(1.4f, 0.1f, 0.1f));
                }

                using (pm.At(new Vector3(0f, 0.3f, -3.95f)))
                {
                    pm.Box(_a.GlowRed, new Vector3(1.4f, 0.1f, 0.1f));
                }

                foreach (float z in new[] { -2.6f, 0f, 2.6f })
                {
                    using (pm.At(new Vector3(0f, -0.65f, z)))
                    {
                        pm.Cylinder(_a.Alloy, 0.75f, 0.65f, 0.2f, 14);
                        pm.Cylinder(_a.GlowBlue, 0.55f, 0.55f, 0.04f, 14);
                    }
                }
            }

            return pm;
        }

        /// <summary>Energy transport: flat hover sled carrying three glowing cells.</summary>
        private static ProcMesh EnergyHauler()
        {
            var pm = new ProcMesh();
            using (pm.At(new Vector3(0f, 0.55f, 0f)))
            {
                pm.BevelBox(_a.Alloy, new Vector3(2.0f, 0.5f, 4.8f), 0.15f);
                using (pm.At(new Vector3(0f, 0.3f, 1.7f)))
                {
                    pm.BevelBox(_a.Silver, new Vector3(1.6f, 0.9f, 1.2f), 0.2f);
                    using (pm.At(new Vector3(0f, 0.2f, 0.6f)))
                    {
                        pm.Box(_a.GlassCyan, new Vector3(1.2f, 0.4f, 0.06f));
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(new Vector3(0f, 0.25f, -1.8f + i * 1.2f)))
                    {
                        Capsule(pm, _a.Silver, 0.42f, 1.1f, 12, 3);
                        using (pm.At(new Vector3(0f, 0.55f, 0f)))
                        {
                            Ring(pm, _a.GlowAmber, 0.44f, 0.05f, 14);
                        }
                    }
                }

                foreach (float z in new[] { -1.6f, 1.6f })
                {
                    using (pm.At(new Vector3(0f, -0.45f, z)))
                    {
                        pm.Cylinder(_a.Alloy, 0.7f, 0.6f, 0.2f, 14);
                        pm.Cylinder(_a.GlowAmber, 0.5f, 0.5f, 0.04f, 14);
                    }
                }
            }

            return pm;
        }

        // =================================================================== SKYLINE

        /// <summary>Six skyline towers (18-30 m) for the map edges: ring tower, capsule tower, dome tower, spire, twin
        /// towers with a skybridge, stepped tower. Window strips are single lit boxes per floor (cheap).</summary>
        private static void Skyline(Result r, CampaignRandom random)
        {
            r.Skyline.Add(Model(r, "Tower_Ring", RingTower()));
            r.Skyline.Add(Model(r, "Tower_Capsule", CapsuleTower()));
            r.Skyline.Add(Model(r, "Tower_Dome", DomeTower()));
            r.Skyline.Add(Model(r, "Tower_Spire", SpireTower()));
            r.Skyline.Add(Model(r, "Tower_Twin", TwinTower()));
            r.Skyline.Add(Model(r, "Tower_Step", StepTower()));

            // big floating billboard for the skyline (14 x 6 m panel on two masts)
            var bb = new ProcMesh();
            foreach (float x in new[] { -5f, 5f })
            {
                using (bb.At(new Vector3(x, 0f, 0f)))
                {
                    bb.Cylinder(_a.Alloy, 0.4f, 0.25f, 9f, 8);
                }
            }

            using (bb.At(new Vector3(0f, 11.5f, 0.2f)))
            {
                HoloPanel(bb, _a.Alloy, _a.GlowMagenta, 14f, 5.5f);
                using (bb.At(new Vector3(-3f, 1.0f, 0.1f)))
                {
                    bb.Box(_a.GlowCyan, new Vector3(5f, 1.2f, 0.03f));
                }
            }

            Model(r, "SkyBillboard", bb);
        }

        private static void WindowFloors(ProcMesh pm, float halfW, float halfD, float y0, float floorH, int floors, float band = 0.5f, int skip = 0)
        {
            for (int f = 0; f < floors; f++)
            {
                float y = y0 + f * floorH + floorH * 0.5f;
                Material glass = (f + skip) % 3 == 0 ? _a.GlassWarm : _a.GlassLit;
                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    pm.Box(glass, new Vector3(halfW * 2f + 0.06f, band, halfD * 2f - 0.6f));
                    pm.Box(glass, new Vector3(halfW * 2f - 0.6f, band, halfD * 2f + 0.06f));
                }
            }
        }

        private static ProcMesh RingTower()
        {
            var pm = new ProcMesh();
            Foundation(pm, 12f, 12f, 0.4f);
            using (pm.At(new Vector3(0f, 0.4f, 0f)))
            {
                pm.Cylinder(_a.Silver, 4.2f, 3.6f, 24f, 18);
                for (int f = 0; f < 7; f++)
                {
                    float y = 2.2f + f * 3.2f, radius = Mathf.Lerp(4.2f, 3.6f, y / 24f);
                    using (pm.At(new Vector3(0f, y, 0f)))
                    {
                        pm.Cylinder(_a.Midnight, radius + 0.05f, radius + 0.03f, 1.1f, 18);
                        pm.Cylinder(f % 2 == 0 ? _a.GlassLit : _a.GlassWarm, radius + 0.08f, radius + 0.06f, 0.5f, 18);
                    }
                }

                foreach (float y in new[] { 8f, 16f, 24.3f })
                {
                    using (pm.At(new Vector3(0f, y, 0f)))
                    {
                        float radius = Mathf.Lerp(4.2f, 3.6f, y / 24f) + 0.9f;
                        pm.Torus(_a.Alloy, radius, 0.3f, 28, 8);
                        pm.Torus(_a.GlowCyan, radius, 0.1f, 28, 6);
                    }
                }

                using (pm.At(new Vector3(0f, 24f, 0f)))
                {
                    Dome(pm, _a.White, 3.6f, 1.6f, 18, 4);
                    using (pm.At(new Vector3(0f, 1.6f, 0f)))
                    {
                        Antenna(pm, _a.Silver, _a.GlowMagenta, 4f, 0.12f);
                    }
                }
            }

            return pm;
        }

        private static ProcMesh CapsuleTower()
        {
            var pm = new ProcMesh();
            Foundation(pm, 11f, 11f, 0.4f);
            using (pm.At(new Vector3(0f, 0.4f, 0f)))
            {
                pm.Cylinder(_a.Alloy, 4.4f, 4.0f, 2.5f, 16);
                using (pm.At(new Vector3(0f, 2.5f, 0f)))
                {
                    Capsule(pm, _a.White, 3.8f, 26f, 18, 5);
                    for (int f = 0; f < 6; f++)
                    {
                        using (pm.At(new Vector3(0f, 4.5f + f * 3.4f, 0f)))
                        {
                            pm.Cylinder(_a.Midnight, 3.85f, 3.85f, 1.2f, 18);
                            for (int i = 0; i < 9; i++)
                            {
                                using (pm.At(Vector3.zero, new Vector3(0f, i * 40f + f * 10f, 0f)))
                                {
                                    using (pm.At(new Vector3(0f, 0.6f, 3.84f)))
                                    {
                                        pm.Box((i + f) % 3 == 0 ? _a.GlassWarm : _a.GlassLit, new Vector3(1.9f, 0.8f, 0.08f));
                                    }
                                }
                            }
                        }
                    }

                    using (pm.At(new Vector3(0f, 13f, 0f)))
                    {
                        Ring(pm, _a.GlowMagenta, 3.9f, 0.1f, 28);
                    }

                    using (pm.At(new Vector3(0f, 26.2f, 0f)))
                    {
                        Antenna(pm, _a.Silver, _a.GlowCyan, 3f, 0.1f);
                    }
                }
            }

            return pm;
        }

        private static ProcMesh DomeTower()
        {
            var pm = new ProcMesh();
            Foundation(pm, 13f, 13f, 0.4f);
            using (pm.At(new Vector3(0f, 0.4f, 0f)))
            {
                pm.NGon(_a.Silver, 6.0f, 18f, 8, 0.9f, 22.5f);
                WindowFloors(pm, 4.4f, 4.4f, 1.5f, 3.0f, 5, 0.55f, 1);
                for (int f = 1; f < 6; f++)
                {
                    using (pm.At(new Vector3(0f, f * 3.0f + 1.2f, 0f)))
                    {
                        pm.NGon(_a.GlowBlue, 5.6f - f * 0.15f, 0.06f, 8, 0f, 22.5f);
                    }
                }

                using (pm.At(new Vector3(0f, 18f, 0f)))
                {
                    pm.NGon(_a.Alloy, 5.2f, 0.6f, 8, 0.1f, 22.5f);
                    using (pm.At(new Vector3(0f, 0.6f, 0f)))
                    {
                        Dome(pm, _a.GlassPurple, 4.8f, 4.2f, 24, 7);
                        Ring(pm, _a.GlowMagenta, 4.85f, 0.1f, 28);
                        using (pm.At(new Vector3(0f, 2.3f, 0f)))
                        {
                            Ring(pm, _a.GlowCyan, 3.6f, 0.06f, 28);
                        }

                        using (pm.At(new Vector3(0f, 4.2f, 0f)))
                        {
                            Antenna(pm, _a.Silver, _a.GlowRed, 2.6f, 0.1f);
                        }
                    }
                }
            }

            return pm;
        }

        private static ProcMesh SpireTower()
        {
            var pm = new ProcMesh();
            Foundation(pm, 11f, 11f, 0.4f);
            using (pm.At(new Vector3(0f, 0.4f, 0f)))
            {
                pm.NGon(_a.Alloy, 5.0f, 6f, 6, 0.6f, 30f);
                using (pm.At(new Vector3(0f, 6f, 0f)))
                {
                    pm.NGon(_a.White, 4.2f, 14f, 6, 2.0f, 30f);
                    for (int f = 0; f < 4; f++)
                    {
                        using (pm.At(new Vector3(0f, 1.5f + f * 3.2f, 0f)))
                        {
                            pm.NGon(_a.Midnight, 4.25f - f * 0.5f, 1.0f, 6, 0f, 30f);
                            pm.NGon(f % 2 == 0 ? _a.GlassLit : _a.GlassWarm, 4.28f - f * 0.5f, 0.45f, 6, 0f, 30f);
                        }
                    }

                    using (pm.At(new Vector3(0f, 14f, 0f)))
                    {
                        pm.NGon(_a.Silver, 2.2f, 1.0f, 6, 0.2f, 30f);
                        using (pm.At(new Vector3(0f, 1.0f, 0f)))
                        {
                            pm.Cylinder(_a.Silver, 1.4f, 0.15f, 8f, 8);
                            foreach (float y in new[] { 1.5f, 3.5f, 5.5f })
                            {
                                using (pm.At(new Vector3(0f, y, 0f)))
                                {
                                    Ring(pm, _a.GlowCyan, Mathf.Lerp(1.4f, 0.15f, y / 8f) + 0.25f, 0.06f, 16);
                                }
                            }

                            using (pm.At(new Vector3(0f, 8.1f, 0f)))
                            {
                                pm.Sphere(_a.GlowMagenta, 0.5f, 10, 7);
                            }
                        }
                    }
                }

                // three radar dishes on the plinth corners
                for (int i = 0; i < 3; i++)
                {
                    using (pm.At(Vector3.zero, new Vector3(0f, i * 120f + 60f, 0f)))
                    {
                        using (pm.At(new Vector3(3.6f, 6f, 0f)))
                        {
                            pm.Cylinder(_a.Alloy, 0.3f, 0.2f, 1.5f, 8);
                            using (pm.At(new Vector3(0f, 1.5f, 0f), new Vector3(0f, 0f, -45f)))
                            {
                                Dome(pm, _a.Silver, 1.2f, 0.4f, 14, 4);
                            }
                        }
                    }
                }
            }

            return pm;
        }

        private static ProcMesh TwinTower()
        {
            var pm = new ProcMesh();
            Foundation(pm, 16f, 10f, 0.4f);
            using (pm.At(new Vector3(0f, 0.4f, 0f)))
            {
                foreach (float x in new[] { -4.5f, 4.5f })
                {
                    using (pm.At(new Vector3(x, 0f, 0f)))
                    {
                        float h = x < 0f ? 22f : 27f;
                        pm.Cylinder(_a.Silver, 3.2f, 2.9f, h, 16);
                        for (int f = 0; f < (int)(h / 3.2f); f++)
                        {
                            using (pm.At(new Vector3(0f, 1.6f + f * 3.2f, 0f)))
                            {
                                pm.Cylinder(_a.Midnight, 3.22f, 3.22f, 1.0f, 16);
                                pm.Cylinder((f + (x < 0f ? 1 : 0)) % 3 == 0 ? _a.GlassWarm : _a.GlassLit, 3.25f, 3.25f, 0.45f, 16);
                            }
                        }

                        using (pm.At(new Vector3(0f, h, 0f)))
                        {
                            pm.Cylinder(_a.Alloy, 3.0f, 2.4f, 0.8f, 16);
                            using (pm.At(new Vector3(0f, 0.8f, 0f)))
                            {
                                Ring(pm, x < 0f ? _a.GlowCyan : _a.GlowMagenta, 2.5f, 0.12f, 24);
                                Antenna(pm, _a.Silver, _a.GlowWhite, x < 0f ? 2f : 3.5f, 0.1f);
                            }
                        }
                    }
                }

                foreach (float y in new[] { 9f, 17f })
                {
                    using (pm.At(new Vector3(0f, y, 0f)))
                    {
                        pm.BevelBox(_a.White, new Vector3(4.2f, 1.4f, 2.4f), 0.2f);
                        pm.Box(_a.GlassLit, new Vector3(4.0f, 0.5f, 2.5f));
                        using (pm.At(new Vector3(0f, -0.72f, 0f)))
                        {
                            pm.Box(_a.GlowCyan, new Vector3(4.2f, 0.04f, 0.2f));
                        }
                    }
                }
            }

            return pm;
        }

        private static ProcMesh StepTower()
        {
            var pm = new ProcMesh();
            Foundation(pm, 14f, 12f, 0.4f);
            using (pm.At(new Vector3(0f, 0.4f, 0f)))
            {
                float y = 0f;
                Vector3[] sizes = { new Vector3(12f, 7f, 10f), new Vector3(10f, 7f, 8.5f), new Vector3(8f, 7f, 7f), new Vector3(6f, 5f, 5.5f) };
                Vector3[] shifts = { Vector3.zero, new Vector3(0.6f, 0f, -0.4f), new Vector3(-0.5f, 0f, 0.3f), new Vector3(0.3f, 0f, -0.2f) };
                for (int s = 0; s < sizes.Length; s++)
                {
                    using (pm.At(new Vector3(shifts[s].x, y, shifts[s].z)))
                    {
                        pm.BevelBlock(s % 2 == 0 ? _a.Silver : _a.White, sizes[s], 0.5f);
                        WindowFloors(pm, sizes[s].x * 0.5f, sizes[s].z * 0.5f, 0.6f, 2.3f, (int)(sizes[s].y / 2.3f) - 0, 0.5f, s);
                        using (pm.At(new Vector3(0f, sizes[s].y, 0f)))
                        {
                            Seam(pm, s % 2 == 0 ? _a.GlowCyan : _a.GlowMagenta, sizes[s].x + 0.05f, 0.1f, sizes[s].z + 0.05f);
                        }
                    }

                    y += sizes[s].y;
                }

                using (pm.At(new Vector3(0.3f, y, -0.2f)))
                {
                    RoofTech(pm, 6f, 5.5f, 0);
                    using (pm.At(new Vector3(1.2f, 0f, 1.0f)))
                    {
                        Antenna(pm, _a.Silver, _a.GlowRed, 3.2f, 0.1f);
                    }
                }
            }

            return pm;
        }

        // =================================================================== SHARED TECH PROPS

        private static void TechProps(Result r, CampaignRandom random)
        {
            // ---- energy pipe segment (3 m, static)
            var pipe = new ProcMesh();
            using (pipe.At(new Vector3(0f, 0.3f, 0f)))
            {
                Pipe(pipe, _a.Silver, _a.GlowCyan, 3f, 0.18f);
            }

            foreach (float x in new[] { -1.2f, 1.2f })
            {
                using (pipe.At(new Vector3(x, 0f, 0f)))
                {
                    pipe.Box(_a.Alloy, new Vector3(0.2f, 0.3f, 0.3f));
                }
            }

            Model(r, "EnergyPipe", pipe);

            // ---- quantum storage container (absorbable, 1.4 m): bevel box with a glow seam and corner caps
            var qc = new ProcMesh();
            using (qc.At(new Vector3(0f, 0.55f, 0f)))
            {
                qc.BevelBox(_a.AlloyLight, new Vector3(1.4f, 1.1f, 1.0f), 0.16f);
                qc.Box(_a.GlowCyan, new Vector3(1.42f, 0.04f, 0.3f));
                qc.Box(_a.GlowCyan, new Vector3(0.3f, 0.04f, 1.02f));
                using (qc.At(new Vector3(0f, 0.3f, 0.51f)))
                {
                    qc.Box(_a.Midnight, new Vector3(0.5f, 0.3f, 0.02f));
                }
            }

            Prop(r, "QuantumContainer", qc);

            // ---- maintenance station (static, 2.6 m): rack with a floating robot arm and a glow screen
            var ms = new ProcMesh();
            ms.BevelBlock(_a.Alloy, new Vector3(2.2f, 0.3f, 1.4f), 0.06f);
            using (ms.At(new Vector3(-0.8f, 0.3f, -0.4f)))
            {
                ms.BevelBlock(_a.Silver, new Vector3(0.6f, 2.2f, 0.6f), 0.08f);
                using (ms.At(new Vector3(0f, 2.2f, 0f), new Vector3(0f, 0f, -35f)))
                {
                    ms.Cylinder(_a.Alloy, 0.1f, 0.08f, 1.4f, 6);
                    using (ms.At(new Vector3(0f, 1.4f, 0f)))
                    {
                        ms.Sphere(_a.GlowAmber, 0.14f, 8, 6);
                    }
                }
            }

            using (ms.At(new Vector3(0.6f, 1.4f, -0.55f)))
            {
                HoloPanel(ms, _a.Alloy, _a.GlowCyan, 0.9f, 0.6f);
            }

            Model(r, "MaintenanceStation", ms);

            // ---- communication antenna (static, 6 m): lattice mast + dish + glow tip
            var ant = new ProcMesh();
            Disc(ant, _a.Alloy, 0.6f, 0.2f, 10);
            ant.Cylinder(_a.Silver, 0.25f, 0.1f, 5.4f, 8);
            for (int i = 0; i < 3; i++)
            {
                using (ant.At(Vector3.zero, new Vector3(0f, i * 120f, 0f)))
                {
                    using (ant.At(new Vector3(0.45f, 0.2f, 0f), new Vector3(0f, 0f, 8f)))
                    {
                        ant.Cylinder(_a.Alloy, 0.04f, 0.03f, 3.2f, 5);
                    }
                }
            }

            using (ant.At(new Vector3(0f, 4.0f, 0f), new Vector3(0f, 0f, -40f)))
            {
                Dome(ant, _a.Silver, 1.0f, 0.35f, 14, 4);
            }

            using (ant.At(new Vector3(0f, 5.4f, 0f)))
            {
                Antenna(ant, _a.Silver, _a.GlowRed, 1.2f, 0.05f);
            }

            Model(r, "CommAntenna", ant);

            // ---- drone dock (static, 2 m): post with a landing ring and a parked drone
            var dd = new ProcMesh();
            Disc(dd, _a.Alloy, 0.4f, 0.1f, 10);
            dd.Cylinder(_a.Silver, 0.1f, 0.08f, 1.8f, 6);
            using (dd.At(new Vector3(0f, 1.8f, 0f)))
            {
                FlatRing(dd, _a.Silver, 0.7f, 0.5f, 0.08f, 16);
                using (dd.At(new Vector3(0f, 0.08f, 0f)))
                {
                    FlatRing(dd, _a.GlowCyan, 0.66f, 0.6f, 0.02f, 16);
                    using (dd.At(new Vector3(0f, 0.15f, 0f)))
                    {
                        Pod(dd, _a.White, 0.35f, 0.12f, 0.35f, 10, 5);
                        using (dd.At(new Vector3(0f, 0.08f, 0f)))
                        {
                            Dome(dd, _a.GlassCyan, 0.14f, 0.1f, 8, 3);
                        }
                    }
                }
            }

            Model(r, "DroneDock", dd);

            // ---- waste container (absorbable): rounded bin with a glow lid line
            var waste = new ProcMesh();
            waste.Cylinder(_a.Alloy, 0.32f, 0.36f, 0.9f, 10);
            using (waste.At(new Vector3(0f, 0.9f, 0f)))
            {
                Dome(waste, _a.Silver, 0.38f, 0.2f, 10, 3);
                Ring(waste, _a.GlowCyan, 0.37f, 0.025f, 12);
            }

            Prop(r, "WastePod", waste);

            // ---- neon bollard (absorbable): short post with a glow ring
            var bol = new ProcMesh();
            bol.Cylinder(_a.Alloy, 0.14f, 0.12f, 0.8f, 8);
            using (bol.At(new Vector3(0f, 0.65f, 0f)))
            {
                Ring(bol, _a.GlowCyan, 0.14f, 0.03f, 10);
            }

            using (bol.At(new Vector3(0f, 0.8f, 0f)))
            {
                Dome(bol, _a.Silver, 0.12f, 0.08f, 8, 3);
            }

            Prop(r, "NeonBollard", bol);

            // ---- energy distribution hub (static, 3 m): hexagonal core with three pipes and a glow crown
            var hub = new ProcMesh();
            HexPrism(hub, _a.Alloy, 1.3f, 0.4f, 0.06f);
            using (hub.At(new Vector3(0f, 0.4f, 0f)))
            {
                HexPrism(hub, _a.GlowCyan, 1.15f, 0.03f);
                hub.Cylinder(_a.Silver, 0.8f, 0.7f, 2.0f, 12);
                using (hub.At(new Vector3(0f, 0.8f, 0f)))
                {
                    hub.Cylinder(_a.GlowBlue, 0.82f, 0.82f, 0.3f, 12);
                }

                using (hub.At(new Vector3(0f, 2.0f, 0f)))
                {
                    Dome(hub, _a.White, 0.7f, 0.4f, 12, 3);
                    Ring(hub, _a.GlowCyan, 0.72f, 0.06f, 16);
                }

                for (int i = 0; i < 3; i++)
                {
                    using (hub.At(Vector3.zero, new Vector3(0f, i * 120f + 30f, 0f)))
                    {
                        using (hub.At(new Vector3(1.4f, 0.4f, 0f)))
                        {
                            Pipe(hub, _a.Silver, _a.GlowCyan, 1.4f, 0.12f);
                        }
                    }
                }
            }

            Model(r, "EnergyHub", hub);

            // ---- security checkpoint (static, 5 m wide): scanner gate with a booth and a barrier bar
            var cp = new ProcMesh();
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                using (cp.At(new Vector3(x, 0f, 0f)))
                {
                    cp.BevelBlock(_a.Alloy, new Vector3(0.6f, 3.4f, 0.6f), 0.08f);
                    using (cp.At(new Vector3(0f, 0.5f, 0.31f)))
                    {
                        cp.Box(_a.GlowAmber, new Vector3(0.1f, 2.4f, 0.03f));
                    }
                }
            }

            using (cp.At(new Vector3(0f, 3.4f, 0f)))
            {
                cp.BevelBox(_a.Silver, new Vector3(5.0f, 0.4f, 0.8f), 0.08f);
                using (cp.At(new Vector3(0f, -0.21f, 0f)))
                {
                    cp.Box(_a.GlowCyan, new Vector3(4.4f, 0.02f, 0.4f));
                }
            }

            using (cp.At(new Vector3(-3.4f, 0f, -0.6f)))
            {
                cp.BevelBlock(_a.White, new Vector3(1.6f, 2.6f, 1.6f), 0.2f);
                using (cp.At(new Vector3(0f, 1.6f, 0.81f)))
                {
                    cp.Box(_a.GlassLit, new Vector3(1.2f, 0.7f, 0.04f));
                }
            }

            using (cp.At(new Vector3(-0.2f, 1.0f, 0.5f)))
            {
                cp.Box(_a.Hazard, new Vector3(4.0f, 0.08f, 0.08f));
                for (int i = 0; i < 5; i++)
                {
                    using (cp.At(new Vector3(-1.6f + i * 0.8f, 0f, 0f)))
                    {
                        cp.Box(_a.Alloy, new Vector3(0.4f, 0.09f, 0.09f));
                    }
                }
            }

            Model(r, "Checkpoint", cp);

            // ---- alien traffic bollards / lane guides: glow stud strip (static, 2 m)
            var studs = new ProcMesh();
            for (int i = 0; i < 4; i++)
            {
                using (studs.At(new Vector3(-0.75f + i * 0.5f, 0f, 0f)))
                {
                    Dome(studs, _a.GlowCyan, 0.08f, 0.05f, 8, 2);
                }
            }

            Model(r, "LaneStuds", studs);
        }

        // =================================================================== ENVIRONMENT STORYTELLING

        private static void Story(Result r, CampaignRandom random)
        {
            // ---- Necro quarantine warning sign (static, 2.6 m): post + purple-glowing hazard panel
            var sign = new ProcMesh();
            Disc(sign, _a.Alloy, 0.25f, 0.1f, 8);
            sign.Cylinder(_a.Silver, 0.07f, 0.06f, 1.8f, 6);
            using (sign.At(new Vector3(0f, 2.2f, 0f)))
            {
                sign.Box(_a.Alloy, new Vector3(1.3f, 0.9f, 0.08f));
                using (sign.At(new Vector3(0f, 0f, 0.06f)))
                {
                    sign.Box(_a.GlowNecro, new Vector3(1.15f, 0.75f, 0.03f));
                    using (sign.At(new Vector3(0f, 0.05f, 0.02f), new Vector3(0f, 0f, 45f)))
                    {
                        sign.Box(_a.Midnight, new Vector3(0.5f, 0.1f, 0.02f));
                        sign.Box(_a.Midnight, new Vector3(0.1f, 0.5f, 0.02f));
                    }
                }
            }

            Model(r, "NecroWarning", sign);

            // ---- quarantine barrier (absorbable, 2 m): hover barrier with purple light bar
            var bar = new ProcMesh();
            foreach (float x in new[] { -0.9f, 0.9f })
            {
                using (bar.At(new Vector3(x, 0f, 0f)))
                {
                    Disc(bar, _a.Alloy, 0.2f, 0.08f, 8);
                    bar.Cylinder(_a.Silver, 0.07f, 0.06f, 1.0f, 6);
                }
            }

            using (bar.At(new Vector3(0f, 0.85f, 0f)))
            {
                bar.Box(_a.Hazard, new Vector3(2.0f, 0.18f, 0.08f));
                for (int i = 0; i < 4; i++)
                {
                    using (bar.At(new Vector3(-0.75f + i * 0.5f, 0f, 0.01f)))
                    {
                        bar.Box(_a.Alloy, new Vector3(0.25f, 0.19f, 0.08f));
                    }
                }

                using (bar.At(new Vector3(0f, 0.15f, 0f)))
                {
                    bar.Box(_a.GlowNecro, new Vector3(1.8f, 0.04f, 0.04f));
                }
            }

            Prop(r, "QuarantineBarrier", bar);

            // ---- broken drone (absorbable): crashed disc with a flickering (static) purple eye
            var bd = new ProcMesh();
            using (bd.At(new Vector3(0f, 0.18f, 0f), new Vector3(0f, 0f, 22f)))
            {
                Pod(bd, _a.Alloy, 0.5f, 0.14f, 0.5f, 12, 6);
                using (bd.At(new Vector3(0f, 0.08f, 0f)))
                {
                    Dome(bd, _a.Midnight, 0.2f, 0.12f, 8, 3);
                }

                using (bd.At(new Vector3(0.3f, -0.02f, 0.2f)))
                {
                    bd.Sphere(_a.GlowNecro, 0.06f, 6, 4);
                }
            }

            using (bd.At(new Vector3(0.4f, 0.05f, -0.3f), new Vector3(0f, 30f, 60f)))
            {
                bd.Box(_a.Silver, new Vector3(0.5f, 0.02f, 0.08f));
            }

            Prop(r, "BrokenDrone", bd);

            // ---- Necro signal spike (static, 3 m): purple crystal cluster that marks infected ground
            var spike = new ProcMesh();
            spike.Crystal(_a.PurpleDark, 0.6f, 0.4f, 0.05f, 6);
            using (spike.At(new Vector3(0f, 0.2f, 0f)))
            {
                spike.Crystal(_a.GlowNecro, 0.3f, 2.6f, 0.05f, 5, 0.3f);
                using (spike.At(new Vector3(0.4f, 0f, 0.2f), new Vector3(0f, 0f, -32f)))
                {
                    spike.Crystal(_a.CrystalPurple, 0.2f, 1.4f, 0.05f, 5, 1.1f);
                }

                using (spike.At(new Vector3(-0.35f, 0f, -0.3f), new Vector3(28f, 0f, 24f)))
                {
                    spike.Crystal(_a.GlowNecro, 0.16f, 1.1f, 0.05f, 5, 2f);
                }
            }

            Model(r, "NecroSpike", spike);

            // ---- evacuation pod (absorbable, 3 m): grounded capsule with amber beacons
            var evac = new ProcMesh();
            using (evac.At(new Vector3(0f, 0.6f, 0f)))
            {
                CapsuleX(evac, _a.White, 0.7f, 3.0f, 14);
                using (evac.At(new Vector3(0f, 0.7f, 0.68f)))
                {
                    Porthole(evac, _a.Alloy, _a.GlassCyan, 0.3f);
                }

                using (evac.At(new Vector3(0f, 1.4f, 0f)))
                {
                    evac.Sphere(_a.GlowAmber, 0.12f, 8, 5);
                }

                foreach (float x in new[] { -1.0f, 1.0f })
                {
                    using (evac.At(new Vector3(x, -0.6f, 0f)))
                    {
                        evac.Box(_a.Alloy, new Vector3(0.3f, 0.3f, 1.2f));
                    }
                }
            }

            Prop(r, "EvacPod", evac);
        }
    }
}
