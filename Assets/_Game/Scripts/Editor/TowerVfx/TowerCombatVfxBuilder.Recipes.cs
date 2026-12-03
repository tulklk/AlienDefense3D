using System.Collections.Generic;
using AlienDefense.Vfx;
using UnityEngine;

namespace AlienDefense.EditorTools.TowerVfx
{
    /// <summary>The per-tower signature effects. Every tower gets its own SHAPE language, not a recoloured template:
    /// Blaster = clean green plasma bolt + electric crackle; Frost = shards and a cold ring; Mortar = fireball + ground
    /// shockwave sized to its real splash; Gatling = tiny sparks; Pumpkin = soul wisps rising from a magic circle;
    /// Bloom = petals opening; Storm Coil = vertical white bolts; Arc Tesla = branching cyan / violet bolts; Cryo
    /// Obelisk = crystal bloom with a rune ring; Singularity = particles sucked into a dark core; Plasma Reactor =
    /// hexagon pulse; Quantum = hex shards + twin rings; Omega = converging charge rings + layered gold / cyan blast.
    /// Phase 2 / 3 add layers (rings, sparks, a brighter core) - never three times the particles.</summary>
    public static partial class TowerCombatVfxBuilder
    {
        // built effects, read by the wiring step
        private static readonly Dictionary<string, VfxDefinition> Fx = new Dictionary<string, VfxDefinition>();
        private static readonly Dictionary<string, GameObject> Looping = new Dictionary<string, GameObject>();

        // ------------------------------------------------------------------ small layer helpers

        private static Layer Flash(Color color, float size, float life = 0.09f, string material = "Flare")
        {
            Layer l = L("Flash", material);
            l.ColorA = l.ColorB = color;
            l.SizeMin = size * 0.9f;
            l.SizeMax = size * 1.1f;
            l.LifeMin = life * 0.9f;
            l.LifeMax = life;
            l.AlphaPeak = 0f;
            l.SizeStart = 0.6f;
            l.SizePeakAt = 0.25f;
            l.SizePeak = 1f;
            l.SizeEnd = 0.7f;
            l.Sorting = 3;
            return l;
        }

        private static Layer Glow(Color color, float size, float life, int count = 1)
        {
            Layer l = L("Glow", "Glow");
            l.Count = count;
            l.ColorA = l.ColorB = color;
            l.SizeMin = size * 0.9f;
            l.SizeMax = size * 1.1f;
            l.LifeMin = life * 0.85f;
            l.LifeMax = life;
            l.AlphaPeak = 0.08f;
            l.SizeStart = 0.7f;
            l.SizeEnd = 1.15f;
            l.Sorting = 1;
            return l;
        }

        /// <summary>A ring that expands on the ground from start to end diameter.</summary>
        private static Layer GroundRing(Color color, float diameter, float life, float delay = 0f, string material = "Ring")
        {
            Layer l = L("GroundRing", material, Draw.Ground);
            l.ColorA = l.ColorB = color;
            l.SizeMin = l.SizeMax = diameter;
            l.LifeMin = l.LifeMax = life;
            l.Delay = delay;
            l.AlphaPeak = 0.05f;
            l.SizeStart = 0.25f;
            l.SizeEnd = 1f;
            l.RandomRotation = true;
            l.Offset = new Vector3(0f, 0.08f, 0f);
            l.Sorting = 0;
            return l;
        }

        /// <summary>A ring that expands facing the camera (air shock).</summary>
        private static Layer AirRing(Color color, float diameter, float life, float delay = 0f, string material = "Ring")
        {
            Layer l = L("AirRing", material);
            l.ColorA = l.ColorB = color;
            l.SizeMin = l.SizeMax = diameter;
            l.LifeMin = l.LifeMax = life;
            l.Delay = delay;
            l.AlphaPeak = 0.04f;
            l.SizeStart = 0.2f;
            l.SizeEnd = 1f;
            l.Sorting = 2;
            return l;
        }

        private static Layer Sparks(Color a, Color b, int count, float speedMin, float speedMax, float life, float size = 0.12f, Emit emit = Emit.Sphere, float gravity = 0f)
        {
            Layer l = L("Sparks", "Spark", Draw.Stretch);
            l.Emit = emit;
            l.EmitRadius = 0.08f;
            l.EmitAngle = 35f;
            l.Count = count;
            l.ColorA = a;
            l.ColorB = b;
            l.SpeedMin = speedMin;
            l.SpeedMax = speedMax;
            l.LifeMin = life * 0.6f;
            l.LifeMax = life;
            l.SizeMin = size * 0.7f;
            l.SizeMax = size;
            l.AlphaPeak = 0f;
            l.SizeEnd = 0.3f;
            l.Drag = 2.5f;
            l.Gravity = gravity;
            l.StretchLength = 1.5f;
            l.StretchVelocity = 0.07f;
            l.RandomRotation = false;
            l.Sorting = 4;
            return l;
        }

