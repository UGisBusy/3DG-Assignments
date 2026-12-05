using System;
using System.IO;
using UnityEngine;

namespace Mini4
{
    // Everything the game needs to continue from a saved moment.
    [Serializable]
    public class SaveData
    {
        public string savedAt;            // wall-clock time, only shown on the HUD
        public int step;                  // simulation steps since the start (time = step * fixed dt)
        public PlayerState player;
        public CreatureState[] creatures;
    }

    [Serializable]
    public class PlayerState
    {
        public Vector3 position;
        public float yaw;                 // facing, degrees about the y-axis
        public float speed;               // m/s
        public string action;             // "Idle" or "Walking"
    }

    [Serializable]
    public class CreatureState
    {
        public Vector2 position;          // on the floor (x, z)
        public Vector2 facing;            // unit direction it walks in (x, z)
        public float speed;               // m/s
        public string action;             // "Walking" or "Bouncing"
        public float actionTime;          // seconds into the current bounce
        public float walkPhase;           // radians into the step cycle
    }

    // Writes / reads the save as JSON in Application.persistentDataPath.
    // JsonUtility writes floats with enough digits to read back the exact same value,
    // so a loaded game continues bit-for-bit like the saved one.
    public static class SaveFile
    {
        public const string FileName = "mini4_save.json";
        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);
        public static bool Exists => File.Exists(Path);

        public static void Write(SaveData data)
        {
            File.WriteAllText(Path, JsonUtility.ToJson(data, true));
        }

        public static bool TryRead(out SaveData data)
        {
            data = null;
            if (!Exists) return false;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(Path));
                return data != null && data.player != null && data.creatures != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Mini4] Could not read the save: " + e.Message);
                return false;
            }
        }
    }
}
