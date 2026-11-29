using System.Collections.Generic;
using UnityEngine;

namespace Mini3
{
    // Adapted from mini-2's EnvironmentBuilder (itself from mini-1).
    // On Play, places objects in loops:
    //   1. decorations around every zone: along both long sides of a lane, or in a ring
    //      around a round zone, or along all four sides of a box zone
    //   2. rocks and trees at random spots that keep clear of the zones, the landmarks,
    //      the start area and each other
    public class EnvironmentBuilder : MonoBehaviour
    {
        [System.Serializable]
        public class Decoration
        {
            public EffectZone zone;
            [Tooltip("Used in turn around the border.")]
            public GameObject[] prefabs;
            public float spacing = 2f;          // metres between objects along the border
            public float margin = 0.8f;         // distance outside the zone's edge
            public Vector2 scale = Vector2.one; // random scale range
            [Tooltip("Box zones: only the two long sides (a lane open at both ends).")]
            public bool longSidesOnly;
            [Tooltip("Round zones: leave this many degrees open behind the zone (its -forward side).")]
            public float openingAngle;
        }

        [Header("Around the zones")]
        public Decoration[] decorations;

        [Header("Scattered")]
        public GameObject rockPrefab;
        public int rocks = 20;
        public Vector2 rockScale = new Vector2(1f, 2.5f);
        public float rockRadius = 0.4f;

        public GameObject treePrefab;
        public int trees = 15;
        public Vector2 treeScale = new Vector2(1.5f, 2.5f);
        public float treeRadius = 0.5f;

        [Header("Keep clear")]
        public float halfSize = 26f;                         // scattered objects stay in [-halfSize, halfSize]
        public Vector2 keepClear = new Vector2(0f, -20f);    // the character's start spot (x, z)
        public float keepClearRadius = 6f;
        [Tooltip("Scattered objects stay this far from every zone and landmark.")]
        public float zoneMargin = 3f;
        public Collider[] landmarks;                         // e.g. the mesa

        System.Random rng;
        readonly List<Vector3> occupied = new List<Vector3>(); // (x, z, radius) of placed objects
        readonly List<Bounds> keepOut = new List<Bounds>();    // zones and landmarks, grown by zoneMargin
        public int PlacedCount { get; private set; }

        void Awake()
        {
            rng = new System.Random((int)System.DateTime.Now.Ticks);
            occupied.Add(new Vector3(keepClear.x, keepClear.y, keepClearRadius));

            foreach (var zone in FindObjectsByType<EffectZone>(FindObjectsSortMode.None))
                keepOut.Add(ZoneBounds(zone));
            if (landmarks != null)
                foreach (var c in landmarks)
                    if (c != null) keepOut.Add(c.bounds);
            for (int i = 0; i < keepOut.Count; i++)
            {
                Bounds b = keepOut[i];
                b.Expand(new Vector3(zoneMargin, 0f, zoneMargin) * 2f);
                keepOut[i] = b;
            }

            if (decorations != null)
                foreach (var d in decorations) Decorate(d);
            Scatter(rockPrefab, "Rocks", rocks, rockScale, rockRadius);
            Scatter(treePrefab, "Trees", trees, treeScale, treeRadius);
            Debug.Log($"[Mini3] EnvironmentBuilder placed {PlacedCount} objects in loops.");
        }

        // ---- 1. around the zones ----

        void Decorate(Decoration d)
        {
            if (d.zone == null || d.prefabs == null || d.prefabs.Length == 0) return;
            var parent = Group("Around " + d.zone.displayName);
            Transform z = d.zone.transform;
            int n = 0;

            foreach (Vector2 local in BorderPoints(d))
            {
                Vector3 pos = z.TransformPoint(new Vector3(local.x, 0f, local.y));
                var prefab = d.prefabs[n % d.prefabs.Length];
                float scale = Rand(d.scale.x, d.scale.y);
                Place(prefab, parent, $"{prefab.name}_{n:00}", pos, Rand(0f, 360f), scale);
                occupied.Add(new Vector3(pos.x, pos.z, 0.5f * scale));
                n++;
            }
        }

