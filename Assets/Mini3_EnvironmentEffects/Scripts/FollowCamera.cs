using UnityEngine;
using UnityEngine.InputSystem;

namespace Mini3
{
    // Third-person camera that orbits around the character.
    // Right mouse drag or Q / E turns it, the scroll wheel zooms.
    // The field of view widens while the character is sped up, so a boost feels faster.
    [RequireComponent(typeof(Camera))]
    public class FollowCamera : MonoBehaviour
    {
        public PlayerController target;

        [Header("Orbit")]
        public float yaw = 0f;
        public float pitch = 30f;
        public Vector2 pitchRange = new Vector2(8f, 75f);
        public float distance = 11f;
        public Vector2 distanceRange = new Vector2(5f, 24f);
        public float lookHeight = 1.2f;       // aims at the chest, not the feet
        public float mouseSensitivity = 0.2f; // degrees per pixel
        public float keyTurnSpeed = 100f;     // degrees per second for Q / E
        public float followTime = 0.12f;      // smoothing of the follow, in seconds

        [Header("Speed feel")]
        public float baseFov = 55f;
        public float boostFov = 70f;
        [Tooltip("Speed multiplier that gives the full boost field of view.")]
        public float boostAtMultiplier = 2.5f;

        Camera cam;
        Vector3 focus, focusVelocity;

        void Start()
        {
            cam = GetComponent<Camera>();
            if (target != null) focus = target.transform.position + Vector3.up * lookHeight;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    yaw += d.x * mouseSensitivity;
                    pitch -= d.y * mouseSensitivity;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) distance *= scroll > 0f ? 0.9f : 1.1f;
            }
            if (kb != null)
            {
                if (kb.qKey.isPressed) yaw -= keyTurnSpeed * dt;
                if (kb.eKey.isPressed) yaw += keyTurnSpeed * dt;
            }
            pitch = Mathf.Clamp(pitch, pitchRange.x, pitchRange.y);
            distance = Mathf.Clamp(distance, distanceRange.x, distanceRange.y);

            focus = Vector3.SmoothDamp(focus, target.transform.position + Vector3.up * lookHeight, ref focusVelocity, followTime);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(focus - rot * Vector3.forward * distance, rot);

            float boost = Mathf.InverseLerp(1f, boostAtMultiplier, target.SpeedMultiplier);
            float fov = Mathf.Lerp(baseFov, boostFov, boost);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-4f * dt));
        }
    }
}
