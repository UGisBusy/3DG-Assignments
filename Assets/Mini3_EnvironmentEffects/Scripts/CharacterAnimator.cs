using UnityEngine;

namespace Mini3
{
    // Adapted from mini-2's WalkAnimator.
    // Code-driven poses for the primitive character. Every pose has a weight that moves
    // toward its target at a limited rate, so switching between them is always smooth.
    //   walk -> run : stride length, leg / arm swing and forward lean grow with the speed
    //   mud         : the body sinks in and the knees lift higher on each step
    //   ice         : the arms stretch out sideways for balance, and it glides with no keys pressed
    //   air         : arms up while rising, spread while falling, legs tucked
    //   landing     : the body squashes down and springs back
    public class CharacterAnimator : MonoBehaviour
    {
        public PlayerController player;
        public Transform body;
        public Transform leftLeg, rightLeg, leftArm, rightArm; // hip / shoulder pivots

        [Header("Walk -> run")]
        public float walkSpeed = 3.5f;  // speed with the walk pose
        public float runSpeed = 8f;     // speed with the full run pose
        public Vector2 strideLength = new Vector2(1.2f, 2.6f); // metres per cycle (two steps), walk / run
        public Vector2 legSwing = new Vector2(35f, 60f);       // degrees, walk / run
        public Vector2 armSwing = new Vector2(30f, 75f);
        public float runLean = 14f;     // degrees forward at full run
        public float bobHeight = 0.05f;
        public float blendSpeed = 6f;   // pose weights per second

        [Header("Zones")]
        public float mudKneeLift = 25f;      // extra forward leg swing in mud
        public float balanceArmAngle = 75f;  // arms out on ice

        [Header("Air / landing")]
        public float airBlendSpeed = 8f;
        public float landSquash = 0.25f;     // body height lost at a hard landing
        public float landTime = 0.35f;       // seconds for the squash and spring back

        Vector3 bodyRest, bodyScale;
        Quaternion bodyRot, leftLegRest, rightLegRest, leftArmRest, rightArmRest;
        float phase;     // radians
        float walk;      // 0 = standing, 1 = walking
        float run;       // 0 = walk pose, 1 = run pose
        float air;       // 0 = on the ground, 1 = flying
        float balance;   // 0 = arms down, 1 = arms out (ice)
        float rising;    // 1 = going up, 0 = coming down
        float landT = 1f, landAmount;

        void Awake()
        {
            if (player == null) player = GetComponent<PlayerController>();
            bodyRest = body.localPosition;
            bodyScale = body.localScale;
            bodyRot = body.localRotation;
            leftLegRest = leftLeg.localRotation;
            rightLegRest = rightLeg.localRotation;
            leftArmRest = leftArm.localRotation;
            rightArmRest = rightArm.localRotation;
        }

        void OnEnable() { if (player != null) player.Landed += OnLanded; }
        void OnDisable() { if (player != null) player.Landed -= OnLanded; }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < 3f) return;
            landAmount = Mathf.Clamp01(fallSpeed / 15f);
            landT = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed = player.HorizontalVelocity.magnitude;
            bool grounded = player.IsGrounded;
            // gliding on ice with no keys pressed: no steps
            bool stepping = grounded && speed > 0.1f && (player.HasInput || player.Grip > 0.5f);

            walk = Mathf.MoveTowards(walk, stepping ? 1f : 0f, blendSpeed * dt);
            run = Mathf.MoveTowards(run, Mathf.InverseLerp(walkSpeed, runSpeed, speed), 3f * dt);
            air = Mathf.MoveTowards(air, grounded ? 0f : 1f, airBlendSpeed * dt);
            balance = Mathf.MoveTowards(balance, grounded ? Mathf.InverseLerp(0.6f, 0.15f, player.Grip) : 0f, 3f * dt);
            rising = Mathf.MoveTowards(rising, player.VerticalSpeed > 0f ? 1f : 0f, 3f * dt);
            float mud = Mathf.Clamp01(player.Sink / 0.2f);

            // walk cycle: the phase follows the distance covered, so the feet do not slide
            float stride = Mathf.Lerp(strideLength.x, strideLength.y, run);
            if (stepping) phase = Mathf.Repeat(phase + speed / stride * 2f * Mathf.PI * dt, 2f * Mathf.PI);
            float s = Mathf.Sin(phase) * walk;

            // Angles about the local x-axis: negative swings the limb forward.
            float leg = Mathf.Lerp(legSwing.x, legSwing.y, run);
            float arm = Mathf.Lerp(armSwing.x, armSwing.y, run);
            float lift = mudKneeLift * mud * walk;
            float leftLegX = s * leg - Mathf.Max(0f, -s) * lift;   // the leg going forward lifts higher in mud
            float rightLegX = -s * leg - Mathf.Max(0f, s) * lift;
            float leftArmX = -s * arm;
            float rightArmX = s * arm;

            // air pose: knees up (one more than the other), arms up while rising, out while falling
            float airArmX = Mathf.Lerp(-30f, -165f, rising);
            float airArmZ = Mathf.Lerp(65f, 15f, rising);

            leftLegX = Mathf.Lerp(leftLegX, -55f, air);
            rightLegX = Mathf.Lerp(rightLegX, -20f, air);
            leftArmX = Mathf.Lerp(leftArmX, airArmX, air);
            rightArmX = Mathf.Lerp(rightArmX, airArmX, air);
            float armZ = Mathf.Lerp(balance * balanceArmAngle, airArmZ, air);

            Swing(leftLeg, leftLegRest, leftLegX, 0f);
            Swing(rightLeg, rightLegRest, rightLegX, 0f);
            Swing(leftArm, leftArmRest, leftArmX, -armZ);  // left arm opens toward -x
            Swing(rightArm, rightArmRest, rightArmX, armZ);

            // body: lean forward when running, bob on each step, sink in mud, squash when landing
            float lean = runLean * run * walk * (1f - air);
            body.localRotation = bodyRot * Quaternion.AngleAxis(lean, Vector3.right);

            float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * walk * (1f - air);
            body.localPosition = bodyRest + Vector3.up * (bob - player.Sink);

            // landing: 0 -> 1 -> 0 over landTime (half a sine), so it eases in and out
            landT = Mathf.Min(1f, landT + dt / landTime);
            float squash = Mathf.Sin(landT * Mathf.PI) * landAmount * landSquash;
            body.localScale = Vector3.Scale(bodyScale, new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f));
        }

        // Swing about the local x-axis (forward / back), then open about the local z-axis (sideways).
        static void Swing(Transform t, Quaternion rest, float xAngle, float zAngle)
        {
            t.localRotation = rest * Quaternion.AngleAxis(zAngle, Vector3.forward) * Quaternion.AngleAxis(xAngle, Vector3.right);
        }
    }
}
