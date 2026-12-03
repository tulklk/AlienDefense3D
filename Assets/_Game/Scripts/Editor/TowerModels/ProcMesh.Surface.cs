using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.EditorTools.TowerModels
{
    public sealed partial class ProcMesh
    {
        /// <summary>A thick plate over any parametric surface f(u, v), u and v in 0..1: front face, back face pushed
        /// <paramref name="thickness"/> along the inverted normal, and the four rim strips. The front normal is
        /// cross(dP/du, dP/dv) - pass <paramref name="flip"/> when the parametrisation runs the other way. Used for
        /// armour plates that hug a body (the boss redesign samples the body surface into f).</summary>
        public void Surface(Material material, Func<float, float, Vector3> f, int nu, int nv, float thickness, bool flip = false)
        {
            List<int> list = Sub(material);
            var p = new Vector3[nu + 1, nv + 1];
            var n = new Vector3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    p[i, j] = f(i / (float)nu, j / (float)nv);
                }
            }

            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    Vector3 du = p[Mathf.Min(i + 1, nu), j] - p[Mathf.Max(i - 1, 0), j];
                    Vector3 dv = p[i, Mathf.Min(j + 1, nv)] - p[i, Mathf.Max(j - 1, 0)];
                    Vector3 normal = Vector3.Cross(du, dv);
                    if (flip)
                    {
                        normal = -normal;
                    }

                    n[i, j] = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.forward;
                }
            }

            int front = _vertices.Count;
            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    V(p[i, j], n[i, j], new Vector2(i / (float)nu, j / (float)nv));
                }
            }

            int back = _vertices.Count;
            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    V(p[i, j] - n[i, j] * thickness, -n[i, j], new Vector2(i / (float)nu, j / (float)nv));
                }
            }

            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    int a = i * (nv + 1) + j;
                    int b = (i + 1) * (nv + 1) + j;
                    Quad(list, front + a, front + b, front + b + 1, front + a + 1);
                    Quad(list, back + a, back + a + 1, back + b + 1, back + b);
                }
            }

            // rims: walk the border, each edge gets its own outward-facing quad
            var border = new List<Vector2Int>();
            for (int i = 0; i < nu; i++) border.Add(new Vector2Int(i, 0));
            for (int j = 0; j < nv; j++) border.Add(new Vector2Int(nu, j));
            for (int i = nu; i > 0; i--) border.Add(new Vector2Int(i, nv));
            for (int j = nv; j > 0; j--) border.Add(new Vector2Int(0, j));
            Vector3 centre = p[nu / 2, nv / 2];
            for (int k = 0; k < border.Count; k++)
            {
                Vector2Int c0 = border[k], c1 = border[(k + 1) % border.Count];
                Vector3 a0 = p[c0.x, c0.y], a1 = p[c1.x, c1.y];
                Vector3 b0 = a0 - n[c0.x, c0.y] * thickness, b1 = a1 - n[c1.x, c1.y] * thickness;
                Vector3 edge = a1 - a0;
                Vector3 outward = Vector3.Cross(edge, n[c0.x, c0.y]);
                if (Vector3.Dot(outward, (a0 + a1) * 0.5f - centre) < 0f)
                {
                    outward = -outward;
                }

                outward = outward.sqrMagnitude > 1e-12f ? outward.normalized : Vector3.up;
                int q0 = V(a0, outward, Vector2.zero), q1 = V(a1, outward, Vector2.right);
                int q2 = V(b1, outward, Vector2.one), q3 = V(b0, outward, Vector2.up);
                Quad(list, q0, q1, q2, q3);
            }
        }
    }
}
