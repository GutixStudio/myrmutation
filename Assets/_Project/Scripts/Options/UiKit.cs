using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.UI;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · Piezas de interfaz que se crean por código (la pausa y las opciones no tocan ninguna escena): lienzo, cajas, textos,
    /// botones y deslizadores. Medidas para móvil sobre la resolución de referencia 1920×1080: botones de al menos 88 de alto y
    /// textos de al menos 32.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color PanelColor = new Color(0.12f, 0.08f, 0.06f, 0.97f);
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
        public static readonly Color ButtonColor = new Color(0.36f, 0.25f, 0.17f, 1f);
        public static readonly Color DangerColor = new Color(0.55f, 0.22f, 0.18f, 1f);
        public static readonly Color TrackColor = new Color(0.20f, 0.14f, 0.10f, 1f);
        public static readonly Color TextColor = new Color(0.95f, 0.92f, 0.87f, 1f);
        public static readonly Color DimTextColor = new Color(0.75f, 0.70f, 0.62f, 1f);
        public static readonly Color GoldColor = new Color(0.95f, 0.8f, 0.3f, 1f);

        public const float TextSize = 36f;
        public const float TitleSize = 52f;
        public const float ButtonHeight = 100f;

        // La fuente del resto de la interfaz, para que el texto se vea igual.
        private static TMP_FontAsset font;
        private static Material fontMaterial;

        /// <summary>Busca la fuente de algún texto de la escena (llamar al crear la interfaz).</summary>
        public static void GrabFont()
        {
            var any = Object.FindFirstObjectByType<TMP_Text>(FindObjectsInactive.Include);
            if (any == null) return;
            font = any.font;
            fontMaterial = any.fontSharedMaterial;
        }

        /// <summary>
        /// Convierte un objeto en un lienzo a pantalla completa por encima del HUD y devuelve su raíz, ajustada al área segura del
        /// móvil. Orden de capas: el tutorial va en 400, la pausa en 500, las opciones en 520 y las confirmaciones en 600.
        /// </summary>
        public static RectTransform SetupOverlay(GameObject canvasObject, int sortingOrder)
        {
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;   // como el Canvas del juego
            canvasObject.AddComponent<GraphicRaycaster>();

            var safe = NewRect("Safe", canvasObject.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            return safe;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Caja de color. Por defecto recibe los toques (un fondo que tapa lo de debajo).</summary>
        public static Image Box(string name, Transform parent, Color color, bool blocksTouches = true)
        {
            var rt = NewRect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksTouches;
            return image;
        }

        public static TMP_Text Label(string name, Transform parent, float size, TextAlignmentOptions alignment, Color color)
        {
            var rt = NewRect(name, parent);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            if (fontMaterial != null) label.fontSharedMaterial = fontMaterial;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.richText = true;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Botón con su texto centrado. El rectángulo lo coloca quien lo llama.</summary>
        public static Button NewButton(string name, Transform parent, Color color, out TMP_Text label)
        {
            var image = Box(name, parent, color);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;

            label = Label("Text", image.transform, TextSize, TextAlignmentOptions.Center, TextColor);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(16f, 6f);
            label.rectTransform.offsetMax = new Vector2(-16f, -6f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 28f;
            label.fontSizeMax = TextSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        /// <summary>
        /// Deslizador de 0 a 1 con una barra gruesa y un agarre de 80 de alto (cómodo con el dedo). El rectángulo lo coloca quien
        /// lo llama (de alto, 90); el agarre y el relleno los mueve el propio Slider.
        /// </summary>
        public static Slider NewSlider(string name, Transform parent)
        {
            var root = NewRect(name, parent);
            var slider = root.gameObject.AddComponent<Slider>();

            // Barra de fondo (también recibe el toque para saltar a ese punto).
            var track = Box("Track", root, TrackColor);
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.offsetMin = new Vector2(0f, -18f);
            track.rectTransform.offsetMax = new Vector2(0f, 18f);

            // Relleno: el Slider ajusta su ancho según el valor, dentro de la zona del agarre.
            var fillArea = NewRect("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(30f, -18f);
            fillArea.offsetMax = new Vector2(-30f, 18f);
            var fill = Box("Fill", fillArea, GoldColor, false);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero;

            // Agarre.
            var handleArea = NewRect("Handle Slide Area", root);
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.offsetMin = new Vector2(30f, -40f);
            handleArea.offsetMax = new Vector2(-30f, 40f);
            var handle = Box("Handle", handleArea, TextColor);
            handle.rectTransform.anchorMin = Vector2.zero;
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(60f, 0f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            return slider;
        }
    }
}
