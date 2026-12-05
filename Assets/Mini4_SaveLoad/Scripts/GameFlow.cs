using UnityEngine;
using UnityEngine.InputSystem;

namespace Mini4
{
    public enum GameState { Playing, Paused, Caught, ReachedGoal }

    // The game's state machine:
    //   Playing  --Esc-->            Paused   (time frozen; Restart / Load / Save; Esc resumes)
    //   Playing  --creature touch--> Caught   (time frozen; Restart / Load)
    //   Playing  --enter goal room--> ReachedGoal (time frozen; Restart / Load)
    // Time is frozen with Time.timeScale = 0, which stops FixedUpdate, so the creatures
    // do not move at all while a menu is open.
    public class GameFlow : MonoBehaviour
    {
        [Tooltip("Where Restart puts the character, and the way it faces.")]
        public Transform startPoint;
        [Tooltip("Floor area (x, z) that counts as reaching the goal.")]
        public Rect goalArea = new Rect(11f, -3f, 5f, 6f);
        public PlayerMover player;
        public CreatureSwarm swarm;
        public MenuUI menu;

        [Header("Sounds")]
        public AudioSource sfx;
        public AudioClip caughtSound, goalSound, saveSound;

        public GameState State { get; private set; }
        SaveData lastSave; // for the HUD

        void Start()
        {
            if (SaveFile.TryRead(out var data)) lastSave = data;
            Restart();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Playing) Enter(GameState.Paused);
                else if (State == GameState.Paused) Enter(GameState.Playing);
            }

            if (State == GameState.Playing && goalArea.Contains(new Vector2(player.Position.x, player.Position.z)))
            {
                Play(goalSound);
                Enter(GameState.ReachedGoal);
            }

            menu.SetHud(HudText());
        }

        // ---- called by CreatureSwarm and the menu buttons ----

        public void PlayerCaught()
        {
            if (State != GameState.Playing) return;
            player.ShowCaught(true);
            Play(caughtSound);
            Enter(GameState.Caught);
        }

        // Back to the entrance with a new set of creatures.
        public void Restart()
        {
            player.Restore(new PlayerState { position = startPoint.position, yaw = startPoint.eulerAngles.y });
            swarm.Spawn(System.Environment.TickCount);
            Enter(GameState.Playing);
            menu.Toast("Walk to the GOAL room");
        }

        public void Save()
        {
            var data = new SaveData
            {
                savedAt = System.DateTime.Now.ToString("HH:mm:ss"),
                step = swarm.Step,
                player = player.Capture(),
                creatures = swarm.Capture(),
            };
            SaveFile.Write(data);
            lastSave = data;
            Play(saveSound);
            menu.Show(State, true);
            menu.Toast($"Saved at {swarm.SimTime:0.0} s");
            Debug.Log("[Mini4] Saved to " + SaveFile.Path);
        }

        public void Load()
        {
            if (!SaveFile.TryRead(out var data))
            {
                menu.Toast("No save file");
                return;
            }
            player.Restore(data.player);
            swarm.Restore(data.creatures, data.step);
            lastSave = data;
            Play(saveSound);
            Enter(GameState.Playing);
            menu.Toast($"Loaded the save from {swarm.SimTime:0.0} s");
        }

        // ---- helpers ----

        void Enter(GameState state)
        {
            State = state;
            Time.timeScale = state == GameState.Playing ? 1f : 0f;
            menu.Show(state, SaveFile.Exists);
        }

        void Play(AudioClip clip)
        {
            if (sfx != null && clip != null) sfx.PlayOneShot(clip);
        }

        string HudText()
        {
            string save = lastSave != null
                ? $"Save: {lastSave.step * Time.fixedDeltaTime:0.0} s, {lastSave.creatures.Length} creatures (saved {lastSave.savedAt})"
                : "Save: none yet";
            return "Mini-4: Save & Load\n" +
                   "Walk from the ENTRANCE to the GOAL without touching a creature.\n" +
                   "WASD move    Esc pause / save / load\n" +
                   $"Time {swarm.SimTime:0.0} s    Creatures {swarm.Creatures.Count}    Player {player.Action} {player.Speed:0.0} m/s\n" +
                   save;
        }

        // Scene view: the goal area in yellow.
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(new Vector3(goalArea.center.x, 0.05f, goalArea.center.y), new Vector3(goalArea.width, 0f, goalArea.height));
        }
    }
}