        private static Layer Bits(string name, string material, Color a, Color b, int count, float speedMin, float speedMax, float life, float sizeMin, float sizeMax, Emit emit = Emit.Sphere, float gravity = 0f, Draw draw = Draw.Billboard)
        {
            Layer l = L(name, material, draw);
            l.Emit = emit;
            l.EmitRadius = 0.1f;
            l.EmitAngle = 40f;
            l.Count = count;
            l.ColorA = a;
            l.ColorB = b;
            l.SpeedMin = speedMin;
            l.SpeedMax = speedMax;
            l.LifeMin = life * 0.6f;
            l.LifeMax = life;
            l.SizeMin = sizeMin;
            l.SizeMax = sizeMax;
            l.AlphaPeak = 0.05f;
            l.SizeEnd = 0.2f;
            l.Drag = 2f;
            l.Gravity = gravity;
            l.SpinMin = -220f;
            l.SpinMax = 220f;
            l.Sorting = 3;
            return l;
        }

        private static Layer Smoke(Color color, int count, float size, float life, float rise = 0.6f)
        {
            Layer l = L("Smoke", "Smoke");
            l.Emit = Emit.Sphere;
            l.EmitRadius = size * 0.25f;
            l.Count = count;
            l.ColorA = color;
            l.ColorB = color * 0.85f;
            l.SpeedMin = rise * 0.4f;
            l.SpeedMax = rise;
            l.LifeMin = life * 0.7f;
            l.LifeMax = life;
            l.SizeMin = size * 0.7f;
            l.SizeMax = size;
            l.AlphaPeak = 0.15f;
            l.SizeStart = 0.5f;
            l.SizeEnd = 1.3f;
            l.Drag = 3f;
            l.Gravity = -0.15f;
            l.SpinMin = -40f;
            l.SpinMax = 40f;
            l.Sorting = -1;
            return l;
        }

        private static float Tier(int tier, float p1, float p2, float p3) => tier >= 3 ? p3 : tier == 2 ? p2 : p1;

        private static VfxDefinition Make(string name, int poolMax, int cap, params Layer[] layers)
        {
            VfxDefinition d = Effect(name, layers, poolMax, cap);
            Fx[name] = d;
            return d;
        }

        private static VfxDefinition MakeMuzzle(string name, params Layer[] layers)
        {
            // muzzles follow the barrel's rotation (cones fire forward), so they are not kept upright
            VfxDefinition d = Effect(name, layers, 32, 24, false);
            Fx[name] = d;
            return d;
        }

        // ------------------------------------------------------------------ recipes

        private static void Recipes()
        {
            Fx.Clear();
            Looping.Clear();
            Blaster();
            Frost();
            Mortar();
            Gatling();
            Pumpkin();
            Bloom();
            Storm();
            Tesla();
            Cryo();
            Singularity();
            Plasma();
            Quantum();
            Omega();
            Statuses();
            Report.Add("Effects: " + Fx.Count + " one-shot VFX + " + Looping.Count + " looping status visuals.");
        }

        // ---- BLASTER: green electric plasma, precise and compact (single target: no blast ring)
        private static readonly Color BlCore = C(0xEFFFD8), BlMain = C(0x6BFF4F), BlDeep = C(0x1FCB3A);

        private static void Blaster()
        {
            for (int t = 1; t <= 3; t++)
            {
                var layers = new List<Layer>
                {
                    Flash(BlCore, Tier(t, 0.75f, 0.9f, 1.05f), 0.07f),
                    Glow(BlMain * 0.9f, Tier(t, 0.9f, 1.1f, 1.3f), 0.1f),
                };
                Layer beam = Sparks(BlMain, BlCore, Mathf.RoundToInt(Tier(t, 3, 4, 6)), 6f, 9f, 0.08f, 0.12f, Emit.Cone);
                beam.Name = "MuzzleBeam";
                beam.EmitAngle = 6f;
                beam.StretchLength = 3f;
                layers.Add(beam);
                if (t >= 2)
                {
                    layers.Add(AirRing(BlMain, Tier(t, 0f, 0.7f, 0.95f), 0.14f));
                }

                if (t >= 3)
                {
                    layers.Add(Sparks(BlCore, BlMain, 5, 2f, 4f, 0.12f, 0.08f, Emit.Sphere));
                }

                MakeMuzzle("Blaster_Muzzle" + t, layers.ToArray());
            }

            Layer arcs = Bits("Arcs", "Bolt", BlCore, BlMain, 4, 0.2f, 0.6f, 0.12f, 0.4f, 0.6f, Emit.Sphere);
            arcs.SpinMin = arcs.SpinMax = 0f;
            Make("Blaster_Hit", 48, 24,
                Flash(BlCore, 0.9f, 0.08f),
                Glow(BlMain, 1.0f, 0.14f),
                arcs,
                Bits("Shards", "Shard", BlMain, BlDeep, 6, 2f, 4f, 0.25f, 0.1f, 0.16f));
            Make("Blaster_HitLite", 48, 16, Flash(BlMain, 0.55f, 0.06f), Sparks(BlCore, BlMain, 3, 2f, 3.5f, 0.1f, 0.08f));
            Make("Blaster_Accent", 24, 12, AirRing(BlCore, 1.3f, 0.18f), GroundRing(BlMain, 1.6f, 0.25f));
        }

