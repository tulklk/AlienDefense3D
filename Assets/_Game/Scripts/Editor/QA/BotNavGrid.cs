using System.Collections.Generic;
using AlienDefense.Common;
using AlienDefense.Player;
using UnityEngine;

namespace AlienDefense.EditorTools.QA
{
    /// <summary>Editor-only path finding for the QA bot's virtual joystick: an XZ grid over the play bounds where a cell is
    /// free when the game itself would let the UFO be there - outside every no-fly zone (PlayerNoFlyZone, the same test
    /// PlayerMovement uses) and not overlapping a solid collider at the UFO's flight height (its CharacterController collides
    /// with them). A* (8-neighbour) between cells. Reads the scene, changes nothing.</summary>
    internal sealed class BotNavGrid
    {
        private readonly float _cell;
        private readonly Vector3 _min;
        private readonly int _w, _h;
        private readonly bool[] _free;

        public int FreeCells { get; }

        public BotNavGrid(LevelBounds bounds, Transform ufo, float flightY, float radius, float cell = 1.5f)
        {
            _cell = cell;
            Vector3 lo = bounds != null ? bounds.ClampXZ(new Vector3(-1e5f, 0f, -1e5f)) : ufo.position - new Vector3(80, 0, 80);
            Vector3 hi = bounds != null ? bounds.ClampXZ(new Vector3(1e5f, 0f, 1e5f)) : ufo.position + new Vector3(80, 0, 80);
            _min = new Vector3(lo.x, flightY, lo.z);
            _w = Mathf.CeilToInt((hi.x - lo.x) / cell) + 1;
            _h = Mathf.CeilToInt((hi.z - lo.z) / cell) + 1;
            _free = new bool[_w * _h];
            var hits = new Collider[16];
            for (int z = 0; z < _h; z++)
            {
                for (int x = 0; x < _w; x++)
                {
                    Vector3 p = Center(x, z);
                    bool ok = !PlayerNoFlyZone.IsInside(p, radius * 0.5f);
                    if (ok)
                    {
                        int n = Physics.OverlapSphereNonAlloc(p, radius, hits, ~0, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < n; i++)
                        {
                            Collider c = hits[i];
                            // the same rule as the UFO's CharacterController: layers the physics matrix ignores never block it
                            if (c == null || c.transform.IsChildOf(ufo) || c is TerrainCollider || Physics.GetIgnoreLayerCollision(ufo.gameObject.layer, c.gameObject.layer)) continue;
                            ok = false;
                            break;
                        }
                    }

                    _free[z * _w + x] = ok;
                    if (ok) FreeCells++;
                }
            }
        }

        /// <summary>Marks the free cells within <paramref name="radius"/> of <paramref name="p"/> as blocked: something the grid
        /// cannot see stopped the UFO there (a slope its CharacterController cannot climb, an unmodelled blocker).</summary>
        public void Block(Vector3 p, float radius)
        {
            CellOf(p, out int cx, out int cz);
            int r = Mathf.CeilToInt(radius / _cell);
            for (int z = cz - r; z <= cz + r; z++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (!InGrid(x, z)) continue;
                Vector3 c = Center(x, z);
                if (new Vector2(c.x - p.x, c.z - p.z).magnitude <= radius) _free[z * _w + x] = false;
            }
        }

        public int Width => _w;
        public int Height => _h;

        private Vector3 Center(int x, int z) => new Vector3(_min.x + x * _cell, _min.y, _min.z + z * _cell);

        private bool InGrid(int x, int z) => x >= 0 && z >= 0 && x < _w && z < _h;

        private void CellOf(Vector3 p, out int x, out int z)
        {
            x = Mathf.Clamp(Mathf.RoundToInt((p.x - _min.x) / _cell), 0, _w - 1);
            z = Mathf.Clamp(Mathf.RoundToInt((p.z - _min.z) / _cell), 0, _h - 1);
        }

        /// <summary>The free cell nearest to <paramref name="p"/> within <paramref name="within"/> metres, or false.</summary>
        private bool NearestFree(Vector3 p, float within, out int bx, out int bz)
        {
            CellOf(p, out int cx, out int cz);
            int r = Mathf.CeilToInt(within / _cell);
            bx = bz = -1;
            float best = float.MaxValue;
            for (int z = cz - r; z <= cz + r; z++)
            {
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (!InGrid(x, z) || !_free[z * _w + x]) continue;
                    Vector3 c = Center(x, z);
                    float d = new Vector2(c.x - p.x, c.z - p.z).magnitude;
                    if (d <= within && d < best) { best = d; bx = x; bz = z; }
                }
            }

            return bx >= 0;
        }

        /// <summary>A* from <paramref name="from"/> to a free cell within <paramref name="goalRadius"/> of <paramref name="to"/>.
        /// Returns the waypoints (world XZ, flight height) or null when unreachable.</summary>
        public List<Vector3> Path(Vector3 from, Vector3 to, float goalRadius)
        {
            if (!NearestFree(from, 3f, out int sx, out int sz)) return null;
            if (!NearestFree(to, goalRadius, out int gx, out int gz)) return null;
            int start = sz * _w + sx, goal = gz * _w + gx;
            var g = new Dictionary<int, float> { [start] = 0f };
            var parent = new Dictionary<int, int>();
            var open = new SortedSet<(float f, int id)> { (H(sx, sz, gx, gz), start) };
            var closed = new HashSet<int>();
            while (open.Count > 0)
            {
                var cur = open.Min;
                open.Remove(cur);
                int id = cur.id;
                if (id == goal) break;
                if (!closed.Add(id)) continue;
                int x = id % _w, z = id / _w;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = x + dx, nz = z + dz;
                        if (!InGrid(nx, nz) || !_free[nz * _w + nx]) continue;
                        if (dx != 0 && dz != 0 && (!_free[z * _w + nx] || !_free[nz * _w + x])) continue; // no corner cutting
                        int nid = nz * _w + nx;
                        float ng = g[id] + (dx != 0 && dz != 0 ? 1.414f : 1f);
                        if (g.TryGetValue(nid, out float old) && old <= ng) continue;
                        g[nid] = ng;
                        parent[nid] = id;
                        open.Add((ng + H(nx, nz, gx, gz), nid));
                    }
                }
            }

            if (!g.ContainsKey(goal)) return null;
            var path = new List<Vector3>();
            for (int id = goal; ; id = parent[id])
            {
                path.Add(Center(id % _w, id / _w));
                if (id == start) break;
            }

            path.Reverse();
            return path;
        }

        private static float H(int x, int z, int gx, int gz)
        {
            int dx = Mathf.Abs(x - gx), dz = Mathf.Abs(z - gz);
            return dx + dz + (1.414f - 2f) * Mathf.Min(dx, dz);
        }
    }
}
