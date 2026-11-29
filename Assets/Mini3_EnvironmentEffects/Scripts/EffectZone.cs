using UnityEngine;

namespace Mini3
{
    public enum ZoneType { SpeedUp, SlowDown, JumpPad, Ice }
    public enum ZoneShape { Box, Round }

    // A trigger area on the ground that changes how the character moves while it stands inside.
    // PlayerController reads the movement values. This script plays the zone's burst, sound
    // and makes its lights pulse (a running wave, brighter while the character is inside).
    public class EffectZone : MonoBehaviour
    {
        public ZoneType type;
        public string displayName = "Zone";
        [Tooltip("Colour of the zone's label and of the HUD speed bar.")]
        public Color themeColor = Color.white;

        [Tooltip("Footprint on the ground, in metres (x, z). For a round zone, x is the diameter.")]
        public ZoneShape shape = ZoneShape.Box;
        public Vector2 size = new Vector2(4f, 4f);

        [Header("Movement")]
        [Tooltip("Walking speed is multiplied by this.")]
        public float speedMultiplier = 1f;
        [Tooltip("1 = normal grip. Lower values make speed changes slow, so the character slides (ice).")]
        [Range(0.02f, 1f)] public float grip = 1f;
        [Tooltip("How far the character sinks into the ground (mud).")]
        public float sinkDepth = 0f;

        [Header("Jump pad")]
        [Tooltip("Height of the jump above the pad, in metres.")]
        public float launchHeight = 6f;
        [Tooltip("Horizontal speed along this object's forward (blue) axis, in m/s.")]
        public float launchSpeed = 5f;

        [Header("Effects")]
        [Tooltip("Emits `burstCount` particles where the character enters (or, for a jump pad, takes off).")]
        public ParticleSystem enterBurst;
        public int burstCount = 30;
        public AudioSource audioSource;
        public AudioClip enterSound;
        [Range(0.3f, 3f)] public float soundPitch = 1f;
        [Tooltip("Colour of the spray from the character's feet while walking here. Alpha 0 = no spray.")]
        public Color footSprayColor = Color.clear;

        [Header("Lights")]
        [Tooltip("Emissive parts that pulse.")]
        public Renderer[] lights;
        [ColorUsage(false, true)] public Color lightColor = Color.cyan;
        public float pulseSpeed = 6f;     // radians per second
        [Tooltip("Phase delay per metre along the zone's forward axis. Non-zero makes a wave that runs forward.")]
        public float pulseOffset = 0.7f;
        public float pulseMin = 0.3f;
        public float pulseMax = 2f;
        public float activeBoost = 1.5f;  // extra brightness while the character is inside

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;
        float[] lightDistance; // of each light along the forward axis
        int inside;   // characters standing in the zone
        float active; // 0..1, fades in / out

        public Vector3 LaunchDirection => transform.forward;

        // Shown on the HUD.
        public string Describe()
        {
            switch (type)
            {
                case ZoneType.SpeedUp: return $"speed x{speedMultiplier:0.0#}";
                case ZoneType.SlowDown: return $"speed x{speedMultiplier:0.0#}, sinks {sinkDepth:0.0#} m";
                case ZoneType.Ice: return $"grip {grip * 100f:0}%, speed x{speedMultiplier:0.0#}";
                case ZoneType.JumpPad: return $"launch {launchHeight:0.#} m up, {launchSpeed:0.#} m/s forward";
            }
            return "";
        }

        public void OnEnter(PlayerController player)
        {
            inside++;
            if (type != ZoneType.JumpPad) PlayEffects(player.transform.position); // the pad plays them on launch
        }

        public void OnExit(PlayerController player)
        {
            inside = Mathf.Max(0, inside - 1);
        }

        public void OnLaunch(PlayerController player)
        {
            PlayEffects(player.transform.position);
        }

        void PlayEffects(Vector3 at)
        {
            if (enterBurst != null)
            {
                // the burst simulates in world space, so it can be moved to the character each time.
                // Emit (not Play) so a quick second entry still gets its own burst.
                Vector3 p = enterBurst.transform.position;
                enterBurst.transform.position = new Vector3(at.x, p.y, at.z);
                enterBurst.Emit(burstCount);
            }
            if (audioSource != null && enterSound != null)
            {
                audioSource.pitch = soundPitch;
                audioSource.PlayOneShot(enterSound);
            }
        }

        void Update()
        {
            if (lights == null || lights.Length == 0) return;
            if (block == null)
            {
                block = new MaterialPropertyBlock();
                lightDistance = new float[lights.Length];
                for (int i = 0; i < lights.Length; i++)
                    if (lights[i] != null)
                        lightDistance[i] = Vector3.Dot(lights[i].transform.position - transform.position, transform.forward);
            }

            active = Mathf.MoveTowards(active, inside > 0 ? 1f : 0f, 3f * Time.deltaTime);
            float boost = 1f + active * activeBoost;

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                float s = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed - lightDistance[i] * pulseOffset);
                block.SetColor(EmissionId, lightColor * (Mathf.Lerp(pulseMin, pulseMax, s) * boost));
                lights[i].SetPropertyBlock(block);
            }
        }

        // Scene view: footprint in yellow, launch direction in orange.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            if (shape == ZoneShape.Box)
                Gizmos.DrawWireCube(Vector3.up * 0.05f, new Vector3(size.x, 0.1f, size.y));
            else
                Gizmos.DrawWireSphere(Vector3.zero, size.x * 0.5f);
            Gizmos.matrix = Matrix4x4.identity;

            if (type == ZoneType.JumpPad)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f);
                Gizmos.DrawLine(transform.position, transform.position + (LaunchDirection * launchSpeed + Vector3.up * launchHeight));
            }
        }
    }
}