        // ---- FROST: cold, sharp, clean (slow is real, so the target also gets a chill visual)
        private static readonly Color FrCore = C(0xF2FDFF), FrMain = C(0x7FE3FF), FrDeep = C(0x3D8BFF);

        private static void Frost()
        {
            for (int t = 1; t <= 3; t++)
            {
                var layers = new List<Layer>
                {
                    Flash(FrCore, Tier(t, 0.7f, 0.85f, 1f), 0.08f, "Flare"),
                    Bits("Frost", "Shard", FrCore, FrMain, Mathf.RoundToInt(Tier(t, 3, 5, 6)), 1.5f, 3f, 0.18f, 0.12f, 0.2f, Emit.Cone),
                    Smoke(new Color(0.75f, 0.92f, 1f, 0.35f), Mathf.RoundToInt(Tier(t, 1, 2, 2)), 0.6f, 0.3f, 0.4f),
                };
                if (t >= 2)
                {
                    layers.Add(AirRing(FrMain, Tier(t, 0f, 0.65f, 0.9f), 0.16f, 0f, "Hex"));
                }

                MakeMuzzle("Frost_Muzzle" + t, layers.ToArray());
            }

            Make("Frost_Hit", 64, 24,
                Flash(FrCore, 0.8f, 0.08f),
                AirRing(FrMain, 1.1f, 0.2f, 0f, "RingSoft"),
                Bits("IceShards", "Shard", FrCore, FrMain, 7, 2f, 4.5f, 0.35f, 0.14f, 0.24f, Emit.Sphere, 2.5f),
                Bits("Frost", "Glow", FrMain, FrDeep, 4, 0.3f, 0.8f, 0.3f, 0.2f, 0.35f));
            Make("Frost_HitLite", 48, 16, Flash(FrMain, 0.5f, 0.06f), Bits("Chips", "Shard", FrCore, FrMain, 3, 1.5f, 3f, 0.2f, 0.08f, 0.14f));
            Make("Frost_Accent", 24, 12, GroundRing(FrMain, 1.8f, 0.3f, 0f, "Hex"), AirRing(FrCore, 1.2f, 0.18f));
        }

        // ---- MORTAR: heavy fire blast; the ground ring is the real splash (prefab drawn for 2.5 m)
        private static readonly Color MoCore = C(0xFFF3C4), MoMain = C(0xFFB236), MoDeep = C(0xFF5A1F), MoSmoke = C(0x5E4B44, 0.75f);
        public const float MortarBlastRadius = 2.5f;

        private static void Mortar()
        {
            for (int t = 2; t <= 3; t++)
            {
                MakeMuzzle("Mortar_Muzzle" + t,
                    Flash(MoCore, Tier(t, 0f, 1.1f, 1.3f), 0.08f),
                    Glow(MoMain, Tier(t, 0f, 1.2f, 1.45f), 0.12f),
                    Bits("Fire", "Glow", MoMain, MoDeep, 4, 2f, 4f, 0.14f, 0.3f, 0.45f, Emit.Cone),
                    AirRing(MoMain, Tier(t, 0f, 0.9f, 1.15f), 0.14f, 0f, "RingSoft"),
                    Smoke(MoSmoke, Mathf.RoundToInt(Tier(t, 0, 2, 3)), 0.7f, 0.45f, 0.8f));
            }

            float d = MortarBlastRadius * 2f;
            Make("Mortar_Blast", 40, 18,
                Flash(MoCore, 2.0f, 0.1f),
                Glow(MoMain, 2.4f, 0.22f),
                Bits("Fireball", "Smoke", MoMain, MoDeep, 5, 1.2f, 2.6f, 0.38f, 0.7f, 1.1f, Emit.Hemisphere, -0.5f),
                GroundRing(MoMain, d, 0.32f, 0f, "RingSoft"),
                GroundRing(MoCore, d * 0.82f, 0.22f, 0.03f),
                Sparks(MoCore, MoMain, 10, 4f, 7f, 0.35f, 0.16f, Emit.Hemisphere, 2f),
                Smoke(MoSmoke, 3, 1.3f, 0.75f, 1f));
            Make("Mortar_BlastLite", 48, 16, Flash(MoMain, 0.9f, 0.07f), Sparks(MoCore, MoMain, 4, 2f, 4f, 0.2f, 0.1f, Emit.Hemisphere, 2f));
            Make("Mortar_Accent", 24, 10, GroundRing(MoCore, d, 0.4f, 0.06f, "Ring"), AirRing(MoMain, 2.2f, 0.2f));
        }

