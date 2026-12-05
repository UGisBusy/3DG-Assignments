using UnityEngine;
using UnityEngine.UI;

namespace Mini4
{
    // The HUD text, a short message line ("toast"), and the three menus.
    // It only shows things and forwards button clicks to GameFlow.
    public class MenuUI : MonoBehaviour
    {
        public GameFlow flow;

        [Header("HUD")]
        public Text hud;
        public Text toast;
        public float toastTime = 2.5f;

        [Header("Menus")]
        public GameObject pausePanel;
        public GameObject caughtPanel;
        public GameObject goalPanel;

        [Header("Buttons")]
        public Button pauseRestart, pauseLoad, pauseSave;
        public Button caughtRestart, caughtLoad;
        public Button goalRestart, goalLoad;

        float toastLeft;

        void Awake()
        {
            foreach (var b in new[] { pauseRestart, caughtRestart, goalRestart }) b.onClick.AddListener(flow.Restart);
            foreach (var b in new[] { pauseLoad, caughtLoad, goalLoad }) b.onClick.AddListener(flow.Load);
            pauseSave.onClick.AddListener(flow.Save);
        }

        public void Show(GameState state, bool hasSave)
        {
            pausePanel.SetActive(state == GameState.Paused);
            caughtPanel.SetActive(state == GameState.Caught);
            goalPanel.SetActive(state == GameState.ReachedGoal);

            // Load is greyed out until a save file exists
            foreach (var b in new[] { pauseLoad, caughtLoad, goalLoad })
            {
                b.interactable = hasSave;
                b.GetComponentInChildren<Text>().text = hasSave ? "Load" : "Load (no save)";
            }
        }

        public void SetHud(string text) => hud.text = text;

        public void Toast(string message)
        {
            toast.text = message;
            toastLeft = toastTime;
        }

        void Update()
        {
            // unscaled time: messages still fade while the game is frozen
            toastLeft -= Time.unscaledDeltaTime;
            var c = toast.color;
            c.a = Mathf.Clamp01(toastLeft / 0.5f);
            toast.color = c;
        }
    }
}
