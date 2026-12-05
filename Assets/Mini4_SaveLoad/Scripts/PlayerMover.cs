using UnityEngine;
using UnityEngine.InputSystem;

namespace Mini4
{
    public enum PlayerAction { Idle, Walking }

    // WASD / arrow keys move the character on the floor (the camera is fixed and looks north,
    // so W is always "up" on screen). It speeds up and slows down smoothly and turns toward
    // the way it walks. Capture / Restore give its saved state.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMover : MonoBehaviour
    {
        public float walkSpeed = 4f;      // m/s
        public float acceleration = 20f;  // m/s²
        public float turnSpeed = 720f;    // deg/s
        public float gravity = 20f;

        public Vector3 Position => transform.position;
        public float Radius => controller != null ? controller.radius : 0.3f;
        public float Speed => velocity.magnitude;
        public PlayerAction Action => Speed > 0.1f ? PlayerAction.Walking : PlayerAction.Idle;

        CharacterController controller;
        Vector3 velocity;  // horizontal, m/s
        float fall;        // vertical, m/s
        Renderer[] renderers;
        MaterialPropertyBlock caughtBlock;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            renderers = GetComponentsInChildren<Renderer>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // time is frozen (pause / caught)

            Vector3 input = ReadInput();
            velocity = Vector3.MoveTowards(velocity, input * walkSpeed, acceleration * dt);

            if (input.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(input), turnSpeed * dt);

            fall = controller.isGrounded ? -2f : fall - gravity * dt;
            controller.Move((velocity + Vector3.up * fall) * dt);
        }

        static Vector3 ReadInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector3.zero;
            float x = 0f, z = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;
            return Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
        }

        public PlayerState Capture() => new PlayerState
        {
            position = transform.position,
            yaw = transform.eulerAngles.y,
            speed = Speed,
            action = Action.ToString(),
        };

        public void Restore(PlayerState s)
        {
            controller.enabled = false; // a CharacterController ignores position changes while enabled
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0f, s.yaw, 0f));
            controller.enabled = true;
            velocity = transform.forward * s.speed; // keeps walking the way it was when saved
            fall = 0f;
            ShowCaught(false);
        }

        // Tints the whole character red while it is caught.
        public void ShowCaught(bool caught)
        {
            if (caughtBlock == null)
            {
                caughtBlock = new MaterialPropertyBlock();
                caughtBlock.SetColor("_BaseColor", new Color(0.9f, 0.15f, 0.1f));
            }
            foreach (var r in renderers) r.SetPropertyBlock(caught ? caughtBlock : null);
        }
    }
}
