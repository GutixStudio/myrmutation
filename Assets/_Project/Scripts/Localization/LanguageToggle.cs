using Myrmutation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.Localization
{
    /// <summary>
    /// E23 · Botón de idioma listo para el menú de opciones (E25): se pone en un Button y al pulsarlo alterna ES ⇄ EN
    /// (Loc.SetLanguage lo guarda). Su texto muestra el idioma actual ("Español" / "English", claves lang.es / lang.en).
    /// Recomendado en el menú principal: lo construido por código en la partida no se redibuja al cambiar de idioma.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class LanguageToggle : MonoBehaviour
    {
        [SerializeField, Tooltip("Texto del botón (vacío = el primer TMP_Text hijo)")]
        private TMP_Text label;

        private void Awake()
        {
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);
            GetComponent<Button>().onClick.AddListener(Toggle);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);
            Refresh();
        }

        private void OnDisable() => EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);

        private void OnLanguageChanged(LanguageChanged e) => Refresh();

        public void Toggle() => Loc.SetLanguage(Loc.Current == Language.Es ? Language.En : Language.Es);

        private void Refresh()
        {
            if (label != null) label.text = Loc.T("lang." + Loc.CurrentCode);
        }
    }
}
