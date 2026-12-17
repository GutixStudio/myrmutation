using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · Ventana de "¿seguro?" para lo que no se puede deshacer (reiniciar, volver al menú, borrar el Mirmecodex…).
    /// Se crea al pedirla y se destruye al cerrarla. Aceptar hace lo pedido; Cancelar (o Esc) no hace nada.
    /// </summary>
    public class ConfirmDialog : MonoBehaviour
    {
        public static ConfirmDialog Current { get; private set; }
        public static bool IsOpen => Current != null;

        private Action onAccept;

        /// <summary>Enseña 'message' con Aceptar y Cancelar. Si ya había una abierta, la sustituye.</summary>
        public static void Show(string message, Action onAccept)
        {
            if (Current != null) Destroy(Current.gameObject);
            var go = new GameObject("ConfirmDialogCanvas");
            var dialog = go.AddComponent<ConfirmDialog>();
            dialog.Build(message, onAccept);
            Current = dialog;
        }

        public void Cancel() => Close();

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Close()
        {
            if (Current == this) Current = null;
            Destroy(gameObject);
        }

        private void Build(string message, Action accept)
        {
            onAccept = accept;
            UiKit.GrabFont();
            var safe = UiKit.SetupOverlay(gameObject, 600);

            var backdrop = UiKit.Box("Backdrop", safe, UiKit.DimColor);
            UiKit.Stretch(backdrop.rectTransform);

            var panel = UiKit.Box("Panel", safe, UiKit.PanelColor);
            Center(panel.rectTransform, new Vector2(1000f, 460f));
            var frame = panel.gameObject.AddComponent<Outline>();
            frame.effectColor = UiKit.GoldColor;
            frame.effectDistance = new Vector2(4f, -4f);

            var text = UiKit.Label("Message", panel.transform, UiKit.TextSize, TextAlignmentOptions.Center, UiKit.TextColor);
            text.text = message;
            var tr = text.rectTransform;
            tr.anchorMin = new Vector2(0f, 0f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.offsetMin = new Vector2(48f, 170f);
            tr.offsetMax = new Vector2(-48f, -40f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 30f;
            text.fontSizeMax = UiKit.TextSize;

            var yes = UiKit.NewButton("Accept", panel.transform, UiKit.DangerColor, out var yesLabel);
            yesLabel.text = Loc.T(OptionsKeys.Accept);
            PlaceBottom(yes.GetComponent<RectTransform>(), -230f);
            yes.onClick.AddListener(() =>
            {
                var action = onAccept;
                Close();
                action?.Invoke();
            });

            var no = UiKit.NewButton("Cancel", panel.transform, UiKit.ButtonColor, out var noLabel);
            noLabel.text = Loc.T(OptionsKeys.Cancel);
            PlaceBottom(no.GetComponent<RectTransform>(), 230f);
            no.onClick.AddListener(Close);
        }

        private static void Center(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
        }

        private static void PlaceBottom(RectTransform rt, float x)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(420f, UiKit.ButtonHeight);
            rt.anchoredPosition = new Vector2(x, 40f);
        }
    }
}
