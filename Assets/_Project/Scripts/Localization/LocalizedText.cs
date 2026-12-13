using Myrmutation.Core;
using TMPro;
using UnityEngine;

namespace Myrmutation.Localization
{
    /// <summary>
    /// E23 · Texto fijo localizado para prefabs: se pone junto al TextMeshPro, se escribe la clave en el inspector y
    /// el texto se rellena al activarse y cada vez que cambia el idioma. Sin código.
    /// Para textos con parámetros o que cambian en juego, mejor Loc.T desde el script que los pinta.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedText : MonoBehaviour
    {
        [SerializeField, Tooltip("Clave de Localization.csv, p. ej. ui.menu.play")]
        private string key;

        private TMP_Text label;

        public string Key
        {
            get => key;
            set { key = value; Refresh(); }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);
            Refresh();
        }

        private void OnDisable() => EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);

        private void OnLanguageChanged(LanguageChanged e) => Refresh();

        public void Refresh()
        {
            if (string.IsNullOrEmpty(key)) return;
            if (label == null) label = GetComponent<TMP_Text>();
            label.text = Loc.T(key);
        }
    }
}