        // ---- GATLING: rapid, cheap - tiny flash, tiny sparks, no blast per bullet
        private static void Gatling()
        {
            Color amber = C(0xFFD84A), bone = C(0xFFF2B0), necro = C(0xB85CFF);
            MakeMuzzle("Gatling_Muzzle", Flash(bone, 0.5f, 0.05f), Sparks(amber, bone, 2, 4f, 6f, 0.06f, 0.08f, Emit.Cone));
            Make("Gatling_Hit", 32, 10, Flash(amber, 0.35f, 0.05f), Sparks(bone, necro, 3, 2f, 4f, 0.12f, 0.07f));
        }

        // ---- PUMPKIN SOUL CANNON: haunted soul explosion, magic circle = real splash (2.4 m)
        private static readonly Color PuViolet = C(0xB85CFF), PuOrange = C(0xFF8A2A), PuGhost = C(0xE7D2FF);
        public const float PumpkinRadius = 2.4f;

        private static void Pumpkin()
        {
            Layer swirl = Bits("Swirl", "Swirl", PuViolet, PuOrange, 1, 0f, 0f, 0.22f, 1.0f, 1.0f);
            swirl.SpinMin = 500f;
            swirl.SpinMax = 600f;
            swirl.SizeStart = 0.5f;
            swirl.SizeEnd = 1.2f;
            MakeMuzzle("Soul_Muzzle", Flash(PuGhost, 0.8f, 0.08f), swirl, Bits("Wisps", "Wisp", PuViolet, PuGhost, 3, 1f, 2f, 0.3f, 0.25f, 0.35f, Emit.Cone, -1f, Draw.Upright));

            float d = PumpkinRadius * 2f;
            Layer circle = GroundRing(PuViolet, d, 0.5f, 0f, "Rune");
            circle.SizeStart = 0.6f;
            circle.SpinMin = 60f;
            circle.SpinMax = 90f;
            Layer souls = Bits("Souls", "Wisp", PuGhost, PuViolet, 7, 0.3f, 0.8f, 0.7f, 0.35f, 0.55f, Emit.Disc, -1.6f, Draw.Upright);
            souls.EmitRadius = PumpkinRadius * 0.7f;
            souls.SpinMin = souls.SpinMax = 0f;
            souls.SizeStart = 0.6f;
            souls.SizeEnd = 1f;
            Make("Soul_Blast", 32, 14,
                Flash(PuGhost, 1.6f, 0.1f),
                Glow(PuOrange, 1.8f, 0.22f),
                circle,
                souls,
                Bits("Embers", "Glow", PuOrange, PuViolet, 8, 2f, 4f, 0.35f, 0.12f, 0.2f, Emit.Hemisphere));
            Make("Soul_BlastLite", 32, 12, Flash(PuViolet, 0.8f, 0.07f), Bits("Wisp", "Wisp", PuGhost, PuViolet, 2, 0.5f, 1f, 0.4f, 0.25f, 0.3f, Emit.Sphere, -1f, Draw.Upright));

            // special shot: a second, orange rune circle at the real (perk-scaled) radius and a burst of rising
            // souls - layered over the projectile's own Soul_Blast instead of repeating it
            Layer specialCircle = GroundRing(PuOrange, d, 0.6f, 0f, "Rune");
            specialCircle.SpinMin = specialCircle.SpinMax = -80f;
            Layer rising = Bits("RisingSouls", "Wisp", PuGhost, PuOrange, 10, 0.2f, 0.5f, 0.8f, 0.4f, 0.6f, Emit.Disc, -2.5f, Draw.Upright);
            rising.EmitRadius = PumpkinRadius * 0.6f;
            rising.SpinMin = rising.SpinMax = 0f;
            Make("Soul_Special", 16, 6, specialCircle, rising);
        }

        // ---- BLOOM PLASMA: bio plasma bloom - petals open at the muzzle and burst on impact
        private static readonly Color BoGreen = C(0x5CFF7A), BoCyan = C(0x5CFFE6), BoPink = C(0xFF7FD1);

