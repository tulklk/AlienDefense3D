using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Everything that makes one campaign level (04-20) different: layout (routes, nodes, base, bounds),
    /// ground look, sky / lighting, environment dressing and gameplay data. CampaignLevelBuilder does the shared work
    /// (scene, terrain, paths, BuildNodes, wiring, catalog, validation) from these answers.
    /// World frame (same as Level 2 / 3): screen up = -X, screen right = +Z, enemies walk from -X toward the base at +X.</summary>
    public abstract class CampaignLevelRecipe
    {
        public abstract int Level { get; }
        public abstract string DisplayName { get; }
        public virtual int Seed => 20260000 + Level;

        public string LevelId => "level_" + Level.ToString("00");
        public string SceneName => "Level_" + Level.ToString("00");
        public string Folder => "Level" + Level.ToString("00");

        // ------------------------------------------------------------------ layout

        /// <summary>Control points (XZ) of each enemy route in walking order, spawn first, base target last.</summary>
        public abstract Vector2[][] Routes { get; }

        /// <summary>Route the final boss walks (index into Routes).</summary>
        public virtual int BossRoute => 0;

        public abstract Vector2 BaseTarget { get; }
        public abstract Vector2[] BuildNodes { get; }

        /// <summary>Optional name for build node <paramref name="index"/> (e.g. "BuildNode_Base_Left"); null = the
        /// default "BuildNode_NN".</summary>
        public virtual string BuildNodeName(int index) => null;

        /// <summary>Optional route name for the EnemyPath / spawn marker objects (e.g. "Lane_A_Coral"); null = Left / Right /
        /// Centre.</summary>
        public virtual string RouteName(int route) => null;

        /// <summary>Optional minimap line colour for route <paramref name="route"/>; null = the minimap's own path
        /// colour (route 0's graphic).</summary>
        public virtual Color? MinimapRouteColor(int route) => null;

        /// <summary>Playable area (LevelBounds): x = minX, y = minZ, width / height.</summary>
        public abstract Rect PlayBounds { get; }

        /// <summary>Terrain rectangle (origin x / z + size). Must cover PlayBounds with a margin.</summary>
        public abstract Rect TerrainRect { get; }

        public virtual float GroundY => 2f; // same as Level 2 / 3 so the base block keeps its heights
        public virtual float TerrainHeightRange => 30f;
        public virtual float RoadWidth => 4.4f;
        public virtual float LaneHalfWidth => 1.7f;

        /// <summary>Terrain splat (alphamap) resolution. 512 = ~0.45 m per texel on a 228 m terrain; a level whose road
        /// edges must stay crisp where lanes merge can ask for 1024 (4x the splat memory).</summary>
        public virtual int AlphamapResolution => 512;

        /// <summary>What the generated placeholder level-select preview looks at (until the real 2D art exists).</summary>
        public virtual Vector2 PreviewFocus => BaseTarget;

        /// <summary>Ground height in world units at p (default: flat ground).</summary>
        public virtual float Height(Vector2 p) => GroundY;

        // ------------------------------------------------------------------ ground

        public sealed class GroundLayer
        {
            public string Name;
            public Color A, B;
            public float Tile = 8f;
            public GroundPattern Pattern;
        }

        public enum GroundPattern
        {
            Noise,
            Asphalt,
            Tiles,
            Pavers,
            Grass,
            Rock,

            /// <summary>Pearl hex plates with dark seams (Level 05 transit corridors).</summary>
            Hex,

            /// <summary>Large uneven ancient paving slabs with dark joints and worn edges (Level 05 Atlantis roads).</summary>
            Flagstone,
        }

        public abstract GroundLayer[] Layers { get; }

        /// <summary>Fill weights (one per layer, need not sum to 1) for the ground at p. roadDistance = distance to
        /// the nearest enemy route centre line.</summary>
        public abstract void Splat(Vector2 p, float roadDistance, float[] weights);

        // ------------------------------------------------------------------ look

        public abstract LevelSkySetup.Look Look { get; }

        /// <summary>Adjust this level's own post profile (a copy of Level 3's).</summary>
        public virtual void Post(VolumeProfile profile)
        {
        }

        // ------------------------------------------------------------------ content

        /// <summary>Builds the kits and dresses the level (landmark, buildings, props, markings) through ctx.</summary>
        public abstract void Dress(CampaignContext ctx);

        /// <summary>Optional dressing AFTER the UFO Base HQ complex has been fitted into the finished map (the complex
        /// root "Complex" exists then) - e.g. a level-specific visual skin round the base. Default: nothing.</summary>
        public virtual void PostBase(CampaignContext ctx)
        {
        }

        /// <summary>Writes this level's gameplay data (definition multipliers, invasion, boss) - proposals from the
        /// approved blueprint, tuned by play tests later.</summary>
        public abstract void ConfigureData(CampaignData data);
    }

    /// <summary>The data assets of one level, already created (copied from Level 3's) and ready to edit.</summary>
    public sealed class CampaignData
    {
        public SerializedObject Definition;
        public SerializedObject Invasion;
        public SerializedObject BossEncounter;
        public SerializedObject BossDefinition;
        public SerializedObject EnergyScatter;
        public List<string> Report;

        public static Object Load(string path) => AssetDatabase.LoadAssetAtPath<Object>(path);
    }

    /// <summary>Placement services handed to a recipe while it dresses its level: ground height, road distance,
    /// occupancy (no overlaps), clearances around nodes / base / landmark, grouping and counting.</summary>
    public sealed class CampaignContext
    {
        public CampaignLevelRecipe Recipe;
        public Transform Root;
        public Terrain Terrain;
        public CampaignRandom Random;
        public List<List<Vector2>> RouteSamples;
        public List<string> Report;

        private readonly List<(Vector2 centre, float radius)> _occupied = new List<(Vector2, float)>();
        private readonly Dictionary<string, Transform> _groups = new Dictionary<string, Transform>();
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        public int AbsorbableCount;
        public int AbsorbableXp;
        public System.Func<Vector2, float> RoadDistance;

        public IReadOnlyDictionary<string, int> Counts => _counts;

        public float Ground(Vector2 p)
        {
            return Terrain.transform.position.y + Terrain.SampleHeight(new Vector3(p.x, 0f, p.y));
        }

        public Transform Group(string path)
        {
            if (_groups.TryGetValue(path, out Transform t))
            {
                return t;
            }

            Transform parent = Root;
            foreach (string part in path.Split('/'))
            {
                Transform child = parent.Find(part);
                if (child == null)
                {
                    child = new GameObject(part).transform;
                    child.SetParent(parent, false);
                }

                parent = child;
            }

            _groups[path] = parent;
            return parent;
        }

        public void Reserve(Vector2 centre, float radius)
        {
            _occupied.Add((centre, radius));
        }

        public bool IsFree(Vector2 centre, float radius)
        {
            foreach (var (c, r) in _occupied)
            {
                if ((c - centre).sqrMagnitude < (r + radius) * (r + radius))
                {
                    return false;
                }
            }

            return true;
        }

        public bool InsidePlay(Vector2 p, float margin = 0f)
        {
            Rect b = Recipe.PlayBounds;
            return p.x >= b.xMin + margin && p.x <= b.xMax - margin && p.y >= b.yMin + margin && p.y <= b.yMax - margin;
        }

        public bool InsideTerrain(Vector2 p, float margin = 0f)
        {
            Rect t = Recipe.TerrainRect;
            return p.x >= t.xMin + margin && p.x <= t.xMax - margin && p.y >= t.yMin + margin && p.y <= t.yMax - margin;
        }

        public float NodeDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (Vector2 n in Recipe.BuildNodes)
            {
                best = Mathf.Min(best, Vector2.Distance(n, p));
            }

            return best;
        }

        /// <summary>Instantiates a prefab (keeps the prefab link) on the ground at p, yaw degrees, under a group.
        /// Reserves its footprint when radius > 0.</summary>
        public GameObject Place(GameObject prefab, Vector2 p, float yaw, string group, float radius = 0f, float yOffset = 0f, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Group(group));
            go.transform.SetPositionAndRotation(new Vector3(p.x, Ground(p) + yOffset, p.y), Quaternion.Euler(0f, yaw, 0f));
            if (!Mathf.Approximately(scale, 1f))
            {
                go.transform.localScale = Vector3.one * scale;
            }

            if (radius > 0f)
            {
                Reserve(p, radius);
            }

            string key = prefab.name;
            _counts.TryGetValue(key, out int count);
            _counts[key] = count + 1;
            var absorbable = go.GetComponent<AlienDefense.Environment.TractorAbsorbableProp>();
            if (absorbable != null)
            {
                AbsorbableCount++;
                AbsorbableXp += new SerializedObject(absorbable).FindProperty("_experienceReward").intValue;
            }

            return go;
        }

        /// <summary>Places only if the footprint is free, off the roads, clear of nodes / base, inside the play area.</summary>
        public GameObject TryPlace(GameObject prefab, Vector2 p, float yaw, string group, float radius, float roadClearance,
            float nodeClearance = 3.2f, float baseClearance = 12f, float yOffset = 0f)
        {
            if (!InsideTerrain(p, 2f)
                || RoadDistance(p) < roadClearance + radius
                || NodeDistance(p) < nodeClearance + radius
                || Vector2.Distance(p, Recipe.BaseTarget) < baseClearance + radius
                || !IsFree(p, radius))
            {
                return null;
            }

            return Place(prefab, p, yaw, group, radius, yOffset);
        }

        /// <summary>Position, tangent and left normal at arc length s along a route (clamped).</summary>
        public (Vector2 point, Vector2 tangent, Vector2 left) AlongRoute(int route, float s)
        {
            List<Vector2> line = RouteSamples[route];
            float travelled = 0f;
            for (int i = 0; i < line.Count - 1; i++)
            {
                float len = Vector2.Distance(line[i], line[i + 1]);
                if (travelled + len >= s || i == line.Count - 2)
                {
                    float t = len > 1e-4f ? Mathf.Clamp01((s - travelled) / len) : 0f;
                    Vector2 tangent = (line[i + 1] - line[i]).normalized;
                    return (Vector2.Lerp(line[i], line[i + 1], t), tangent, new Vector2(-tangent.y, tangent.x));
                }

                travelled += len;
            }

            return (line[line.Count - 1], Vector2.right, Vector2.up);
        }

        public float RouteLength(int route)
        {
            List<Vector2> line = RouteSamples[route];
            float length = 0f;
            for (int i = 0; i < line.Count - 1; i++)
            {
                length += Vector2.Distance(line[i], line[i + 1]);
            }

            return length;
        }

        /// <summary>Yaw (degrees) that turns a model's +Z front toward direction d (XZ).</summary>
        public static float YawFacing(Vector2 d)
        {
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }
    }
}
