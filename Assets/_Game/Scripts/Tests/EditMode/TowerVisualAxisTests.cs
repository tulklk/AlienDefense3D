using AlienDefense.Towers;
using NUnit.Framework;
using UnityEngine;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Turret axis correction must only turn around the vertical axis: a model whose front is -Z (all showcase /
    /// collection towers) was rolled upside down while aiming (turret and Quantum rockets hidden in the base).</summary>
    public class TowerVisualAxisTests
    {
        private static void AssertUpright(Quaternion q, string label)
        {
            Assert.That(Vector3.Dot(q * Vector3.up, Vector3.up), Is.GreaterThan(0.999f), label + ": up must stay up");
        }

        [Test]
        public void MinusZ_ModelStaysUpright_AndFacesTheTarget()
        {
            Quaternion correction = TowerVisual.AxisCorrection(Vector3.back);
            AssertUpright(correction, "correction");
            foreach (Vector3 dir in new[] { Vector3.forward, Vector3.right, Vector3.back, new Vector3(-1f, 0f, 1f).normalized })
            {
                Quaternion aim = Quaternion.LookRotation(dir, Vector3.up) * correction;
                AssertUpright(aim, "aim " + dir);
                Assert.That(Vector3.Dot(aim * Vector3.back, dir), Is.GreaterThan(0.999f), "model front points at the target " + dir);
            }
        }

        [Test]
        public void PlusZ_IsIdentity_SideAxesAreYawOnly()
        {
            Assert.That(Quaternion.Angle(TowerVisual.AxisCorrection(Vector3.forward), Quaternion.identity), Is.LessThan(0.01f));
            AssertUpright(TowerVisual.AxisCorrection(Vector3.right), "+X");
            AssertUpright(TowerVisual.AxisCorrection(Vector3.left), "-X");
            Quaternion aim = Quaternion.LookRotation(Vector3.forward, Vector3.up) * TowerVisual.AxisCorrection(Vector3.right);
            Assert.That(Vector3.Dot(aim * Vector3.right, Vector3.forward), Is.GreaterThan(0.999f));
        }
    }
}