        private static void Bloom()
        {
            Layer petals = Bits("Petals", "Petal", BoGreen, BoPink, 6, 1.2f, 2f, 0.2f, 0.3f, 0.4f, Emit.Cone);
            petals.SpinMin = petals.SpinMax = 0f;
            petals.EmitAngle = 70f;
            MakeMuzzle("Bloom_Muzzle", Flash(BoCyan, 0.7f, 0.07f), petals, Glow(BoGreen, 0.8f, 0.12f));

            Layer burst = Bits("Petals", "Petal", BoPink, BoGreen, 10, 2.5f, 4f, 0.4f, 0.35f, 0.5f, Emit.Sphere, 1.2f);
            burst.SpinMin = -120f;
            burst.SpinMax = 120f;
            Make("Bloom_Burst", 32, 14,
                Flash(BoCyan, 1.2f, 0.09f),
                burst,
                Bits("Pollen", "Glow", BoGreen, BoCyan, 10, 0.5f, 1.5f, 0.6f, 0.1f, 0.18f, Emit.Sphere, -0.4f),
                GroundRing(BoGreen, 3.2f / 1.2f, 0.35f, 0f, "RingSoft")); // played at 1.2x: ring = the real 1.6 m death burst
            Make("Bloom_HitLite", 32, 12, Flash(BoGreen, 0.55f, 0.06f), Bits("Petals", "Petal", BoPink, BoGreen, 3, 1.5f, 2.5f, 0.25f, 0.2f, 0.3f));
        }

        // ---- STORM COIL: charged discharge - white / cyan flash with vertical bolts at the struck enemy
        private static readonly Color StWhite = C(0xF4FFFF), StCyan = C(0x7FFFFF), StBlue = C(0x3D8BFF);

        private static void Storm()
        {
            Layer coil = AirRing(StCyan, 1.0f, 0.12f, 0f, "Ring");
            MakeMuzzle("Storm_Muzzle", Flash(StWhite, 1.0f, 0.06f), coil, Sparks(StWhite, StCyan, 5, 3f, 6f, 0.1f, 0.1f));
            Layer bolts = Bits("Bolts", "Bolt", StWhite, StCyan, 3, 0f, 0.2f, 0.1f, 0.9f, 1.2f, Emit.Sphere, 0f, Draw.Upright);
            bolts.SpinMin = bolts.SpinMax = 0f;
            bolts.SizeEnd = 1f;
            Make("Storm_Hit", 48, 20, Flash(StWhite, 0.7f, 0.06f), bolts, Sparks(StCyan, StBlue, 5, 2.5f, 5f, 0.14f, 0.08f));
            Layer bigBolts = Bits("Bolts", "Bolt", StWhite, StCyan, 5, 0f, 0.3f, 0.14f, 1.4f, 1.8f, Emit.Sphere, 0f, Draw.Upright);
            bigBolts.SpinMin = bigBolts.SpinMax = 0f;
            bigBolts.EmitRadius = 0.4f;
            Make("Storm_Special", 24, 10, Flash(StWhite, 1.4f, 0.09f), bigBolts, AirRing(StCyan, 1.6f, 0.2f), GroundRing(StBlue, 2.0f, 0.25f));
        }

        // ---- ARC TESLA: high-voltage network - cyan / violet, branching (the arc lines connect the real targets)
        private static readonly Color TeCyan = C(0x4FE6FF), TeViolet = C(0xB85CFF), TeWhite = C(0xEEF8FF);

        private static void Tesla()
        {
            MakeMuzzle("Tesla_Muzzle", Flash(TeWhite, 0.9f, 0.06f), Glow(TeViolet, 1.0f, 0.12f), Bits("Arcs", "Bolt", TeCyan, TeViolet, 3, 0f, 0.2f, 0.1f, 0.6f, 0.8f, Emit.Sphere));
            Make("Tesla_Hit", 48, 20,
                Flash(TeWhite, 0.65f, 0.06f),
                Glow(TeViolet, 0.8f, 0.12f),
                Bits("Branches", "Bolt", TeCyan, TeViolet, 4, 0.2f, 0.6f, 0.11f, 0.5f, 0.8f, Emit.Sphere));
            Make("Tesla_Special", 24, 10,
                Flash(TeWhite, 1.3f, 0.09f),
                Bits("Branches", "Bolt", TeCyan, TeViolet, 7, 0.3f, 1f, 0.16f, 0.8f, 1.2f, Emit.Sphere),
                AirRing(TeViolet, 1.5f, 0.2f, 0f, "Hex"),
                Sparks(TeWhite, TeCyan, 6, 3f, 6f, 0.2f, 0.1f));
        }

        // ---- CRYO OBELISK: ancient cryo pulse - big crystals, a rune ring, concentrated cold
        private static readonly Color CrWhite = C(0xF0FAFF), CrIce = C(0x9FD8FF), CrTeal = C(0x4FD8E8);

