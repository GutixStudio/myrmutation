using Myrmutation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Engancha el tutorial al juego SIN tocar ninguna escena (Game.unity es de A; MainMenu.unity, de quien hizo el menú):
    ///  · al cargar la escena Game crea el objeto Tutorial;
    ///  · al cargar el menú principal añade el botón "Repetir tutorial" (copia del botón Nueva partida, debajo de Contactar).
    /// Se registra solo al arrancar la aplicación; nada de esto corre en las escenas de prueba.
    /// </summary>
    public static class TutorialBootstrap
    {
        public const string ReplayButtonName = "ReplayTutorialButton";

        private const string NewGameButtonName = "NewGameButton";
        private const string ContactButtonName = "ContactButton";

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
                else if (scene.name == SceneLoader.MainMenu) AddReplayButton();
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

        private static void AddReplayButton()
        {
            Button newGame = null, contact = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (b.name == ReplayButtonName) return;   // ya está
                if (b.name == NewGameButtonName) newGame = b;
                else if (b.name == ContactButtonName) contact = b;
            }
            if (newGame == null) return;

            var clone = Object.Instantiate(newGame, newGame.transform.parent);
            clone.name = ReplayButtonName;
            clone.onClick.RemoveAllListeners();
            clone.onClick.AddListener(Replay);

            var label = clone.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = TutorialTexts.Get(TutorialTexts.Keys.MenuReplay);
            // E23: si el original lleva LocalizedText ("Nueva partida"), la copia debe traducir su propia clave.
            var localized = clone.GetComponentInChildren<LocalizedText>(true);
            if (localized != null) localized.Key = TutorialTexts.Keys.MenuReplay;

            // Debajo del último botón del menú.
            var rt = (RectTransform)clone.transform;
            var below = (RectTransform)(contact != null ? contact.transform : newGame.transform);
            rt.anchoredPosition = below.anchoredPosition + new Vector2(0f, -(rt.sizeDelta.y + 30f));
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
