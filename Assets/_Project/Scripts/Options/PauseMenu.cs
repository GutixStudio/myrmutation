using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Localization;
using Myrmutation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · Menú de pausa de la partida: Reanudar, Opciones, Reiniciar partida, Volver al menú y Salir.
    ///
    ///  · Se abre con el botón Salir del HUD (arriba a la derecha), que ya no termina la partida directamente, o con Esc
    ///    (atrás en Android). El botón de pausa del HUD y los de velocidad NO se tocan: pausar la colonia para organizarte
    ///    sigue siendo pausar, sin menú de por medio.
    ///  · Mientras está abierto la partida está parada y los toques no llegan al juego. Reanudar devuelve la velocidad que había
    ///    (si ya estaba en pausa, sigue en pausa). Si el modo Construcción estaba abierto, la partida sigue parada hasta que
    ///    salgas de él (es lo que ya hacía).
    ///  · Reiniciar, Volver al menú y Salir piden confirmación. Volver al menú no cuenta como derrota (no pasa por Game Over);
    ///    Salir es el de siempre: termina la partida como abandono y enseña el resumen.
    ///  · Lo crea OptionsBootstrap al cargar la escena Game: no hay que poner nada en la escena (Game.unity es de A).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        /// <summary>Botón Salir del HUD (HUD/QuitButton): el que abre este menú.</summary>
        public const string HudQuitButtonName = "QuitButton";
        private const string HudParentName = "HUD";

        public static PauseMenu Instance { get; private set; }

        public static bool IsOpen => Instance != null && Instance.open;

        private RectTransform root;
        private bool open;
        private int resumeSpeed = 1;    // a la que se vuelve al reanudar (0 si ya estaba en pausa al abrir)
        private Button hudButton;
        private float nextFindAt;
        private bool warnedMissing;
        private BuildModeController build;

        private TMP_Text title, resumeLabel, optionsLabel, restartLabel, menuLabel, quitLabel;

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            UiKit.GrabFont();
            root = UiKit.SetupOverlay(gameObject, 500);
            Build();
            root.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);
            EventBus.Subscribe<GameStateChanged>(OnGameState);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);
            EventBus.Unsubscribe<GameStateChanged>(OnGameState);
        }

        private void OnDestroy()
        {
            if (hudButton != null) hudButton.onClick.RemoveListener(Open);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var gm = GameManager.Instance;

            // El HUD crea sus botones al arrancar: si todavía no está, se vuelve a mirar cada segundo.
            if (hudButton == null && Time.unscaledTime >= nextFindAt) FindHudButton();

            // Abierto, la partida no corre aunque otro sistema la reanude (p. ej. "Gira el móvil" al volver a horizontal).
            if (open && gm != null && gm.Speed != 0 && !GameEnded(gm)) gm.SetSpeed(0);

            if (UiStack.BackPressed && !UiStack.HandleBack())
            {
                if (open) Resume(); else Open();
            }
        }

        private void FindHudButton()
        {
            nextFindAt = Time.unscaledTime + 1f;
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b.name != HudQuitButtonName) continue;
                if (b.transform.parent == null || b.transform.parent.name != HudParentName) continue;
                hudButton = b;
                // El HUD le puso en su Awake la acción de terminar la partida (no hay llamadas guardadas en la escena): se
                // sustituye por abrir este menú. "Salir" sigue existiendo, dentro del menú.
                hudButton.onClick.RemoveAllListeners();
                hudButton.onClick.AddListener(Open);
                return;
            }
            if (!warnedMissing && Time.unscaledTime > 5f)
            {
                warnedMissing = true;
                Debug.LogWarning($"[Pausa] No encuentro el botón '{HudParentName}/{HudQuitButtonName}' del HUD: el menú de pausa solo se abre con Esc.");
            }
        }

        private static bool GameEnded(GameManager gm) => gm.State == GameState.Victory || gm.State == GameState.GameOver;

        private void OnGameState(GameStateChanged e)
        {
            // La partida termina (victoria, derrota o Salir): fuera el menú, lo siguiente es la pantalla de fin.
            if (open && (e.State == GameState.Victory || e.State == GameState.GameOver)) CloseWithoutResuming();
        }

        private void OnLanguageChanged(LanguageChanged e)
        {
            if (root != null) RefreshTexts();
        }

        // ================= ABRIR / CERRAR =================

        public void Open()
        {
            if (open) return;
            var gm = GameManager.Instance;
            if (gm == null || GameEnded(gm)) return;
            resumeSpeed = gm.Speed;   // la de ahora: si el jugador ya había pausado la colonia, al reanudar sigue pausada
            gm.SetSpeed(0);
            RefreshTexts();
            root.gameObject.SetActive(true);
            open = true;
        }

        public void Resume()
        {
            if (!open) return;
            CloseWithoutResuming();
            var gm = GameManager.Instance;
            if (gm == null || GameEnded(gm)) return;
            // Si el modo Construcción está abierto, él devolverá la velocidad al salir.
            if (build == null) build = FindFirstObjectByType<BuildModeController>();
            if (build != null && build.IsOpen) return;
            gm.SetSpeed(resumeSpeed);
        }

        private void CloseWithoutResuming()
        {
            open = false;
            root.gameObject.SetActive(false);
        }

        // ================= CONSTRUIR =================

        private void Build()
        {
            var backdrop = UiKit.Box("Backdrop", root, UiKit.DimColor);
            UiKit.Stretch(backdrop.rectTransform);

            var panel = UiKit.Box("Panel", root, UiKit.PanelColor);
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(760f, 840f);
            prt.anchoredPosition = Vector2.zero;
            var frame = panel.gameObject.AddComponent<Outline>();
            frame.effectColor = UiKit.GoldColor;
            frame.effectDistance = new Vector2(4f, -4f);

            title = UiKit.Label("Title", panel.transform, UiKit.TitleSize, TextAlignmentOptions.Center, UiKit.GoldColor);
            Row(title.rectTransform, 30f, 90f);

            var resume = UiKit.NewButton("ResumeButton", panel.transform, UiKit.ButtonColor, out resumeLabel);
            Row((RectTransform)resume.transform, 160f, UiKit.ButtonHeight);
            resume.onClick.AddListener(Resume);

            var options = UiKit.NewButton("OptionsButton", panel.transform, UiKit.ButtonColor, out optionsLabel);
            Row((RectTransform)options.transform, 290f, UiKit.ButtonHeight);
            options.onClick.AddListener(() => OptionsPanel.Open(true));

            var restart = UiKit.NewButton("RestartButton", panel.transform, UiKit.ButtonColor, out restartLabel);
            Row((RectTransform)restart.transform, 420f, UiKit.ButtonHeight);
            restart.onClick.AddListener(OnRestart);

            var menu = UiKit.NewButton("MenuButton", panel.transform, UiKit.DangerColor, out menuLabel);
            Row((RectTransform)menu.transform, 550f, UiKit.ButtonHeight);
            menu.onClick.AddListener(OnBackToMenu);

            var quit = UiKit.NewButton("QuitButton", panel.transform, UiKit.DangerColor, out quitLabel);
            Row((RectTransform)quit.transform, 680f, UiKit.ButtonHeight);
            quit.onClick.AddListener(OnQuit);
        }

        private static void Row(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(60f, -top - height);
            rt.offsetMax = new Vector2(-60f, -top);
        }

        // ================= ACCIONES =================

        private void OnRestart()
        {
            ConfirmDialog.Show(Loc.T(OptionsKeys.PauseRestartConfirm), () =>
            {
                RunSummary.QuitByPlayer = false;
                SceneLoader.Load(SceneLoader.Game);   // GameManager devuelve el tiempo a 1 al destruirse
            });
        }

        private void OnBackToMenu()
        {
            ConfirmDialog.Show(Loc.T(OptionsKeys.PauseMenuConfirm), () => SceneLoader.Load(SceneLoader.MainMenu));
        }

        /// <summary>Lo que hacía el botón Salir del HUD: termina la partida como abandono y pasa por Game Over (con resumen).</summary>
        private void OnQuit()
        {
            ConfirmDialog.Show(Loc.T(OptionsKeys.PauseQuitConfirm), () =>
            {
                var flow = FindFirstObjectByType<GameFlow>();
                if (flow != null) flow.QuitGame();
                else
                {
                    RunSummary.QuitByPlayer = true;
                    if (GameManager.Instance != null) GameManager.Instance.QuitToGameOver();
                }
            });
        }

        private void RefreshTexts()
        {
            title.text = Loc.T(OptionsKeys.PauseTitle);
            resumeLabel.text = Loc.T(OptionsKeys.PauseResume);
            optionsLabel.text = Loc.T(OptionsKeys.PauseOptions);
            restartLabel.text = Loc.T(OptionsKeys.PauseRestart);
            menuLabel.text = Loc.T(OptionsKeys.PauseMenu);
            quitLabel.text = Loc.T(OptionsKeys.PauseQuit);
        }
    }
}
