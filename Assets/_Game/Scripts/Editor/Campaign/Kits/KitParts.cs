using AlienDefense.EditorTools.TowerModels;
using UnityEngine;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Reusable architectural / mechanical details shared by every campaign kit. Each helper builds at the
    /// current ProcMesh transform; "on a wall" helpers face +Z with z = 0 on the wall surface.</summary>
    public static class KitParts
    {
        /// <summary>Framed window: border frame, recessed glass, optional mullions and a sill. Centre at origin.</summary>
        public static void Window(ProcMesh pm, Material frame, Material glass, float w, float h, int mullionsX = 1, int mullionsY = 0,
            bool sill = true, float frameWidth = 0.11f)
        {
            float d = 0.12f;
            using (pm.At(new Vector3(0f, 0f, -0.02f)))
            {
                pm.Box(glass, new Vector3(w - frameWidth, h - frameWidth, 0.06f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, s * (h - frameWidth) * 0.5f, d * 0.3f)))
                {
                    pm.BevelBox(frame, new Vector3(w + frameWidth, frameWidth, d), 0.025f);
                }

                using (pm.At(new Vector3(s * (w - frameWidth) * 0.5f, 0f, d * 0.3f)))
                {
                    pm.BevelBox(frame, new Vector3(frameWidth, h, d), 0.025f);
                }
            }

            for (int i = 1; i <= mullionsX; i++)
            {
                float x = -w * 0.5f + w * i / (mullionsX + 1f);
                using (pm.At(new Vector3(x, 0f, d * 0.15f)))
                {
                    pm.Box(frame, new Vector3(frameWidth * 0.55f, h - frameWidth, d * 0.6f));
                }
            }

            for (int i = 1; i <= mullionsY; i++)
            {
                float y = -h * 0.5f + h * i / (mullionsY + 1f);
                using (pm.At(new Vector3(0f, y, d * 0.15f)))
                {
                    pm.Box(frame, new Vector3(w - frameWidth, frameWidth * 0.55f, d * 0.6f));
                }
            }

            if (sill)
            {
                using (pm.At(new Vector3(0f, -h * 0.5f - 0.07f, 0.1f)))
                {
                    pm.BevelBox(frame, new Vector3(w + 0.3f, 0.1f, 0.26f), 0.03f);
                }
            }
        }

        /// <summary>Recessed door with frame, panel, small window and handle. Origin = bottom centre on the wall.</summary>
        public static void Door(ProcMesh pm, Material frame, Material panel, Material glass, Material metal, float w = 1.1f, float h = 2.3f)
        {
            using (pm.At(new Vector3(0f, h * 0.5f, -0.05f)))
            {
                pm.Box(panel, new Vector3(w, h, 0.08f));
            }

            using (pm.At(new Vector3(0f, h * 0.72f, 0.0f)))
            {
                pm.Box(glass, new Vector3(w * 0.55f, h * 0.28f, 0.04f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(s * (w * 0.5f + 0.07f), h * 0.5f + 0.04f, 0.04f)))
                {
                    pm.BevelBox(frame, new Vector3(0.14f, h + 0.08f, 0.16f), 0.03f);
                }
            }

            using (pm.At(new Vector3(0f, h + 0.1f, 0.05f)))
            {
                pm.BevelBox(frame, new Vector3(w + 0.42f, 0.2f, 0.2f), 0.04f);
            }

            using (pm.At(new Vector3(w * 0.32f, h * 0.48f, 0.02f)))
            {
                pm.Box(metal, new Vector3(0.06f, 0.18f, 0.06f));
            }

            // step
            using (pm.At(new Vector3(0f, 0.06f, 0.3f)))
            {
                pm.BevelBox(frame, new Vector3(w + 0.5f, 0.12f, 0.5f), 0.03f);
            }
        }

        /// <summary>Striped shop awning hanging forward from the wall. Origin = top edge centre on the wall.</summary>
        public static void Awning(ProcMesh pm, Material a, Material b, float width, float depth = 1.1f, int stripes = 7, float tilt = 22f)
        {
            float stripe = width / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float x = -width * 0.5f + stripe * (i + 0.5f);
                using (pm.At(new Vector3(x, 0f, 0f), new Vector3(tilt, 0f, 0f)))
                using (pm.At(new Vector3(0f, 0f, depth * 0.5f)))
                {
                    pm.Box(i % 2 == 0 ? a : b, new Vector3(stripe, 0.06f, depth));
                }
            }

            // scalloped valance along the front edge
            float drop = Mathf.Sin(tilt * Mathf.Deg2Rad) * depth;
            float reach = Mathf.Cos(tilt * Mathf.Deg2Rad) * depth;
            for (int i = 0; i < stripes; i++)
            {
                float x = -width * 0.5f + stripe * (i + 0.5f);
                using (pm.At(new Vector3(x, -drop - 0.12f, reach)))
                {
                    pm.Box(i % 2 == 0 ? a : b, new Vector3(stripe, 0.24f, 0.05f));
                }
            }

            // side brackets
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3[] arm = { new Vector3(s * width * 0.48f, -0.55f, 0f), new Vector3(s * width * 0.48f, -drop, reach) };
                pm.Tube(b, arm, 0.03f, 5);
            }
        }

        /// <summary>Shop sign: dark board, glowing "lettering" bars and a neon outline. Origin = centre on the wall.</summary>
        public static void NeonSign(ProcMesh pm, Material board, Material neon, Material letters, float w, float h, CampaignRandom random)
        {
            using (pm.At(new Vector3(0f, 0f, 0.08f)))
            {
                pm.BevelBox(board, new Vector3(w, h, 0.16f), 0.04f);
            }

            float t = 0.05f;
            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, s * (h * 0.5f - 0.06f), 0.18f)))
                {
                    pm.Box(neon, new Vector3(w - 0.12f, t, t));
                }

                using (pm.At(new Vector3(s * (w * 0.5f - 0.06f), 0f, 0.18f)))
                {
                    pm.Box(neon, new Vector3(t, h - 0.12f, t));
                }
            }

            // "letters": a row of glowing blocks of varied widths / heights (reads as text at gameplay distance)
            float x = -w * 0.5f + 0.25f;
            float end = w * 0.5f - 0.25f;
            while (x < end - 0.12f)
            {
                float lw = random.Range(0.12f, 0.32f);
                float lh = h * random.Range(0.35f, 0.55f);
                if (x + lw > end)
                {
                    break;
                }

                using (pm.At(new Vector3(x + lw * 0.5f, 0f, 0.19f)))
                {
                    pm.Box(letters, new Vector3(lw, lh, 0.05f));
                }

                x += lw + random.Range(0.06f, 0.16f);
            }
        }

        /// <summary>Vertical blade sign sticking out of a corner (Origin = top of its bracket on the wall, sign along +Z).</summary>
        public static void BladeSign(ProcMesh pm, Material frame, Material neon, Material panel, float height, float width = 0.7f)
        {
            using (pm.At(new Vector3(0f, -height * 0.5f, width * 0.5f + 0.15f)))
            {
                pm.BevelBox(panel, new Vector3(0.18f, height, width), 0.04f);
                foreach (float s in new[] { -1f, 1f })
                {
                    using (pm.At(new Vector3(s * 0.1f, 0f, 0f)))
                    {
                        pm.Box(neon, new Vector3(0.03f, height - 0.2f, width - 0.2f));
                    }
                }
            }

            foreach (float y in new[] { -0.15f, -height + 0.15f })
            {
                using (pm.At(new Vector3(0f, y, 0.1f)))
                {
                    pm.Box(frame, new Vector3(0.08f, 0.08f, 0.3f));
                }
            }
        }

        /// <summary>Railing along X (centred), posts every ~0.6 m. Origin = bottom centre.</summary>
        public static void Railing(ProcMesh pm, Material mat, float length, float height = 0.9f)
        {
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 0.6f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float x = -length * 0.5f + length * i / (posts - 1);
                using (pm.At(new Vector3(x, height * 0.5f, 0f)))
                {
                    pm.Box(mat, new Vector3(0.05f, height, 0.05f));
                }
            }

            using (pm.At(new Vector3(0f, height, 0f)))
            {
                pm.BevelBox(mat, new Vector3(length + 0.08f, 0.07f, 0.09f), 0.02f);
            }

            using (pm.At(new Vector3(0f, height * 0.45f, 0f)))
            {
                pm.Box(mat, new Vector3(length, 0.04f, 0.04f));
            }
        }

        /// <summary>Rooftop / wall air-conditioner unit (origin = bottom centre, front +Z).</summary>
        public static void ACUnit(ProcMesh pm, Material body, Material grille, float scale = 1f)
        {
            using (pm.At(Vector3.zero, Vector3.zero, Vector3.one * scale))
            {
                pm.BevelBlock(body, new Vector3(0.9f, 0.62f, 0.55f), 0.05f);
                using (pm.At(new Vector3(-0.12f, 0.31f, 0.28f), new Vector3(90f, 0f, 0f)))
                {
                    pm.Cylinder(grille, 0.22f, 0.22f, 0.03f, 10, false);
                }

                for (int i = 0; i < 4; i++)
                {
                    using (pm.At(new Vector3(0.3f, 0.15f + i * 0.1f, 0.28f)))
                    {
                        pm.Box(grille, new Vector3(0.18f, 0.03f, 0.02f));
                    }
                }
            }
        }

        /// <summary>Roof water tank on four legs (origin = roof level).</summary>
        public static void WaterTank(ProcMesh pm, Material tank, Material legs, float radius = 0.7f, float height = 1.2f)
        {
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                using (pm.At(new Vector3(x * radius * 0.6f, 0.35f, z * radius * 0.6f)))
                {
                    pm.Box(legs, new Vector3(0.1f, 0.7f, 0.1f));
                }
            }

            using (pm.At(new Vector3(0f, 0.7f, 0f)))
            {
                pm.Cylinder(tank, radius, radius, height, 12, false);
                using (pm.At(new Vector3(0f, height, 0f)))
                {
                    pm.Cylinder(tank, radius * 1.02f, radius * 0.25f, radius * 0.45f, 12, false);
                }

                foreach (float y in new[] { height * 0.25f, height * 0.75f })
                {
                    using (pm.At(new Vector3(0f, y, 0f)))
                    {
                        pm.Torus(legs, radius + 0.02f, 0.035f, 16, 4);
                    }
                }
            }
        }

        /// <summary>Vertical drain pipe with brackets (origin = bottom).</summary>
        public static void DrainPipe(ProcMesh pm, Material mat, float height)
        {
            pm.Cylinder(mat, 0.06f, 0.06f, height, 6, false);
            for (float y = 0.6f; y < height; y += 1.3f)
            {
                using (pm.At(new Vector3(0f, y, -0.05f)))
                {
                    pm.Box(mat, new Vector3(0.16f, 0.06f, 0.1f));
                }
            }

            using (pm.At(new Vector3(0f, height, 0f)))
            {
                pm.Cylinder(mat, 0.12f, 0.06f, 0.18f, 6, false);
            }
        }

        /// <summary>Alternating hazard stripes along X (origin = bottom centre).</summary>
        public static void HazardBand(ProcMesh pm, Material a, Material b, float length, float height, float depth, int count)
        {
            float seg = length / count;
            for (int i = 0; i < count; i++)
            {
                using (pm.At(new Vector3(-length * 0.5f + seg * (i + 0.5f), height * 0.5f, 0f)))
                {
                    pm.Box(i % 2 == 0 ? a : b, new Vector3(seg, height, depth));
                }
            }
        }

        /// <summary>Four walls of a rooftop parapet around a w x d roof (origin = roof level centre).</summary>
        public static void Parapet(ProcMesh pm, Material wall, Material cap, Material roof, float w, float d, float height = 0.5f, float thickness = 0.22f)
        {
            using (pm.At(new Vector3(0f, -0.02f, 0f)))
            {
                pm.Box(roof, new Vector3(w - thickness, 0.06f, d - thickness));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                using (pm.At(new Vector3(0f, 0f, s * (d - thickness) * 0.5f)))
                {
                    pm.BevelBlock(wall, new Vector3(w, height, thickness), 0.04f);
                    using (pm.At(new Vector3(0f, height, 0f)))
                    {
                        pm.BevelBlock(cap, new Vector3(w + 0.06f, 0.08f, thickness + 0.08f), 0.02f);
                    }
                }

                using (pm.At(new Vector3(s * (w - thickness) * 0.5f, 0f, 0f)))
                {
                    pm.BevelBlock(wall, new Vector3(thickness, height, d - thickness * 2f), 0.04f);
                    using (pm.At(new Vector3(0f, height, 0f)))
                    {
                        pm.BevelBlock(cap, new Vector3(thickness + 0.08f, 0.08f, d - thickness * 2f), 0.02f);
                    }
                }
            }
        }

        /// <summary>Simple stylised bush: three overlapping low-poly blobs (origin = ground).</summary>
        public static void Bush(ProcMesh pm, Material leaf, float size, CampaignRandom random)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + random.Range(0f, 1f);
                var offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * 0.28f;
                float r = size * random.Range(0.38f, 0.5f);
                using (pm.At(offset + Vector3.up * r * 0.8f, new Vector3(0f, random.Range(0f, 90f), 0f), new Vector3(1f, 0.85f, 1f)))
                {
                    pm.Sphere(leaf, r, 7, 5);
                }
            }
        }
    }
}
