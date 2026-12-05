using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mini4.EditorTools
{
    // Opens the mini-4 scene when the project is opened, so the reviewer does not
    // start in an empty "Untitled" scene. It runs once per editor session and only when
    // no saved scene is open, so it never replaces a scene you opened yourself.
    //
    // On a fresh project (no Library folder) this runs while Unity is still importing,
    // before the scene asset exists, so it waits on EditorApplication.update until the
    // import has finished instead of giving up.
    [InitializeOnLoad]
    static class OpenMini4SceneOnLoad
    {
        const string ScenePath = "Assets/Mini4_SaveLoad/Mini4_SaveLoad.unity";
        const string SessionKey = "Mini4.OpenSceneOnLoad.Done";

        static OpenMini4SceneOnLoad()
        {
            // SessionState is cleared when the editor closes, so script recompiles do not trigger this again
            if (SessionState.GetBool(SessionKey, false)) return;
            EditorApplication.update += TryOpen;
        }

        static void TryOpen()
        {
            // still loading: try again next editor tick
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            EditorApplication.update -= TryOpen;
            SessionState.SetBool(SessionKey, true);

            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var active = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.path) || active.isDirty) return; // a saved or edited scene is already open
            if (!File.Exists(ScenePath)) return;                              // e.g. another branch without mini-4

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                // the file is there but not imported yet
                SessionState.SetBool(SessionKey, false);
                EditorApplication.update += TryOpen;
                return;
            }

            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("[Mini4] Opened " + ScenePath);
        }
    }
}