        // Points in the zone's local XZ plane, `spacing` apart along its outline.
        IEnumerable<Vector2> BorderPoints(Decoration d)
        {
            EffectZone zone = d.zone;
            if (zone.shape == ZoneShape.Round)
            {
                float r = zone.size.x * 0.5f + d.margin;
                int count = Mathf.Max(3, Mathf.RoundToInt(2f * Mathf.PI * r / d.spacing));
                for (int i = 0; i < count; i++)
                {
                    float a = i * 2f * Mathf.PI / count; // 0 = in front of the zone
                    float fromBack = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f));
                    if (fromBack < d.openingAngle * 0.5f) continue;
                    yield return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
                }
                yield break;
            }

            float hx = zone.size.x * 0.5f + d.margin;
            float hz = zone.size.y * 0.5f + d.margin;
            // the two long sides (along local z), then the two short ones
            foreach (var p in Line(new Vector2(-hx, -hz), new Vector2(-hx, hz), d.spacing)) yield return p;
            foreach (var p in Line(new Vector2(hx, -hz), new Vector2(hx, hz), d.spacing)) yield return p;
            if (d.longSidesOnly) yield break;
            // the corners were placed by the long sides
            foreach (var p in Line(new Vector2(-hx, hz), new Vector2(hx, hz), d.spacing, false, false)) yield return p;
            foreach (var p in Line(new Vector2(-hx, -hz), new Vector2(hx, -hz), d.spacing, false, false)) yield return p;
        }

        // Evenly spaced points from a to b (about `spacing` apart), with or without the two end points.
        static IEnumerable<Vector2> Line(Vector2 a, Vector2 b, float spacing, bool withStart = true, bool withEnd = true)
        {
            int segments = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / spacing));
            for (int i = withStart ? 0 : 1; i <= (withEnd ? segments : segments - 1); i++)
                yield return Vector2.Lerp(a, b, (float)i / segments);
        }

        // ---- 2. scattered rocks and trees ----

        void Scatter(GameObject prefab, string groupName, int count, Vector2 scaleRange, float radius)
        {
            if (prefab == null) return;
            var parent = Group(groupName);

            for (int i = 0; i < count; i++)
            {
                float scale = Rand(scaleRange.x, scaleRange.y);
                if (!FindFreeSpot(radius * scale, out Vector3 pos)) continue;
                Place(prefab, parent, $"{prefab.name}_{i:00}", pos, Rand(0f, 360f), scale);
            }
        }

        bool FindFreeSpot(float radius, out Vector3 pos)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                pos = new Vector3(Rand(-halfSize, halfSize), 0f, Rand(-halfSize, halfSize));
                if (!IsFree(pos, radius)) continue;

                occupied.Add(new Vector3(pos.x, pos.z, radius));
                return true;
            }
            pos = Vector3.zero;
            return false;
        }

        bool IsFree(Vector3 pos, float radius)
        {
            foreach (var o in occupied)
            {
                float dx = pos.x - o.x, dz = pos.z - o.y;
                if (dx * dx + dz * dz < (radius + o.z) * (radius + o.z)) return false;
            }
            foreach (var b in keepOut)
            {
                // distance from the point to the box on the XZ plane
                float dx = Mathf.Max(b.min.x - pos.x, 0f, pos.x - b.max.x);
                float dz = Mathf.Max(b.min.z - pos.z, 0f, pos.z - b.max.z);
                if (dx * dx + dz * dz < radius * radius) return false;
            }
            return true;
        }

        // ---- helpers ----

        static Bounds ZoneBounds(EffectZone zone)
        {
            // corners of the footprint in world space (the zone may be rotated)
            Transform t = zone.transform;
            Vector2 h = zone.size * 0.5f;
            var b = new Bounds(t.position, Vector3.zero);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Encapsulate(t.TransformPoint(new Vector3(sx * h.x, 0f, sz * (zone.shape == ZoneShape.Round ? h.x : h.y))));
            return b;
        }

        GameObject Place(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw, float scale)
        {
            var go = Instantiate(prefab, parent);
            go.name = name;
            Transform p = prefab.transform;
            go.transform.SetLocalPositionAndRotation(
                new Vector3(pos.x, p.localPosition.y * scale, pos.z),
                Quaternion.Euler(0f, yaw, 0f) * p.localRotation);
            go.transform.localScale = p.localScale * scale;
            PlacedCount++;
            return go;
        }

        float Rand(float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        // Scene view: start area in green, scattering area in white.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(new Vector3(keepClear.x, 0f, keepClear.y), keepClearRadius);
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(transform.position, new Vector3(halfSize, 0f, halfSize) * 2f);
        }
    }
}
