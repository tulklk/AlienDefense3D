using System.Collections.Generic;
using AlienDefense.UI.Social;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Premium Avatar Animation V2: avatars 01-10 static, 11-20 one unique character profile each; the motion is per part (blink
    /// only around the eyes, rigid head, fixed picture border) and the per-frame path allocates nothing.</summary>
    public class AvatarAnimationV2Tests
    {
        private const string FxPath = "Assets/_Game/Data/Social/CosmeticFx.asset";
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _created) if (go != null) Object.DestroyImmediate(go);
            _created.Clear();
        }

        private static CosmeticFxLibrary Fx()
        {
            var fx = AssetDatabase.LoadAssetAtPath<CosmeticFxLibrary>(FxPath);
            Assert.IsNotNull(fx, "CosmeticFx.asset missing");
            Assert.IsNotNull(fx.Characters, "CosmeticFx.asset has no character library (run AlienDefense/Cosmetics/7)");
            return fx;
        }

        private AvatarCharacterAnimator Make(string id, AvatarCharacterAnimator.Quality quality = AvatarCharacterAnimator.Quality.Full)
        {
            CosmeticFxLibrary fx = Fx();
            var go = new GameObject("AvatarAnimTest", typeof(RectTransform), typeof(Image));
            _created.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(256f, 256f);
            var anim = go.AddComponent<AvatarCharacterAnimator>();
            anim.Play(fx.Characters.Find(id), fx, quality, true);
            return anim;
        }

        [Test]
        public void Avatars01To10_HaveNoProfile_11To20_HaveUniqueProfiles()
        {
            AvatarAnimationLibrary lib = Fx().Characters;
            var descriptions = new HashSet<string>();
            for (int n = 1; n <= 20; n++)
            {
                string id = "a_" + n.ToString("000");
                AvatarAnimationProfile p = lib.Find(id);
                if (n <= 10)
                {
                    Assert.IsNull(p, id + " must be fully static (no character profile)");
                    continue;
                }

                Assert.IsNotNull(p, id + " has no character profile");
                Assert.AreNotEqual(AvatarSignature.None, p.Signature, id + " needs a signature move");
                Assert.IsTrue(descriptions.Add(p.Description), id + " profile is not unique");
                Assert.Less(p.NeckPivot.y, p.HeadCenter.y, id + " neck pivot must be below the head centre");
                foreach (AvatarEye e in p.Eyes) Assert.IsTrue(e.Radius.x > 0f && e.Radius.y > 0f && In01(e.Center), id + " eye out of range");
                foreach (AvatarSwayPart s in p.Parts) Assert.IsTrue(In01(s.Anchor) && In01(s.Tip), id + " part out of range");
                foreach (AvatarGlow g in p.Glows) Assert.IsTrue(In01(g.Center) && g.Eye < p.Eyes.Count, id + " glow out of range");
            }

            Assert.AreEqual(10, lib.Profiles.Count);
        }

        private static bool In01(Vector2 v) => v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;

        [Test]
        public void RarityScalesIntensity_MythicRichestThanEpic()
        {
            AvatarAnimationLibrary lib = Fx().Characters;
            for (int n = 11; n <= 20; n++)
            {
                AvatarAnimationProfile p = lib.Find("a_" + n.ToString("000"));
                int expected = n <= 15 ? 1 : n <= 18 ? 2 : 3;
                Assert.AreEqual(expected, p.Intensity, p.Id);
                int moves = 0;
                for (int b = 1; b <= 128; b <<= 1) if (((int)p.Signature & b) != 0) moves++;
                Assert.GreaterOrEqual(moves, expected, p.Id + " signature should combine at least as many moves as its tier");
            }
        }

        [Test]
        public void PictureBorder_NeverMoves()
        {
            for (int n = 11; n <= 20; n++)
            {
                AvatarCharacterAnimator a = Make("a_" + n.ToString("000"));
                for (int k = 0; k < 4; k++)
                {
                    a.QaPose(k * 1.3f, k % 2 == 0, k == 3 ? 0.4f : -1f);
                    for (int i = 0; i <= 20; i++)
                    {
                        float t = i / 20f;
                        AssertSame(a, t, 0f);
                        AssertSame(a, t, 1f);
                        AssertSame(a, 0f, t);
                        AssertSame(a, 1f, t);
                    }
                }
            }
        }

        private static void AssertSame(AvatarCharacterAnimator a, float u, float v)
        {
            Vector2 d = a.Displace(u, v);
            Assert.AreEqual(u, d.x, 1e-5f, a.Profile.Id + " border moved at " + u + "," + v);
            Assert.AreEqual(v, d.y, 1e-5f, a.Profile.Id + " border moved at " + u + "," + v);
        }

        [Test]
        public void Head_IsRigid_NeverStretched()
        {
            for (int n = 11; n <= 20; n++)
            {
                AvatarCharacterAnimator a = Make("a_" + n.ToString("000"));
                AvatarAnimationProfile p = a.Profile;
                var pts = new[]
                {
                    p.HeadCenter + new Vector2(-0.35f * p.HeadRadius.x, 0.3f * p.HeadRadius.y),
                    p.HeadCenter + new Vector2(0.35f * p.HeadRadius.x, 0.3f * p.HeadRadius.y),
                    p.HeadCenter + new Vector2(0f, -0.2f * p.HeadRadius.y)
                };
                a.QaPose(p.TiltPeriod * 0.25f, false, -1f); // idle tilt at its peak, no blink / signature
                for (int i = 0; i < pts.Length; i++)
                {
                    for (int j = i + 1; j < pts.Length; j++)
                    {
                        if (InPart(p, pts[i]) || InPart(p, pts[j])) continue;
                        float rest = Vector2.Distance(pts[i], pts[j]);
                        float moved = Vector2.Distance(a.Displace(pts[i].x, pts[i].y), a.Displace(pts[j].x, pts[j].y));
                        Assert.AreEqual(rest, moved, 2e-4f, p.Id + " head stretched");
                    }
                }

                Vector2 c = a.Displace(p.HeadCenter.x, p.HeadCenter.y);
                Assert.Greater((c - p.HeadCenter).magnitude, 1e-4f, p.Id + " head does not move at all");
            }
        }

        private static bool InPart(AvatarAnimationProfile p, Vector2 pt)
        {
            // same band as the animator: from the anchor to past the tip, within the part width (+ falloff)
            foreach (AvatarSwayPart s in p.Parts)
            {
                Vector2 axis = s.Tip - s.Anchor;
                float len = axis.magnitude;
                Vector2 dir = axis / len, r = pt - s.Anchor;
                float along = Vector2.Dot(r, dir) / len, perp = Mathf.Abs(r.x * dir.y - r.y * dir.x);
                if (along > 0f && along < 1.5f && perp < s.Width * 1.1f) return true;
            }

            return false;
        }

        [Test]
        public void Blink_MovesOnlyTheEyeRegions()
        {
            for (int n = 11; n <= 20; n++)
            {
                AvatarCharacterAnimator a = Make("a_" + n.ToString("000"));
                AvatarAnimationProfile p = a.Profile;
                bool anyMoved = false;
                for (int yi = 0; yi <= 40; yi++)
                {
                    for (int xi = 0; xi <= 40; xi++)
                    {
                        float u = xi / 40f, v = yi / 40f;
                        a.QaPose(1f, false, -1f);
                        Vector2 open = a.Displace(u, v);
                        a.QaPose(1f, true, -1f);
                        Vector2 shut = a.Displace(u, v);
                        if ((open - shut).sqrMagnitude < 1e-10f) continue;
                        anyMoved = true;
                        bool nearEye = false;
                        foreach (AvatarEye e in p.Eyes)
                        {
                            float dx = (u - e.Center.x) / e.Radius.x, dy = (v - e.Center.y) / e.Radius.y;
                            if (dx * dx + dy * dy < 1.5f * 1.5f) nearEye = true;
                        }

                        Assert.IsTrue(nearEye, p.Id + " blink moved a point outside the eyes at " + u + "," + v);
                    }
                }

                Assert.AreEqual(p.Eyes.Count > 0, anyMoved, p.Id + (p.Eyes.Count > 0 ? " eyes do not blink" : " has no eyes but something blinked"));
            }
        }

        [Test]
        public void PerFramePath_AllocatesNothing()
        {
            AvatarCharacterAnimator a = Make("a_020");
            var vh = new VertexHelper();
            void Frame(int i)
            {
                a.QaPose(i * 0.016f, i % 20 < 3, i % 50 < 10 ? (i % 50) / 10f : -1f);
                vh.Clear();
                vh.AddVert(new Vector3(-128f, -128f), Color.white, new Vector2(0f, 0f));
                vh.AddVert(new Vector3(-128f, 128f), Color.white, new Vector2(0f, 1f));
                vh.AddVert(new Vector3(128f, 128f), Color.white, new Vector2(1f, 1f));
                vh.AddVert(new Vector3(128f, -128f), Color.white, new Vector2(1f, 0f));
                vh.AddTriangle(0, 1, 2);
                vh.AddTriangle(2, 3, 0);
                a.ModifyMesh(vh);
                a.QaOverlays();
            }

            for (int i = 0; i < 60; i++) Frame(i); // warm-up (list capacities)
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 60; i < 360; i++) Frame(i);
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Greater(vh.currentVertCount, 4, "the mesh was not subdivided");
            vh.Dispose();
            Assert.AreEqual(0, allocated, "per-frame animation path allocated " + allocated + " bytes over 300 frames");
        }

        [Test]
        public void LiteQuality_IsCheaperThanFull()
        {
            AvatarCharacterAnimator full = Make("a_018");
            AvatarCharacterAnimator lite = Make("a_018", AvatarCharacterAnimator.Quality.Lite);
            Assert.Less(lite.VertexCount, full.VertexCount * 0.6f);
        }

        [Test]
        public void StopAndNullProfile_RestoreStaticArt()
        {
            AvatarCharacterAnimator a = Make("a_014");
            Assert.IsTrue(a.IsAnimating);
            a.Stop();
            Assert.IsFalse(a.IsAnimating);
            a.Play(null, Fx(), AvatarCharacterAnimator.Quality.Full, true);
            Assert.IsNull(a.Profile);
        }
    }
}
