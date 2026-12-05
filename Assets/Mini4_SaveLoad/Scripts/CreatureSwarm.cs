using System.Collections.Generic;
using UnityEngine;

namespace Mini4
{
    // Spawns the creatures and moves them with a small simulation of its own (not PhysX):
    // each creature walks straight at its own speed, and bounces off the room's walls and
    // off other creatures. The simulation runs in FixedUpdate with a fixed time step and uses
    // no random numbers and no Unity physics, so its next state depends only on the current
    // state. Loading a save therefore always plays out exactly the same way.
    public class CreatureSwarm : MonoBehaviour
    {
        [Tooltip("Floor area inside the main room's walls (x, z). The doorways are not part of it, so creatures never leave the room.")]
        public Rect room = new Rect(-9.75f, -9.75f, 19.5f, 19.5f);
        [Tooltip("Middle of the entrance doorway (x, z).")]
        public Vector2 entranceDoor = new Vector2(-10f, 0f);
        public PlayerMover player;
        public GameFlow flow;
        public Creature creaturePrefab;

        [Header("Spawning")]
        public int count = 40;
        public Vector2 speedRange = new Vector2(1.5f, 3.5f);
        [Tooltip("No creature spawns this close to the entrance doorway.")]
        public float doorClearance = 4f;
        public Color[] colors =
        {
            new Color(0.9f, 0.3f, 0.3f), new Color(0.6f, 0.35f, 0.9f), new Color(0.3f, 0.75f, 0.4f),
            new Color(0.95f, 0.6f, 0.2f), new Color(0.25f, 0.7f, 0.8f),
        };

        [Header("Simulation")]
        public float radius = 0.45f;          // creatures are circles on the floor
        public float stride = 0.7f;           // metres per step cycle (drawing only)
        public float bounceDuration = 0.25f;  // seconds the "Bouncing" action lasts

        public IReadOnlyList<Creature> Creatures => creatures;
        public int Step { get; private set; }             // simulation steps since the start
        public float SimTime => Step * Time.fixedDeltaTime;

        readonly List<Creature> creatures = new List<Creature>();

        // ---- spawning ----

        // New creatures at random spots that do not overlap. Only Restart calls this;
        // loading never uses random numbers.
        public void Spawn(int seed)
        {
            var rng = new System.Random(seed);
            Resize(count);
            Rect area = Inner();
            var placed = new List<Vector2>();

            for (int i = 0; i < creatures.Count; i++)
            {
                Vector2 p = Vector2.zero;
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    p = new Vector2(Lerp(rng, area.xMin, area.xMax), Lerp(rng, area.yMin, area.yMax));
                    if (Vector2.Distance(p, entranceDoor) < doorClearance) continue;
                    bool free = true;
                    foreach (var q in placed)
                        if ((p - q).sqrMagnitude < 4f * radius * radius) { free = false; break; }
                    if (free) break;
                }
                placed.Add(p);

                float angle = Lerp(rng, 0f, 2f * Mathf.PI);
                var c = creatures[i];
                c.Restore(new CreatureState
                {
                    position = p,
                    facing = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                    speed = Lerp(rng, speedRange.x, speedRange.y),
                    action = CreatureAction.Walking.ToString(),
                    walkPhase = Lerp(rng, 0f, 2f * Mathf.PI),
                });
            }
            Step = 0;
        }

        // Makes sure exactly n creatures exist (created in a loop from the prefab).
        void Resize(int n)
        {
            while (creatures.Count < n)
            {
                var c = Instantiate(creaturePrefab, transform);
                c.name = $"Creature_{creatures.Count:00}";
                c.SetColor(colors[creatures.Count % colors.Length]);
                creatures.Add(c);
            }
            while (creatures.Count > n)
            {
                Destroy(creatures[creatures.Count - 1].gameObject);
                creatures.RemoveAt(creatures.Count - 1);
            }
        }

        // ---- save / load ----

        public CreatureState[] Capture()
        {
            var states = new CreatureState[creatures.Count];
            for (int i = 0; i < states.Length; i++) states[i] = creatures[i].Capture();
            return states;
        }

        public void Restore(CreatureState[] states, int step)
        {
            Resize(states.Length);
            for (int i = 0; i < states.Length; i++) creatures[i].Restore(states[i]);
            Step = step;
        }

