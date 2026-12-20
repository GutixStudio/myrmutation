using Myrmutation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Engancha el tutorial al juego SIN tocar ninguna escena (Game.unity es de A): al cargar la escena Game crea el objeto
    /// Tutorial. "Repetir tutorial" ya no es un botón del menú principal: está en Opciones (E25), que llama a Replay.
    /// Se registra solo al arrancar la aplicación; nada de esto corre en las escenas de prueba.
    /// </summary>
    public static class TutorialBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            // Primero se quita: sin recarga de dominio al entrar en Play, la suscripción de la vez anterior seguiría puesta.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            try
            {
                if (scene.name == SceneLoader.Game) InstallTutorial();
            }
            catch (System.Exception e)
            {
                // Un fallo del tutorial nunca puede romper el juego ni el menú.
                Debug.LogWarning($"[Tutorial] No se pudo preparar la escena '{scene.name}': {e}");
            }
        }

        private static void InstallTutorial()
        {
            if (Object.FindFirstObjectByType<Tutorial>() != null) return;
            new GameObject("Tutorial").AddComponent<Tutorial>();
        }

        /// <summary>"Repetir tutorial": olvida lo guardado (pasos y consejos) y empieza una partida nueva con la guía.</summary>
        public static void Replay()
        {
            TutorialProgress.Reset();
            RunSummary.QuitByPlayer = false;
            SceneLoader.Load(SceneLoader.Game);
        }
    }
}
