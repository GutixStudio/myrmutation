using System;
using Myrmutation.Core;
using Myrmutation.Genetics;
using Myrmutation.Localization;
using Myrmutation.Onboarding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · Opciones: volumen de la música y de los efectos, idioma, repetir el tutorial y borrar el progreso del Mirmecodex.
    /// Sirven las mismas desde el menú principal y desde la pausa de la partida (Open).
    ///
    ///  · Se crea sola la primera vez que se abre y vive lo que dure la escena: no hay que poner nada en ninguna escena.
    ///  · Todo lo que se elige se guarda: los volúmenes (SoundSettings, al soltar el deslizador y al cerrar), el idioma (Loc), y el
    ///    Mirmecodex y el tutorial ya se guardaban solos.
    ///  · Lo que no se puede deshacer pide confirmación. En partida, "Repetir tutorial" la pide también (empieza una partida nueva).
    ///  · Medidas pensadas para el móvil: botones de 100 de alto, texto de 36, agarre del deslizador de 80.
    ///  · Esc (atrás en Android) las cierra; en la partida lo gestiona PauseMenu.
    /// </summary>
    public class OptionsPanel : MonoBehaviour
    {
        public static OptionsPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.shown;

        /// <summary>Segundos sin tocar el deslizador antes de escribir el volumen en disco.</summary>
        private const float SaveDelay = 0.6f;

        private RectTransform root;          // todo lo visible; se apaga al cerrar
        private bool shown;
        private bool inGame;
        private Action onClosed;
        private bool volumeDirty;
        private float saveAt;
        private string statusKey = "";

        private TMP_Text title, musicLabel, sfxLabel, musicValue, sfxValue, languageLabel, replayLabel, clearLabel, status, closeLabel;
        private Slider musicSlider, sfxSlider;

        // ================= ABRIR / CERRAR =================

        /// <summary>Abre las opciones (las crea si hace falta). 'inGame' = desde la pausa de la partida. 'onClosed' se avisa al cerrar.</summary>
        public static void Open(bool inGame, Action onClosed = null)
        {
            if (Instance == null) new GameObject("OptionsCanvas").AddComponent<OptionsPanel>();
            Instance.Show(inGame, onClosed);
        }

        public void Close()
        {
            if (!shown) return;
            shown = false;
            root.gameObject.SetActive(false);
            SaveNow();
            var callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        private void Show(bool fromGame, Action closed)
        {
            inGame = fromGame;
            onClosed = closed;
            statusKey = "";
            musicSlider.SetValueWithoutNotify(SoundSettings.Music);
            sfxSlider.SetValueWithoutNotify(SoundSettings.Sfx);
            RefreshTexts();
            root.gameObject.SetActive(true);
            shown = true;
        }

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            UiKit.GrabFont();
            root = UiKit.SetupOverlay(gameObject, 520);
            Build();
            root.gameObject.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);

        private void OnDisable() => EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);

        private void OnDestroy()
        {
            SaveNow();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (volumeDirty && Time.unscaledTime >= saveAt) SaveNow();
            // En la partida el Esc lo reparte PauseMenu; en el menú principal, aquí.
            if (shown && PauseMenu.Instance == null && UiStack.BackPressed) UiStack.HandleBack();
        }

        private void OnLanguageChanged(LanguageChanged e)
        {
            if (root != null) RefreshTexts();
        }

        private void SaveNow()
        {
            if (!volumeDirty) return;
            volumeDirty = false;
            SoundSettings.Save();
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
            prt.sizeDelta = new Vector2(1040f, 920f);
            prt.anchoredPosition = Vector2.zero;
            var frame = panel.gameObject.AddComponent<Outline>();
            frame.effectColor = UiKit.GoldColor;
            frame.effectDistance = new Vector2(4f, -4f);

            title = NewText(panel.transform, "Title", UiKit.TitleSize, TextAlignmentOptions.Center, UiKit.GoldColor);
            Row(title.rectTransform, 30f, 80f, 40f, 40f);

            // Música y efectos: etiqueta, deslizador y porcentaje.
            musicLabel = NewText(panel.transform, "MusicLabel", UiKit.TextSize, TextAlignmentOptions.MidlineLeft, UiKit.TextColor);
            Side(musicLabel.rectTransform, 135f, 90f, 40f, 280f, false);
            musicSlider = UiKit.NewSlider("MusicSlider", panel.transform);
            Row((RectTransform)musicSlider.transform, 135f, 90f, 340f, 200f);
            musicValue = NewText(panel.transform, "MusicValue", UiKit.TextSize, TextAlignmentOptions.MidlineRight, UiKit.TextColor);
            Side(musicValue.rectTransform, 135f, 90f, 40f, 150f, true);
            musicSlider.onValueChanged.AddListener(v => OnVolume(true, v));

            sfxLabel = NewText(panel.transform, "SfxLabel", UiKit.TextSize, TextAlignmentOptions.MidlineLeft, UiKit.TextColor);
            Side(sfxLabel.rectTransform, 240f, 90f, 40f, 280f, false);
            sfxSlider = UiKit.NewSlider("SfxSlider", panel.transform);
            Row((RectTransform)sfxSlider.transform, 240f, 90f, 340f, 200f);
            sfxValue = NewText(panel.transform, "SfxValue", UiKit.TextSize, TextAlignmentOptions.MidlineRight, UiKit.TextColor);
            Side(sfxValue.rectTransform, 240f, 90f, 40f, 150f, true);
            sfxSlider.onValueChanged.AddListener(v => OnVolume(false, v));

            // Idioma: el botón de E23 alterna ES ⇄ EN y se rotula solo con el idioma actual.
            languageLabel = NewText(panel.transform, "LanguageLabel", UiKit.TextSize, TextAlignmentOptions.MidlineLeft, UiKit.TextColor);
            Side(languageLabel.rectTransform, 350f, UiKit.ButtonHeight, 40f, 280f, false);
            var language = UiKit.NewButton("LanguageButton", panel.transform, UiKit.ButtonColor, out _);
            Row((RectTransform)language.transform, 350f, UiKit.ButtonHeight, 340f, 40f);
            language.gameObject.AddComponent<LanguageToggle>();

            // Repetir tutorial.
            var replay = UiKit.NewButton("ReplayTutorialButton", panel.transform, UiKit.ButtonColor, out replayLabel);
            Row((RectTransform)replay.transform, 470f, UiKit.ButtonHeight, 40f, 40f);
            replay.onClick.AddListener(OnReplay);

            // Borrar el progreso del Mirmecodex.
            var clear = UiKit.NewButton("ClearCodexButton", panel.transform, UiKit.DangerColor, out clearLabel);
            Row((RectTransform)clear.transform, 590f, UiKit.ButtonHeight, 40f, 40f);
            clear.onClick.AddListener(OnClearCodex);

            status = NewText(panel.transform, "Status", 32f, TextAlignmentOptions.Center, UiKit.DimTextColor);
            Row(status.rectTransform, 700f, 60f, 40f, 40f);

            var close = UiKit.NewButton("CloseButton", panel.transform, UiKit.ButtonColor, out closeLabel);
            Row((RectTransform)close.transform, 790f, UiKit.ButtonHeight, 240f, 240f);
            close.onClick.AddListener(Close);
        }

        private static TMP_Text NewText(Transform parent, string name, float size, TextAlignmentOptions align, Color color) =>
            UiKit.Label(name, parent, size, align, color);

        /// <summary>Un rectángulo a 'top' píxeles del borde de arriba del panel, de 'height' de alto y de 'left' a 'right' de ancho (márgenes).</summary>
        private static void Row(RectTransform rt, float top, float height, float left, float right)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Un rectángulo de ancho fijo, pegado al borde izquierdo (o al derecho) del panel con ese margen.</summary>
        private static void Side(RectTransform rt, float top, float height, float margin, float width, bool fromRight)
        {
            float x = fromRight ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(x, 1f);
            rt.pivot = new Vector2(x, 1f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(fromRight ? -margin : margin, -top);
        }

        // ================= ACCIONES =================

        private void OnVolume(bool music, float value)
        {
            if (music) SoundSettings.SetMusic(value); else SoundSettings.SetSfx(value);
            volumeDirty = true;
            saveAt = Time.unscaledTime + SaveDelay;
            RefreshValues();
        }

        private void OnReplay()
        {
            if (inGame) ConfirmDialog.Show(Loc.T(OptionsKeys.OptionsReplayConfirm), TutorialBootstrap.Replay);
            else TutorialBootstrap.Replay();
        }

        private void OnClearCodex()
        {
            ConfirmDialog.Show(Loc.T(OptionsKeys.ClearCodexConfirm), () =>
            {
                Mirmecodex.Clear();
                statusKey = OptionsKeys.OptionsCodexCleared;
                RefreshTexts();
            });
        }

        // ================= TEXTOS =================

        private void RefreshTexts()
        {
            title.text = Loc.T(OptionsKeys.OptionsTitle);
            musicLabel.text = Loc.T(OptionsKeys.OptionsMusic);
            sfxLabel.text = Loc.T(OptionsKeys.OptionsSfx);
            languageLabel.text = Loc.T(OptionsKeys.OptionsLanguage);
            replayLabel.text = Loc.T(OptionsKeys.ReplayTutorial);
            clearLabel.text = Loc.T(OptionsKeys.OptionsClearCodex);
            closeLabel.text = Loc.T(OptionsKeys.Close);
            status.text = string.IsNullOrEmpty(statusKey) ? "" : Loc.T(statusKey);
            RefreshValues();
        }

        private void RefreshValues()
        {
            musicValue.text = Loc.T(OptionsKeys.OptionsPercent, Mathf.RoundToInt(SoundSettings.Music * 100f));
            sfxValue.text = Loc.T(OptionsKeys.OptionsPercent, Mathf.RoundToInt(SoundSettings.Sfx * 100f));
        }
    }
}
