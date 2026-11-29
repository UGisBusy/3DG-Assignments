using UnityEngine;

namespace Mini3
{
    // Particle effects that follow the character.
    //   speedTrail  : glowing streaks left behind while the speed multiplier is high (boost lane)
    //   footSpray   : spray from the feet while walking in a zone that has a spray colour (mud, ice)
    //   landingDust : a ring of dust when the character lands after a jump or a fall
    // Trail and spray use "rate over distance", so they emit more the faster the character moves.
    public class PlayerEffects : MonoBehaviour
    {
        public PlayerController player;

        [Header("Speed trail")]
        public ParticleSystem speedTrail;
        [Tooltip("The trail shows from this speed multiplier.")]
        public float trailFromMultiplier = 1.6f;
        public float trailPerMetre = 8f;

        [Header("Foot spray")]
        public ParticleSystem footSpray;
        public float sprayPerMetre = 10f;

        [Header("Landing")]
        public ParticleSystem landingDust;
        [Tooltip("Particles for a landing at 15 m/s; softer landings emit fewer.")]
        public int dustCount = 40;
        public AudioSource audioSource;
        public AudioClip landSound;

        void Awake()
        {
            if (player == null) player = GetComponent<PlayerController>();
        }

        void OnEnable() { if (player != null) player.Landed += OnLanded; }
        void OnDisable() { if (player != null) player.Landed -= OnLanded; }

        void Update()
        {
            if (speedTrail != null)
            {
                var e = speedTrail.emission;
                e.rateOverDistanceMultiplier = player.SpeedMultiplier >= trailFromMultiplier ? trailPerMetre : 0f;
            }

            if (footSpray != null)
            {
                EffectZone zone = player.GroundZone;
                bool spray = zone != null && zone.footSprayColor.a > 0f;
                var e = footSpray.emission;
                e.rateOverDistanceMultiplier = spray ? sprayPerMetre : 0f;
                if (spray)
                {
                    var main = footSpray.main;
                    main.startColor = zone.footSprayColor;
                }
            }
        }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < 4f) return; // ordinary steps off small bumps
            float strength = Mathf.Clamp01(fallSpeed / 15f);

            if (landingDust != null) landingDust.Emit(Mathf.Max(6, Mathf.RoundToInt(dustCount * strength)));
            if (audioSource != null && landSound != null) audioSource.PlayOneShot(landSound, Mathf.Lerp(0.3f, 1f, strength));
        }
    }
}
