using Myrmutation.Localization;
using Myrmutation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · Engancha la pausa y las opciones al juego SIN tocar ninguna escena (Game.unity es de A; MainMenu.unity, de quien hizo
    /// el menú):
    ///  · al cargar la escena Game crea el menú de pausa (PauseMenu), que se abre con el botón de pausa del HUD y con Esc;
    ///  · al cargar el menú principal añade el botón "Opciones" (copia del botón Nueva partida, debajo de Contactar).
    /// Se registra solo al arrancar la aplicación; nada de esto corre en las escenas de prueba.
    /// </summary>
    public static class OptionsBootstrap
    {
        public const string OptionsButtonName = "MainMenuOptionsButton";

        private const string NewGameButtonName = "NewGameButton";
        private const string ContactButtonName = "ContactButton";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            // Primero se quita: sin recarga de dominio al entrar en Play, la suscripción de la vez anterior seguiría puesta.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>
        /// Respaldo para la PRIMERA escena (la que se abre al pulsar Play): si su aviso de "escena cargada" no llegó, se prepara aquí.
        /// Todo lo que hace Prepare es idempotente, así que si ya se hizo no pasa nada.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnFirstSceneReady() => Prepare(SceneManager.GetActiveScene());

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            Prepare(scene);
        }

        private static void Prepare(Scene scene)
        {
            try
            {
                if (scene.name == SceneLoader.Game) InstallPauseMenu();
                else if (scene.name == SceneLoader.MainMenu) InstallMenuHook();
            }
            catch (System.Exception e)
            {
                // Un fallo de esto nunca puede romper el juego ni el menú.
                Debug.LogWarning($"[Opciones] No se pudo preparar la escena '{scene.name}': {e}");
            }
        }

        private static void InstallPauseMenu()
        {
            if (Object.FindFirstObjectByType<PauseMenu>() != null) return;
            new GameObject("PauseMenu").AddComponent<PauseMenu>();
        }

        /// <summary>El botón se añade desde un Update (MenuOptionsHook), no al instante: así no depende del orden de carga de la escena.</summary>
        private static void InstallMenuHook()
        {
            if (Object.FindFirstObjectByType<MenuOptionsHook>() != null) return;
            new GameObject("OptionsMenuHook").AddComponent<MenuOptionsHook>();
        }

        /// <summary>Añade "Opciones" al menú principal. true = ya está (o se acaba de crear); false = aún no se encuentra Nueva partida.</summary>
        internal static bool TryAddOptionsButton()
        {
            Button newGame = null, contact = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (b.name == OptionsButtonName) return true;   // ya está
                if (b.name == NewGameButtonName) newGame = b;
                else if (b.name == ContactButtonName) contact = b;
            }
            if (newGame == null) return false;

            var clone = Object.Instantiate(newGame, newGame.transform.parent);
            clone.name = OptionsButtonName;
            clone.onClick.RemoveAllListeners();
            clone.onClick.AddListener(() => OptionsPanel.Open(false));

            var label = clone.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = Loc.T(OptionsKeys.PauseOptions);
            // E23: si el original lleva LocalizedText ("Nueva partida"), la copia debe traducir su propia clave.
            var localized = clone.GetComponentInChildren<LocalizedText>(true);
            if (localized != null) localized.Key = OptionsKeys.PauseOptions;

            // Debajo del último botón del menú.
            var rt = (RectTransform)clone.transform;
            var below = (RectTransform)(contact != null ? contact.transform : newGame.transform);
            rt.anchoredPosition = below.anchoredPosition + new Vector2(0f, -(rt.sizeDelta.y + 30f));
            return true;
        }
    }
}