        private static void Cryo()
        {
            MakeMuzzle("Cryo_Muzzle", Flash(CrWhite, 0.9f, 0.08f), AirRing(CrTeal, 0.9f, 0.18f, 0f, "Rune"), Bits("Crystals", "Shard", CrWhite, CrIce, 3, 1f, 2f, 0.2f, 0.25f, 0.35f, Emit.Cone));
            Layer bloom = Bits("CrystalBloom", "Shard", CrWhite, CrIce, 6, 0.6f, 1.2f, 0.45f, 0.45f, 0.65f, Emit.Hemisphere, 0f, Draw.Upright);
            bloom.SpinMin = bloom.SpinMax = 0f;
            bloom.SizeStart = 0.3f;
            bloom.SizePeakAt = 0.25f;
            bloom.SizePeak = 1f;
            bloom.SizeEnd = 0.6f;
            Make("Cryo_Hit", 48, 20,
                Flash(CrWhite, 0.9f, 0.08f),
                bloom,
                GroundRing(CrTeal, 1.6f, 0.4f, 0f, "Rune"),
                Bits("Mist", "Glow", CrIce, CrTeal, 3, 0.2f, 0.5f, 0.4f, 0.35f, 0.5f));
            Make("Cryo_HitLite", 32, 12, Flash(CrIce, 0.5f, 0.06f), Bits("Chips", "Shard", CrWhite, CrIce, 3, 1.5f, 2.5f, 0.2f, 0.1f, 0.16f));
            Make("Cryo_Accent", 24, 10, GroundRing(CrWhite, 2.2f, 0.35f, 0.04f, "Hex"));
        }

        // ---- SINGULARITY: miniature gravity distortion - particles sucked into a dark core (field radius 2.5 at scale 1)
        private static readonly Color SiMagenta = C(0xFF3FBF), SiViolet = C(0x8A4DFF), SiDark = new Color(0.05f, 0.02f, 0.1f, 0.85f);

        private static void Singularity()
        {
            Layer dark = Bits("DarkCore", "Dark", SiDark, SiDark, 1, 0f, 0f, 0.3f, 0.6f, 0.6f);
            dark.SpinMin = dark.SpinMax = 0f;
            dark.SizeStart = 0.4f;
            dark.SizePeakAt = 0.5f;
            dark.SizePeak = 1f;
            dark.SizeEnd = 0.1f;
            dark.Sorting = 5;
            MakeMuzzle("Singularity_Muzzle", dark, Glow(SiViolet, 0.9f, 0.2f), AirRing(SiMagenta, 0.8f, 0.2f, 0f, "RingSoft"));

            Layer implode = Bits("Implode", "Glow", SiMagenta, SiViolet, 16, 0f, 0f, 0.55f, 0.14f, 0.24f, Emit.Ring);
            implode.EmitRadius = 2.3f;
            implode.Radial = -4.5f;
            implode.Orbital = 3.5f;
            implode.SizeEnd = 0.4f;
            implode.Drag = 0f;
            Layer core = Bits("DarkCore", "Dark", SiDark, SiDark, 1, 0f, 0f, 0.6f, 1.6f, 1.6f);
            core.SpinMin = core.SpinMax = 0f;
            core.SizeStart = 0.2f;
            core.SizePeakAt = 0.6f;
            core.SizePeak = 1f;
            core.SizeEnd = 0.05f;
            core.Sorting = 5;
            core.Offset = new Vector3(0f, 0.3f, 0f);
            Layer rings = GroundRing(SiViolet, 5f, 0.6f, 0f, "Swirl");
            rings.SizeStart = 1f;
            rings.SizeEnd = 0.2f; // contracts
            rings.SpinMin = -200f;
            rings.SpinMax = -260f;
            Make("Singularity_Burst", 24, 8, implode, core, rings, Flash(SiMagenta, 1.1f, 0.12f));
        }

        // ---- PLASMA REACTOR: high-energy plasma discharge - hexagon shock (aura reach is drawn by the tower's lines)
        private static readonly Color PlCyan = C(0x4FE6FF), PlViolet = C(0xB85CFF), PlWhite = C(0xEAFBFF);

        private static void Plasma()
        {
            MakeMuzzle("Plasma_Muzzle", Flash(PlWhite, 1.1f, 0.08f), Glow(PlCyan, 1.3f, 0.2f), AirRing(PlViolet, 1.0f, 0.2f, 0f, "Hex"));
            Layer hex = GroundRing(PlCyan, 2.2f, 0.4f, 0f, "Hex"); // core discharge; the real reach ring is TowerMechanicVfx.PlayPulse
            Layer hex2 = GroundRing(PlViolet, 1.5f, 0.35f, 0.06f, "Hex");
            Layer motes = Bits("Motes", "Glow", PlCyan, PlViolet, 10, 0.4f, 1.2f, 0.5f, 0.12f, 0.2f, Emit.Disc, -1.2f);
            motes.EmitRadius = 0.9f;
            Make("Plasma_Pulse", 24, 10, Flash(PlWhite, 1.4f, 0.1f), Glow(PlCyan, 1.8f, 0.25f), hex, hex2, motes);
        }

