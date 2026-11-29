using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mini3
{
    // Moves the character with WASD / arrow keys, relative to the camera, using a CharacterController.
    // The zone under the character changes how it moves:
    //   SpeedUp / SlowDown  scale the walking speed (and mud makes it sink in),
    //   Ice                 lowers the grip, so speed changes slowly and the character slides,
    //   JumpPad             launches it into the air on a ballistic arc.
    // Zone values are blended over `zoneBlendTime` and velocity changes at a limited
    // acceleration, so the motion never snaps from one speed to another.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Transform cameraTransform;

        [Header("Walking")]
        public float walkSpeed = 3.5f;     // m/s on normal ground
        public float acceleration = 14f;   // m/s² with full grip
        public float turnSpeed = 720f;     // deg/s
        [Tooltip("Seconds for the speed multiplier to settle after entering or leaving a zone.")]
        public float zoneBlendTime = 0.2f;

        [Header("Air")]
        public float gravity = 20f;
        [Tooltip("Steering in the air, as a fraction of the ground acceleration.")]
        [Range(0f, 1f)] public float airControl = 0.25f;
        [Tooltip("Below this height the character is put back at the start.")]
        public float fallLimit = -10f;

        // Read by CharacterAnimator, PlayerEffects, FollowCamera and StatusHud.
        public Vector3 HorizontalVelocity => horizontal;
        public float VerticalSpeed => vertical;
        public bool IsGrounded { get; private set; }
        public bool HasInput { get; private set; }
        public float SpeedMultiplier { get; private set; } = 1f;
        public float Grip { get; private set; } = 1f;
        public float Sink { get; private set; }
        public EffectZone Zone => zones.Count > 0 ? zones[zones.Count - 1] : null; // the last one entered
        public EffectZone GroundZone => IsGrounded ? Zone : null;

        public event System.Action<float> Landed;          // fall speed in m/s
        public event System.Action<EffectZone> Launched;

        CharacterController controller;
        readonly List<EffectZone> zones = new List<EffectZone>();
        Vector3 horizontal; // m/s on the XZ plane
        float vertical;     // m/s, up is positive
        float launchLock;   // seconds before a jump pad can fire again
        Vector3 spawnPosition;
        Quaternion spawnRotation;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            var kb = Keyboard.current;
            if ((kb != null && kb.rKey.wasPressedThisFrame) || transform.position.y < fallLimit) Respawn();

            Vector3 input = ReadInput();
            HasInput = input.sqrMagnitude > 0.01f;
            EffectZone ground = GroundZone;

            // Blend toward the zone's values. Speed and grip keep their value in the air,
            // so a jump keeps the momentum it had on the ground.
            float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, zoneBlendTime));
            if (IsGrounded)
            {
                SpeedMultiplier = Mathf.Lerp(SpeedMultiplier, ground != null ? ground.speedMultiplier : 1f, k);
                Grip = Mathf.Lerp(Grip, ground != null ? ground.grip : 1f, k);
            }
            Sink = Mathf.Lerp(Sink, ground != null ? ground.sinkDepth : 0f, k);

            // Horizontal: accelerate toward the wanted velocity. Low grip means a slow change: sliding.
            if (IsGrounded)
            {
                Vector3 wanted = input * (walkSpeed * SpeedMultiplier);
                horizontal = Vector3.MoveTowards(horizontal, wanted, acceleration * Grip * dt);
            }
            else if (HasInput)
            {
                // in the air the keys only steer; the speed from the take-off is kept
                Vector3 wanted = input * Mathf.Max(walkSpeed * SpeedMultiplier, horizontal.magnitude);
                horizontal = Vector3.MoveTowards(horizontal, wanted, acceleration * airControl * dt);
            }

            // Face the key direction; with no keys (sliding on ice, flying) face the way it moves.
            Vector3 face = HasInput ? input : horizontal;
            if (face.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(face, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);
            }

            // Vertical: gravity, and the jump pad
            if (IsGrounded && vertical < 0f) vertical = -2f; // keeps the controller pressed on the ground
            vertical -= gravity * dt;

            launchLock -= dt;
            if (ground != null && ground.type == ZoneType.JumpPad && launchLock <= 0f) Launch(ground);

            // Move. Walls take away the velocity that pushes into them (OnControllerColliderHit).
            float fallSpeed = -vertical;
            CollisionFlags flags = controller.Move((horizontal + Vector3.up * vertical) * dt);
            if ((flags & CollisionFlags.Above) != 0 && vertical > 0f) vertical = 0f;

            bool wasGrounded = IsGrounded;
            IsGrounded = controller.isGrounded;
            if (IsGrounded && !wasGrounded) Landed?.Invoke(fallSpeed);
        }

        // Height from v² = 2gh, so the apex is `launchHeight` above the pad.
        void Launch(EffectZone pad)
        {
            vertical = Mathf.Sqrt(2f * gravity * pad.launchHeight);
            horizontal = pad.LaunchDirection * pad.launchSpeed;
            IsGrounded = false;
            launchLock = 0.3f;

            pad.OnLaunch(this);
            Launched?.Invoke(pad);
        }

        Vector3 ReadInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector3.zero;

            float x = 0f, z = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;

            Vector3 forward = Vector3.forward;
            if (cameraTransform != null)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
                forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            }
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return Vector3.ClampMagnitude(forward * z + right * x, 1f);
        }

        public void Respawn()
        {
            controller.enabled = false; // a CharacterController ignores position changes while enabled
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            controller.enabled = true;

            horizontal = Vector3.zero;
            vertical = 0f;
            SpeedMultiplier = Grip = 1f;
            foreach (var z in zones) z.OnExit(this);
            zones.Clear();
        }

        // Called by controller.Move for each surface it touches. Hitting a wall (not the ground)
        // removes the part of the velocity that points into it, so the character slides along
        // the wall and a slide on ice stops at an obstacle instead of pushing into it forever.
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.7f) return; // ground or a gentle slope
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (n.sqrMagnitude < 0.0001f) return;
            n.Normalize();
            float into = Vector3.Dot(horizontal, n);
            if (into < 0f) horizontal -= n * into;
        }

        // A CharacterController gets trigger messages without a Rigidbody.
        void OnTriggerEnter(Collider other)
        {
            var zone = other.GetComponentInParent<EffectZone>();
            if (zone == null || zones.Contains(zone)) return;
            zones.Add(zone);
            zone.OnEnter(this);
        }

        void OnTriggerExit(Collider other)
        {
            var zone = other.GetComponentInParent<EffectZone>();
            if (zone == null || !zones.Remove(zone)) return;
            zone.OnExit(this);
        }
    }
}
