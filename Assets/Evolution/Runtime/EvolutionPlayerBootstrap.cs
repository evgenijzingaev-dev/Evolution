using UnityEngine;
using UnityEngine.SceneManagement;

namespace Evolution.Runtime
{
    // Unity cannot reliably bind this project's split MonoBehaviour from serialized scene data.
    // Attach it by Type whenever the single gameplay scene is loaded.
    public static class EvolutionPlayerBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= EnsureRunner;
            SceneManager.sceneLoaded += EnsureRunner;
        }

        static void EnsureRunner(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "CellPrototype") return;

            GameObject host = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Evolution Simulation") { host = root; break; }

            if (host == null) {
                host = new GameObject("Evolution Simulation");
                SceneManager.MoveGameObjectToScene(host, scene);
            }

            var runner = host.GetComponent<EvolutionRunner>();
            if (runner == null) runner = host.AddComponent<EvolutionRunner>();
            var arguments = System.Environment.GetCommandLineArgs();
            runner.DirectControl = System.Array.IndexOf(arguments, "-evolution-direct-control") >= 0;
            // The capture needs the mixed population that contains every body form.
            runner.StartFromSpecies = System.Array.IndexOf(arguments, "-evolution-morphology-preview") < 0;

            Debug.Log("EVOLUTION_PLAYER_BOOTSTRAP_READY");
        }
    }
}