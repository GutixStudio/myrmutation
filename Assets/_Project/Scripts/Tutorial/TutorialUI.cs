using System;
using Myrmutation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · La parte visible del tutorial, toda creada por código (no hace falta tocar ninguna escena):
    ///  · el globo de la Dra. Coleóptera, arriba en el centro, bajo la barra superior (el centro y los lados de abajo
    ///    quedan libres para el hormiguero y los paneles del HUD). Con su busto, el texto y dos botones: Saltar paso y
    ///    Saltar tutorial;
    ///  · una flecha que rebota junto a lo que hay que tocar y un marco que parpadea a su alrededor.
    ///
    /// El globo NO bloquea los toques (solo lo hacen sus botones): el jugador puede seguir pintando el túnel por debajo.
    /// En modo consejo (Tip) el globo entero se toca para cerrarlo. Todo usa tiempo sin escala (sigue vivo en pausa y en
    /// el modo Construcción). Medidas en la resolución de referencia 1920 × 1080, con los mínimos móviles de E11
    /// (texto desde 26, botones de 88 de alto).
    /// </summary>
    public sealed class TutorialUI : MonoBehaviour
    {
        public enum Mode { Hidden, Guide, Message, Tip }

        // ---- Medidas (px de referencia) ----
        private const float BubbleWidth = 1100f;
        private const float BubbleHeight = 232f;
        private const float BubbleTop = 112f;          // la barra superior mide 100
        private const float BubbleOffsetX = -120f;     // algo a la izquierda: el panel de sala (480 de ancho) queda a la derecha y no se tapa
        private const float BustSize = 150f;
        private const float ButtonWidth = 230f;
        private const float ButtonHeight = 88f;
        private const float ButtonGap = 8f;
        private const float Margin = 20f;
        private const float ArrowHeight = 70f;           // alto de la flecha en pantalla (el ancho sigue al dibujo)
        private const float FrameThickness = 6f;
        private const float FramePadding = 10f;
        private const float ArrowGap = 14f;

        private static readonly Color PanelColor = new Color(0.12f, 0.08f, 0.06f, 0.95f);
        private static readonly Color GoldColor = new Color(0.95f, 0.8f, 0.3f, 1f);
        private static readonly Color TextColor = new Color(0.97f, 0.94f, 0.86f, 1f);
        private static readonly Color ButtonColor = new Color(0.32f, 0.21f, 0.13f, 1f);

        public event Action SkipStepClicked;
        public event Action SkipAllClicked;
        public event Action TipClicked;

        public Mode CurrentMode { get; private set; } = Mode.Hidden;

        private RectTransform safe, bubble, buttonsRt, textRt, arrowRt, frameRt;
        private CanvasGroup bubbleGroup;
        private Button bubbleButton, skipStepButton, skipAllButton;
        private Image bubbleImage, arrowImage;
        private Image[] frameEdges;
        private TMP_Text text;
        private string shownText = "";
        private float shownAt;
        private TutorialTarget target;

        // ================= CREAR =================

        /// <summary>Crea la UI del tutorial (un Canvas propio por encima del HUD). Se destruye con la escena.</summary>
        public static TutorialUI Create()
        {
            var go = new GameObject("TutorialCanvas");
            return go.AddComponent<TutorialUI>();
        }

        private void Awake()
        {
            // La fuente del resto del HUD, para que el texto se vea igual.
            TMP_FontAsset font = null;
            Material fontMaterial = null;
            var any = FindFirstObjectByType<TMP_Text>();
            if (any != null) { font = any.font; fontMaterial = any.fontSharedMaterial; }

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;   // por encima del HUD; el aviso "Gira el móvil" (short.MaxValue) va por encima de todo
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;   // como el Canvas del juego
            gameObject.AddComponent<GraphicRaycaster>();

            // Raíz ajustada al área segura (muescas del móvil).
            safe = NewRect("Safe", transform);
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            safe.pivot = new Vector2(0.5f, 0.5f);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildFrame();
            BuildArrow();
            BuildBubble(font, fontMaterial);
            ApplyMode(Mode.Hidden);
        }

        private void BuildBubble(TMP_FontAsset font, Material fontMaterial)
        {
            bubble = NewRect("Bubble", safe);
            bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 1f);
            bubble.pivot = new Vector2(0.5f, 1f);
            bubble.sizeDelta = new Vector2(BubbleWidth, BubbleHeight);
            bubble.anchoredPosition = new Vector2(BubbleOffsetX, -BubbleTop);
            bubbleImage = bubble.gameObject.AddComponent<Image>();
            bubbleImage.color = PanelColor;
            bubbleImage.raycastTarget = false;
            var border = bubble.gameObject.AddComponent<Outline>();
            border.effectColor = GoldColor;
            border.effectDistance = new Vector2(4f, -4f);
            bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
            bubbleButton = bubble.gameObject.AddComponent<Button>();
            bubbleButton.transition = Selectable.Transition.None;
            bubbleButton.targetGraphic = bubbleImage;
            bubbleButton.onClick.AddListener(() => TipClicked?.Invoke());

            // Busto de la doctora.
            var bustRt = NewRect("Bust", bubble);
            bustRt.anchorMin = bustRt.anchorMax = new Vector2(0f, 0.5f);
            bustRt.pivot = new Vector2(0f, 0.5f);
            bustRt.anchoredPosition = new Vector2(Margin, 0f);
            bustRt.sizeDelta = new Vector2(BustSize, BustSize);
            var bust = bustRt.gameObject.AddComponent<Image>();
            bust.sprite = TutorialArt.Bust();
            bust.preserveAspect = true;
            bust.raycastTarget = false;

            // Texto.
            textRt = NewRect("Text", bubble);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            text = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            if (fontMaterial != null) text.fontSharedMaterial = fontMaterial;
            text.color = TextColor;
            text.richText = true;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 26f;
            text.fontSizeMax = 34f;
            text.raycastTarget = false;

            // Botones (solo en modo guía).
            buttonsRt = NewRect("Buttons", bubble);
            buttonsRt.anchorMin = buttonsRt.anchorMax = new Vector2(1f, 0.5f);
            buttonsRt.pivot = new Vector2(1f, 0.5f);
            buttonsRt.anchoredPosition = new Vector2(-Margin, 0f);
            buttonsRt.sizeDelta = new Vector2(ButtonWidth, ButtonHeight * 2f + ButtonGap);
            skipStepButton = NewButton("SkipStep", buttonsRt, true, font, fontMaterial);
            skipAllButton = NewButton("SkipAll", buttonsRt, false, font, fontMaterial);
            skipStepButton.onClick.AddListener(() => SkipStepClicked?.Invoke());
            skipAllButton.onClick.AddListener(() => SkipAllClicked?.Invoke());
            SetLabel(skipStepButton, TutorialTexts.Get(TutorialTexts.Keys.SkipStep));
            SetLabel(skipAllButton, TutorialTexts.Get(TutorialTexts.Keys.SkipAll));
        }

        private Button NewButton(string name, RectTransform parent, bool top, TMP_FontAsset font, Material fontMaterial)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            var labelRt = NewRect("Text", rt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(8f, 4f);
            labelRt.offsetMax = new Vector2(-8f, -4f);
            var label = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            if (fontMaterial != null) label.fontSharedMaterial = fontMaterial;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 24f;
            label.fontSizeMax = 30f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return button;
        }

        private static void SetLabel(Button button, string value)
        {
            var label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null) label.text = value;
        }

        private void BuildArrow()
        {
            arrowRt = NewRect("Arrow", safe);
            arrowRt.anchorMin = arrowRt.anchorMax = new Vector2(0.5f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0f);   // la punta (abajo en el dibujo) es el punto de giro y de posición
            Vector2 px = TutorialArt.ArrowPixels();
            arrowRt.sizeDelta = new Vector2(px.x / Mathf.Max(1f, px.y) * ArrowHeight, ArrowHeight);
            arrowImage = arrowRt.gameObject.AddComponent<Image>();
            arrowImage.sprite = TutorialArt.Arrow();
            arrowImage.preserveAspect = true;
            arrowImage.raycastTarget = false;
        }

        private void BuildFrame()
        {
            frameRt = NewRect("Frame", safe);
            frameRt.anchorMin = frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameEdges = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var edge = NewRect("Edge" + i, frameRt);
                edge.anchorMin = edge.anchorMax = new Vector2(0.5f, 0.5f);
                edge.pivot = new Vector2(0.5f, 0.5f);
                var img = edge.gameObject.AddComponent<Image>();
                img.color = GoldColor;
                img.raycastTarget = false;
                frameEdges[i] = img;
            }
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        // ================= MOSTRAR =================

        /// <summary>Paso de la guía: texto, botones de saltar y (si hay) flecha al objetivo.</summary>
        public void ShowGuide(string value, TutorialTarget spot)
        {
            SetText(value);
            target = spot;
            ApplyMode(Mode.Guide);
        }

        /// <summary>Mensaje de la doctora sin nada que hacer (al terminar un paso): sin botones ni flecha.</summary>
        public void ShowMessage(string value)
        {
            SetText(value);
            target = default;
            ApplyMode(Mode.Message);
        }

        /// <summary>Consejo suelto: sin flecha; tocar el globo lo cierra.</summary>
        public void ShowTip(string value)
        {
            SetText(value);
            target = default;
            ApplyMode(Mode.Tip);
        }

        /// <summary>Mueve la flecha (el objetivo puede cambiar o moverse en cada frame).</summary>
        public void SetTarget(TutorialTarget spot) => target = spot;

        public void Hide()
        {
            target = default;
            ApplyMode(Mode.Hidden);
        }

        private void SetText(string value)
        {
            value = value ?? "";
            if (value == shownText && CurrentMode != Mode.Hidden) return;
            shownText = value;
            text.text = value;
            shownAt = Time.unscaledTime;   // el globo "salta" al cambiar de texto
        }

        private void ApplyMode(Mode mode)
        {
            if (mode != CurrentMode && mode != Mode.Hidden && CurrentMode == Mode.Hidden) shownAt = Time.unscaledTime;
            CurrentMode = mode;
            bool visible = mode != Mode.Hidden;
            bubble.gameObject.SetActive(visible);
            if (!visible)
            {
                arrowRt.gameObject.SetActive(false);
                frameRt.gameObject.SetActive(false);
                shownText = "";
                return;
            }

            bool guide = mode == Mode.Guide;
            buttonsRt.gameObject.SetActive(guide);
            textRt.offsetMin = new Vector2(BustSize + Margin * 2f, 14f);
            textRt.offsetMax = new Vector2(guide ? -(ButtonWidth + Margin * 2f) : -Margin * 1.5f, -14f);

            // Solo se toca el globo entero en modo consejo; en los demás deja pasar los toques al juego.
            bool tappable = mode == Mode.Tip;
            bubbleImage.raycastTarget = tappable;
            bubbleButton.interactable = tappable;
        }

        // ================= CADA FRAME =================

        private void Update()
        {
            if (CurrentMode == Mode.Hidden) return;
            // Pequeña entrada: aparece y sube un poco (tiempo sin escala).
            float k = Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.18f);
            bubbleGroup.alpha = k;
            bubble.anchoredPosition = new Vector2(BubbleOffsetX, -BubbleTop + (1f - k) * 24f);
        }

        private void LateUpdate()
        {
            bool point = CurrentMode == Mode.Guide && target.Valid;
            if (arrowRt.gameObject.activeSelf != point) arrowRt.gameObject.SetActive(point);
            if (frameRt.gameObject.activeSelf != point) frameRt.gameObject.SetActive(point);
            if (!point) return;
            PlaceArrow();
        }

        private bool ToLocal(Vector2 screen, out Vector2 local) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, screen, null, out local);

        private void PlaceArrow()
        {
            Rect r = target.ScreenRect;
            if (!ToLocal(new Vector2(r.xMin, r.yMin), out var a) || !ToLocal(new Vector2(r.xMax, r.yMax), out var b)) return;
            Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            Vector2 center = (min + max) * 0.5f;
            Vector2 half = (max - min) * 0.5f + Vector2.one * FramePadding;

            // Marco que parpadea alrededor del objetivo.
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f);
            var c = new Color(GoldColor.r, GoldColor.g, GoldColor.b, pulse);
            frameRt.anchoredPosition = center;
            SetEdge(0, new Vector2(0f, half.y), new Vector2(half.x * 2f + FrameThickness, FrameThickness), c);    // arriba
            SetEdge(1, new Vector2(0f, -half.y), new Vector2(half.x * 2f + FrameThickness, FrameThickness), c);   // abajo
            SetEdge(2, new Vector2(-half.x, 0f), new Vector2(FrameThickness, half.y * 2f + FrameThickness), c);   // izquierda
            SetEdge(3, new Vector2(half.x, 0f), new Vector2(FrameThickness, half.y * 2f + FrameThickness), c);    // derecha

            // Flecha: por el lado del objetivo que mira al centro de la pantalla, apuntando hacia él.
            Rect screen = safe.rect;
            Vector2 d = center - screen.center;
            float nx = Mathf.Abs(d.x) / Mathf.Max(1f, screen.width * 0.5f);
            float ny = Mathf.Abs(d.y) / Mathf.Max(1f, screen.height * 0.5f);
            Vector2 dir;
            if (nx < 0.12f && ny < 0.12f) dir = Vector2.down;
            else if (nx > ny) dir = new Vector2(Mathf.Sign(d.x), 0f);
            else dir = new Vector2(0f, Mathf.Sign(d.y));

            float extent = Mathf.Abs(dir.x) * half.x + Mathf.Abs(dir.y) * half.y;
            float bob = (Mathf.Sin(Time.unscaledTime * 7f) * 0.5f + 0.5f) * 14f;   // se acerca y se aleja del objetivo
            Vector2 tip = center - dir * (extent + ArrowGap) + dir * bob;
            tip.x = Mathf.Clamp(tip.x, screen.xMin + Margin, screen.xMax - Margin);
            tip.y = Mathf.Clamp(tip.y, screen.yMin + Margin, screen.yMax - Margin);

            arrowRt.anchoredPosition = tip;
            arrowRt.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.down, dir));   // el dibujo apunta hacia abajo
        }

        private void SetEdge(int i, Vector2 position, Vector2 size, Color color)
        {
            var rt = (RectTransform)frameEdges[i].transform;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            frameEdges[i].color = color;
        }
    }
}