        // ---- QUANTUM MISSILE: launch flash + layered tech explosion (splash 1.6 m)
        private static readonly Color QuWhite = C(0xF2F8FF), QuIce = C(0xBFE0FF), QuCyan = C(0x36DCEC);
        public const float QuantumRadius = 1.6f;

        private static void Quantum()
        {
            MakeMuzzle("Quantum_Launch",
                Flash(QuWhite, 1.0f, 0.08f),
                Smoke(new Color(0.75f, 0.8f, 0.9f, 0.6f), 3, 0.8f, 0.5f, 1.2f),
                Sparks(QuIce, QuCyan, 5, 3f, 6f, 0.15f, 0.12f, Emit.Cone));
            float d = QuantumRadius * 2f;
            Layer cubes = Bits("HexShards", "Hex", QuCyan, QuWhite, 8, 2.5f, 4.5f, 0.4f, 0.22f, 0.35f, Emit.Sphere, 1f);
            Make("Quantum_Blast", 32, 14,
                Flash(QuWhite, 1.8f, 0.1f),
                Glow(QuCyan, 2.0f, 0.2f),
                cubes,
                GroundRing(QuIce, d, 0.3f),
                GroundRing(QuCyan, d * 0.7f, 0.25f, 0.08f, "Hex"),
                AirRing(QuWhite, 2.2f, 0.18f, 0.02f),
                Smoke(new Color(0.55f, 0.62f, 0.78f, 0.6f), 3, 1.1f, 0.6f, 0.9f));
            Make("Quantum_Accent", 24, 10, GroundRing(QuWhite, d, 0.35f, 0.1f, "Ring")); // edge flash exactly at the real splash

            // special shot (mechanic SpecialVfx, played unscaled by tier at radius / 1.6): hex lattice at the real
            // radius + a column of data shards - on top of the warhead's own blast, so no second explosion here
            Layer column = Bits("Column", "Hex", QuCyan, QuWhite, 10, 0.2f, 0.6f, 0.6f, 0.2f, 0.32f, Emit.Disc, -3f);
            column.EmitRadius = 0.35f;
            Make("Quantum_Special", 16, 6,
                GroundRing(QuCyan, d, 0.45f, 0f, "Hex"),
                GroundRing(QuWhite, d * 0.55f, 0.35f, 0.08f, "Hex"),
                column);
        }

        // ---- OMEGA ANNIHILATOR: ultimate - converging charge rings, layered gold / cyan impact (splash 2 m)
        private static readonly Color OmGold = C(0xFFC23C), OmCyan = C(0x5CEBFF), OmWhite = C(0xFFF8E6);
        public const float OmegaRadius = 2f;

