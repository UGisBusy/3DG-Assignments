using System.Collections.Generic;
using UnityEngine;

namespace Mini3
{
    // Adapted from mini-2's EnvironmentBuilder (itself from mini-1).
    // On Play, places rocks and trees in loops:
    //   1. around every zone, in turn along its outline
    //   2. at random spots that keep clear of the zones, the landmarks (the mesa),
    //      the start area and each other
    public class EnvironmentBuilder : MonoBehaviour
    {
        [Header("Around the zones")]
        public float aroundSpacing = 3f;    // metres between objects along a zone's outline
        public float aroundMargin = 1.2f;   // distance outside the zone's edge
        public Vector2 aroundRockScale = new Vector2(1f, 1.8f);
        public Vector2 aroundTreeScale = new Vector2(1.2f, 1.8f);
        [Tooltip("Degrees left open behind the jump pad (its -forward side), as the way in.")]
        public float padOpening = 100f;

        [Header("Scattered")]
        public GameObject rockPrefab;
        public int rocks = 30;
        public Vector2 rockScale = new Vector2(1f, 2.5f);
        public float rockRadius = 0.4f;

        public GameObject treePrefab;
        public int trees = 25;
        public Vector2 treeScale = new Vector2(1.5f, 2.5f);
        public float treeRadius = 0.5f;

        [Header("Keep clear")]
        public float halfSize = 27f;                         // objects stay in [-halfSize, halfSize]
        public Vector2 keepClear = new Vector2(0f, -20f);    // the character's start spot (x, z)
        public float keepClearRadius = 6f;
        [Tooltip("Objects stay this far from every zone and landmark.")]
        public float zoneMargin = 2f;
        public Collider[] landmarks;                         // e.g. the mesa

        System.Random rng;
        readonly List<Vector3> occupied = new List<Vector3>(); // (x, z, radius) of placed objects
        readonly List<Bounds> keepOut = new List<Bounds>();    // zones and landmarks, grown by zoneMargin
        int placed;

        void Awake()
        {
            rng = new System.Random((int)System.DateTime.Now.Ticks);
            occupied.Add(new Vector3(keepClear.x, keepClear.y, keepClearRadius));

            var zones = FindObjectsByType<EffectZone>(FindObjectsSortMode.None);
            foreach (var zone in zones)
            {
                Surround(zone);
                keepOut.Add(ZoneBounds(zone));
            }
            if (landmarks != null)
                foreach (var c in landmarks)
                    if (c != null) keepOut.Add(c.bounds);
            for (int i = 0; i < keepOut.Count; i++)
            {
                Bounds b = keepOut[i];
                b.Expand(new Vector3(zoneMargin, 0f, zoneMargin) * 2f);
                keepOut[i] = b;
            }

            Scatter(rockPrefab, "Rocks", rocks, rockScale, rockRadius);
            Scatter(treePrefab, "Trees", trees, treeScale, treeRadius);
            Debug.Log($"[Mini3] EnvironmentBuilder placed {placed} objects in loops.");
        }

        // ---- 1. around the zones ----

        // Rocks and trees in turn along the zone's outline. The speed lane stays open at both ends.
        // The jump pad gets low rocks only (a tree could block the jump) and its back stays open.
        void Surround(EffectZone zone)
        {
            var parent = Group("Around " + zone.displayName);
            bool rocksOnly = zone.type == ZoneType.JumpPad;
            int n = 0;

            foreach (Vector2 local in Outline(zone))
            {
                int index = n++;
                Vector3 pos = zone.transform.TransformPoint(new Vector3(local.x, 0f, local.y));
                bool tree = !rocksOnly && index % 2 == 1;
                GameObject prefab = tree ? treePrefab : rockPrefab;
                if (prefab == null) continue;

                Vector2 range = tree ? aroundTreeScale : aroundRockScale;
                float scale = Rand(range.x, range.y);
                float radius = (tree ? treeRadius : rockRadius) * scale;
                if (!IsFree(pos, radius, false)) continue; // e.g. the outline of another zone is close

                Place(prefab, parent, $"{prefab.name}_{index:00}", pos, Rand(0f, 360f), scale);
                occupied.Add(new Vector3(pos.x, pos.z, radius));
            }
        }

        // Points in the zone's local XZ plane, about `aroundSpacing` apart along its outline.
        IEnumerable<Vector2> Outline(EffectZone zone)
        {
            if (zone.shape == ZoneShape.Round)
            {
                float r = zone.size.x * 0.5f + aroundMargin;
                int count = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * r / aroundSpacing));
                float opening = zone.type == ZoneType.JumpPad ? padOpening : 0f;
                for (int i = 0; i < count; i++)
                {
                    float a = i * 360f / count; // 0 = in front of the zone
                    if (Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < opening * 0.5f) continue;
                    yield return new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * r;
                }
                yield break;
            }

            float hx = zone.size.x * 0.5f + aroundMargin;
            float hz = zone.size.y * 0.5f + aroundMargin;
            // the two long sides (along local z) with their corners, then the two ends without corners
            foreach (var p in Line(new Vector2(-hx, -hz), new Vector2(-hx, hz), true)) yield return p;
            foreach (var p in Line(new Vector2(hx, -hz), new Vector2(hx, hz), true)) yield return p;
            if (zone.type == ZoneType.SpeedUp) yield break; // the lane is open at both ends
            foreach (var p in Line(new Vector2(-hx, hz), new Vector2(hx, hz), false)) yield return p;
            foreach (var p in Line(new Vector2(-hx, -hz), new Vector2(hx, -hz), false)) yield return p;
        }

        // Evenly spaced points from a to b, with or without the two end points.
        IEnumerable<Vector2> Line(Vector2 a, Vector2 b, bool withEnds)
        {
            int segments = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / aroundSpacing));
            for (int i = withEnds ? 0 : 1; i <= (withEnds ? segments : segments - 1); i++)
                yield return Vector2.Lerp(a, b, (float)i / segments);
        }

        // ---- 2. scattered ----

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

        bool IsFree(Vector3 pos, float radius, bool checkZones = true)
        {
            foreach (var o in occupied)
            {
                float dx = pos.x - o.x, dz = pos.z - o.y;
                if (dx * dx + dz * dz < (radius + o.z) * (radius + o.z)) return false;
            }
            if (!checkZones) return true;
            foreach (var b in keepOut)
            {
                // distance from the point to the box on the XZ plane
                float dx = Mathf.Max(b.min.x - pos.x, 0f, pos.x - b.max.x);
                float dz = Mathf.Max(b.min.z - pos.z, 0f, pos.z - b.max.z);
                if (dx * dx + dz * dz < radius * radius) return false;
            }
            return true;
        }

        // Footprint of a zone on the ground, as a world-space box (the zone may be rotated).
        static Bounds ZoneBounds(EffectZone zone)
        {
            Transform t = zone.transform;
            Vector2 h = zone.size * 0.5f;
            var b = new Bounds(t.position, Vector3.zero);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Encapsulate(t.TransformPoint(new Vector3(sx * h.x, 0f, sz * (zone.shape == ZoneShape.Round ? h.x : h.y))));
            return b;
        }

        void Place(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw, float scale)
        {
            var go = Instantiate(prefab, parent);
            go.name = name;
            Transform p = prefab.transform;
            go.transform.SetLocalPositionAndRotation(
                new Vector3(pos.x, p.localPosition.y * scale, pos.z),
                Quaternion.Euler(0f, yaw, 0f) * p.localRotation);
            go.transform.localScale = p.localScale * scale;
            placed++;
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