        // ---- simulation ----

        void FixedUpdate()
        {
            Tick(Time.fixedDeltaTime);
            if (player != null && flow != null && Touches(player.Position, player.Radius)) flow.PlayerCaught();
        }

        // One simulation step. Creatures are handled in list order, so the result is always the same.
        public void Tick(float dt)
        {
            Rect area = Inner();

            // 1. walk forward, and bounce off the walls
            foreach (var c in creatures)
            {
                c.previousPosition = c.position;
                c.position += c.facing * (c.speed * dt);
                c.walkPhase = Mathf.Repeat(c.walkPhase + c.speed * dt / stride * 2f * Mathf.PI, 2f * Mathf.PI);

                if (c.action == CreatureAction.Bouncing && (c.actionTime += dt) >= bounceDuration)
                    c.action = CreatureAction.Walking;

                bool hitWall = false;
                if (c.position.x < area.xMin) { c.position.x = area.xMin; c.facing.x = Mathf.Abs(c.facing.x); hitWall = true; }
                if (c.position.x > area.xMax) { c.position.x = area.xMax; c.facing.x = -Mathf.Abs(c.facing.x); hitWall = true; }
                if (c.position.y < area.yMin) { c.position.y = area.yMin; c.facing.y = Mathf.Abs(c.facing.y); hitWall = true; }
                if (c.position.y > area.yMax) { c.position.y = area.yMax; c.facing.y = -Mathf.Abs(c.facing.y); hitWall = true; }
                if (hitWall) StartBounce(c);
            }

            // 2. bounce off each other: every pair that overlaps is pushed apart, and a creature
            //    walking toward the other mirrors its direction about the line between them
            for (int i = 0; i < creatures.Count; i++)
            {
                for (int j = i + 1; j < creatures.Count; j++)
                {
                    Creature a = creatures[i], b = creatures[j];
                    Vector2 d = b.position - a.position;
                    float dist = d.magnitude;
                    if (dist >= 2f * radius || dist < 1e-5f) continue;

                    Vector2 n = d / dist; // from a to b
                    float push = (2f * radius - dist) * 0.5f;
                    a.position -= n * push;
                    b.position += n * push;

                    if (Vector2.Dot(a.facing, n) > 0f) { a.facing = Reflect(a.facing, n); StartBounce(a); }
                    if (Vector2.Dot(b.facing, n) < 0f) { b.facing = Reflect(b.facing, n); StartBounce(b); }
                }
            }

            // 3. a push may have moved a creature past a wall: keep everyone in the room
            foreach (var c in creatures)
            {
                c.position.x = Mathf.Clamp(c.position.x, area.xMin, area.xMax);
                c.position.y = Mathf.Clamp(c.position.y, area.yMin, area.yMax);
            }
            Step++;
        }

        void StartBounce(Creature c)
        {
            c.action = CreatureAction.Bouncing;
            c.actionTime = 0f;
        }

        static Vector2 Reflect(Vector2 v, Vector2 n) => (v - 2f * Vector2.Dot(v, n) * n).normalized;

        public bool Touches(Vector3 point, float otherRadius)
        {
            var p = new Vector2(point.x, point.z);
            float r = radius + otherRadius;
            foreach (var c in creatures)
                if ((c.position - p).sqrMagnitude < r * r) return true;
            return false;
        }

        // The room shrunk by the creature radius: where a creature's centre may be.
        Rect Inner() => Rect.MinMaxRect(room.xMin + radius, room.yMin + radius, room.xMax - radius, room.yMax - radius);

        // Scene view: the room area in white, the no-spawn circle at the entrance doorway in red.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(new Vector3(room.center.x, 0.05f, room.center.y), new Vector3(room.width, 0f, room.height));
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(new Vector3(entranceDoor.x, 0f, entranceDoor.y), doorClearance);
        }

        static float Lerp(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---- drawing ----

        void Update()
        {
            // how far this frame is between the last two steps, for smooth movement at any frame rate
            float alpha = Time.fixedDeltaTime > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
            foreach (var c in creatures) c.Draw(alpha, Time.deltaTime, bounceDuration);
        }
    }
}
