using UnityEngine;

namespace Mini3
{
    // Top-left panel: current zone and its effect, speed (with a bar), and whether the
    // character is on the ground or in the air. The controls are listed underneath.
    public class StatusHud : MonoBehaviour
    {
        public PlayerController player;
        [Tooltip("Speed that fills the bar.")]
        public float barMaxSpeed = 10f;

        GUIStyle text, title;
        Texture2D white;

        void OnGUI()
        {
            if (player == null) return;
            if (text == null) MakeStyles();

            float speed = player.HorizontalVelocity.magnitude;
            EffectZone zone = player.GroundZone;
            string zoneLine = zone != null ? $"{zone.displayName}  ({zone.Describe()})" : "Normal ground";
            string state = player.IsGrounded
                ? "On the ground"
                : $"In the air  ({player.transform.position.y:0.0} m, {(player.VerticalSpeed > 0f ? "rising" : "falling")})";

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(10, 10, 430, 150), white);
            GUI.color = Color.white;

            GUI.Label(new Rect(20, 16, 420, 24), "Mini-3: Environment effects on character", title);
            GUI.Label(new Rect(20, 44, 420, 22), "Zone: " + zoneLine, text);
            GUI.Label(new Rect(20, 66, 420, 22), $"Speed: {speed:0.0} m/s   (x{player.SpeedMultiplier:0.00})", text);

            // speed bar, coloured by the zone
            var bar = new Rect(20, 90, 400, 8);
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(bar, white);
            GUI.color = zone != null ? zone.themeColor : new Color(0.6f, 0.9f, 0.5f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(speed / barMaxSpeed), bar.height), white);
            GUI.color = Color.white;

            GUI.Label(new Rect(20, 104, 420, 22), state, text);
            GUI.Label(new Rect(20, 130, 420, 22), "WASD move   Q/E or right-drag turn camera   Scroll zoom   R respawn", text);
        }

        void MakeStyles()
        {
            white = Texture2D.whiteTexture;
            text = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            text.normal.textColor = Color.white;
            title = new GUIStyle(text) { fontSize = 16, fontStyle = FontStyle.Bold };
        }
    }
}
