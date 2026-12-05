using UnityEngine;

namespace Mini4
{
    public enum CreatureAction { Walking, Bouncing }

    // One creature: its simulation state (moved by CreatureSwarm, saved and loaded as is)
    // and how it is drawn. Drawing reads the state but never changes it, so the look
    // (smooth turning, interpolation between steps) cannot affect what happens next.
    public class Creature : MonoBehaviour
    {
        [Header("Parts")]
        public Transform body;                  // squashes and hops when bouncing
        public Transform leftFoot, rightFoot;   // swing while walking
        public Renderer[] tinted;               // get this creature's colour

        // ---- simulation state ----
        [HideInInspector] public Vector2 position;   // floor (x, z)
        [HideInInspector] public Vector2 facing;     // unit direction
        [HideInInspector] public float speed;
        [HideInInspector] public CreatureAction action;
        [HideInInspector] public float actionTime;
        [HideInInspector] public float walkPhase;

        // ---- drawing only ----
        [HideInInspector] public Vector2 previousPosition; // position one step ago, to interpolate
        Quaternion shownRotation;
        Vector3 bodyRest, bodyScale;
        Quaternion leftRest, rightRest;

        void Awake()
        {
            bodyRest = body.localPosition;
            bodyScale = body.localScale;
            leftRest = leftFoot.localRotation;
            rightRest = rightFoot.localRotation;
        }

        public void SetColor(Color c)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            foreach (var r in tinted) r.SetPropertyBlock(block);
        }

        public CreatureState Capture() => new CreatureState
        {
            position = position, facing = facing, speed = speed,
            action = action.ToString(), actionTime = actionTime, walkPhase = walkPhase,
        };

        public void Restore(CreatureState s)
        {
            position = previousPosition = s.position;
            facing = s.facing;
            speed = s.speed;
            action = System.Enum.TryParse(s.action, out CreatureAction a) ? a : CreatureAction.Walking;
            actionTime = s.actionTime;
            walkPhase = s.walkPhase;
            SnapView();
        }

        // Put the model exactly on the state (after spawning or loading).
        public void SnapView()
        {
            shownRotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.y));
            Draw(1f, 0f, 0.25f);
        }

        // alpha: how far between the last two simulation steps this frame is (0..1).
        public void Draw(float alpha, float dt, float bounceDuration)
        {
            Vector2 p = Vector2.Lerp(previousPosition, position, alpha);
            // turn quickly toward the new heading after a bounce instead of snapping
            var target = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.y));
            shownRotation = Quaternion.RotateTowards(shownRotation, target, 900f * dt);
            transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), shownRotation);

            // feet swing with the step cycle, opposite to each other
            float swing = Mathf.Sin(walkPhase) * 35f;
            leftFoot.localRotation = leftRest * Quaternion.AngleAxis(swing, Vector3.right);
            rightFoot.localRotation = rightRest * Quaternion.AngleAxis(-swing, Vector3.right);

            // waddle bob on each step, plus a hop and squash while bouncing (half a sine over the bounce)
            float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.04f;
            float hop = action == CreatureAction.Bouncing ? Mathf.Sin(Mathf.Clamp01(actionTime / bounceDuration) * Mathf.PI) : 0f;
            body.localPosition = bodyRest + Vector3.up * (bob + hop * 0.18f);
            body.localScale = Vector3.Scale(bodyScale, new Vector3(1f + hop * 0.15f, 1f - hop * 0.2f, 1f + hop * 0.15f));
        }
    }
}
