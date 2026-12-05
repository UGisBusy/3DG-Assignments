using UnityEngine;

namespace Mini4
{
    // Reused from mini-2's WalkAnimator. Changed: the cycle speed comes from PlayerMover.Speed
    // instead of the measured movement, so a restart or a load (which moves the character
    // in one frame) does not make the legs jerk.
    // Legs and arms swing about their local x-axis with a sine wave, opposite to each other,
    // and the swing fades in when walking starts and back to the rest pose when it stops.
    public class PlayerAnimator : MonoBehaviour
    {
        public PlayerMover mover;
        public Transform body;
        public Transform leftLeg, rightLeg, leftArm, rightArm; // hip / shoulder pivots

        [Tooltip("Metres covered by one full cycle (two steps).")]
        public float strideLength = 1.2f;
        public float legSwing = 35f;    // degrees
        public float armSwing = 30f;    // degrees
        public float bobHeight = 0.05f; // body rises once per step
        public float blendSpeed = 6f;   // how fast the swing fades in / out

        float phase;  // radians
        float amount; // 0 = standing, 1 = full walk
        Vector3 bodyRest;
        Quaternion leftLegRest, rightLegRest, leftArmRest, rightArmRest;

        void Awake()
        {
            if (mover == null) mover = GetComponent<PlayerMover>();
            bodyRest = body.localPosition;
            leftLegRest = leftLeg.localRotation;
            rightLegRest = rightLeg.localRotation;
            leftArmRest = leftArm.localRotation;
            rightArmRest = rightArm.localRotation;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // frozen: keep the pose

            float speed = mover.Speed;
            amount = Mathf.MoveTowards(amount, speed > 0.1f ? 1f : 0f, blendSpeed * dt);
            phase = Mathf.Repeat(phase + speed / strideLength * 2f * Mathf.PI * dt, 2f * Mathf.PI);

            float s = Mathf.Sin(phase) * amount;
            Swing(leftLeg, leftLegRest, s * legSwing);
            Swing(rightLeg, rightLegRest, -s * legSwing);
            Swing(leftArm, leftArmRest, -s * armSwing);
            Swing(rightArm, rightArmRest, s * armSwing);
            body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * bobHeight * amount);
        }

        static void Swing(Transform t, Quaternion rest, float angle)
        {
            t.localRotation = rest * Quaternion.AngleAxis(angle, Vector3.right);
        }
    }
}