        private static void Omega()
        {
            for (int t = 1; t <= 3; t++)
            {
                Layer converge = AirRing(OmCyan, Tier(t, 1.6f, 1.9f, 2.2f), 0.12f, 0f, "Ring");
                converge.SizeStart = 1f;
                converge.SizeEnd = 0.15f; // rings collapse into the muzzle, then the flash
                var layers = new List<Layer>
                {
                    converge,
                    Flash(OmWhite, Tier(t, 1.2f, 1.4f, 1.6f), 0.1f),
                    Glow(OmGold, Tier(t, 1.3f, 1.5f, 1.8f), 0.16f),
                };
                layers[1].Delay = 0.08f;
                layers[2].Delay = 0.08f;
                if (t >= 2)
                {
                    Layer converge2 = AirRing(OmGold, Tier(t, 0f, 1.4f, 1.7f), 0.1f, 0.02f, "Hex");
                    converge2.SizeStart = 1f;
                    converge2.SizeEnd = 0.1f;
                    layers.Add(converge2);
                }

                if (t >= 3)
                {
                    Layer rays = Sparks(OmGold, OmWhite, 6, 5f, 8f, 0.12f, 0.16f, Emit.Cone);
                    rays.Delay = 0.08f;
                    layers.Add(rays);
                }

                MakeMuzzle("Omega_Charge" + t, layers.ToArray());
            }

            float d = OmegaRadius * 2f;
            Make("Omega_Impact", 32, 14,
                Flash(OmWhite, 1.3f, 0.09f),
                Glow(OmCyan, 1.4f, 0.18f),
                AirRing(OmGold, 1.4f, 0.2f, 0f, "Hex"),
                Sparks(OmWhite, OmGold, 8, 4f, 7f, 0.22f, 0.14f));
            Make("Omega_Blast", 24, 10,
                Flash(OmWhite, 2.2f, 0.12f),
                Glow(OmGold, 2.4f, 0.26f),
                GroundRing(OmGold, d, 0.35f, 0f, "Ring"),
                GroundRing(OmCyan, d * 0.75f, 0.3f, 0.06f, "Hex"),
                AirRing(OmCyan, 2.4f, 0.22f, 0.03f),
                Sparks(OmWhite, OmGold, 12, 5f, 9f, 0.3f, 0.16f, Emit.Hemisphere, 1.5f),
                Bits("Embers", "Glow", OmGold, OmCyan, 8, 1f, 2.5f, 0.6f, 0.12f, 0.2f, Emit.Hemisphere, -0.3f));
            Make("Omega_Accent", 24, 10, GroundRing(OmWhite, d, 0.4f, 0.1f, "Ring"), AirRing(OmGold, 3f, 0.25f, 0.05f, "RingSoft"));

            // special shot: gold rune at the real radius + a rising light pillar (the orb's own blast plays too)
            Layer pillar = Bits("Pillar", "Glow", OmWhite, OmGold, 14, 0.2f, 0.5f, 0.55f, 0.25f, 0.4f, Emit.Disc, -4f);
            pillar.EmitRadius = 0.3f;
            Layer rune = GroundRing(OmGold, d, 0.55f, 0f, "Rune");
            rune.SpinMin = rune.SpinMax = 90f;
            Make("Omega_Special", 16, 6, rune, GroundRing(OmCyan, d * 0.6f, 0.4f, 0.1f, "Hex"), pillar);
        }

        // ---- status visuals (looping while the real status lasts; the enemy melts them away on expiry)
        private static void Statuses()
        {
            Layer chill = Bits("ChillCrystals", "Shard", FrCore, FrMain, 0, 0.1f, 0.3f, 0.7f, 0.12f, 0.2f, Emit.Sphere, -0.2f);
            chill.Rate = 7f;
            chill.EmitRadius = 0.4f;
            chill.Local = true;
            chill.Orbital = 1.5f;
            Layer frostRing = GroundRing(FrMain, 1.2f, 0.9f, 0f, "Hex");
            frostRing.Rate = 1.4f;
            frostRing.Local = true;
            frostRing.SizeStart = 0.7f;
            Looping["Status_Chill"] = LoopingPrefab("Status_Chill", new[] { chill, frostRing });

            Layer deep = Bits("DeepChill", "Shard", CrWhite, CrTeal, 0, 0.1f, 0.3f, 0.8f, 0.14f, 0.24f, Emit.Sphere, -0.2f);
            deep.Rate = 7f;
            deep.EmitRadius = 0.45f;
            deep.Local = true;
            deep.Orbital = 1.2f;
            Looping["Status_DeepChill"] = LoopingPrefab("Status_DeepChill", new[] { deep });

            Layer soul = Bits("SoulWisps", "Wisp", PuGhost, PuViolet, 0, 0.2f, 0.5f, 0.8f, 0.2f, 0.3f, Emit.Disc, -0.8f, Draw.Upright);
            soul.Rate = 4f;
            soul.EmitRadius = 0.4f;
            soul.SpinMin = soul.SpinMax = 0f;
            Looping["Status_Soul"] = LoopingPrefab("Status_Soul", new[] { soul });

            Layer plasma = Bits("PlasmaMotes", "Glow", PlCyan, PlViolet, 0, 0.3f, 0.7f, 0.4f, 0.1f, 0.18f, Emit.Sphere);
            plasma.Rate = 9f;
            plasma.EmitRadius = 0.45f;
            Looping["Status_Plasma"] = LoopingPrefab("Status_Plasma", new[] { plasma });

            Layer shock = Bits("ShockArcs", "Bolt", TeWhite, TeCyan, 0, 0f, 0.2f, 0.09f, 0.35f, 0.55f, Emit.Sphere);
            shock.Rate = 22f;
            shock.EmitRadius = 0.4f;
            shock.SpinMin = shock.SpinMax = 0f;
            Looping["Status_Shock"] = LoopingPrefab("Status_Shock", new[] { shock });

            Layer spores = Bits("Spores", "Glow", BoGreen, BoPink, 0, 0.1f, 0.4f, 0.9f, 0.08f, 0.14f, Emit.Sphere, -0.3f);
            spores.Rate = 6f;
            spores.EmitRadius = 0.4f;
            Looping["Status_Spores"] = LoopingPrefab("Status_Spores", new[] { spores });
        }
    }
}
