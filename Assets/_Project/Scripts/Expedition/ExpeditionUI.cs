using Myrmutation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.Expedition
{
    /// <summary>
    /// Panel de expedición (D4): elegir cuántas hormigas van con − / + (empieza en 1; sin apuntadas, de 1 a las obreras sin
    /// sala; con apuntadas, bloqueado en cuántas pueden ir),
    /// botón "Enviar expedición", estado (disponible con la estimación del botín / fuera / invierno) y aviso de lo que han traído.
    /// Todas las referencias son opcionales salvo sendButton. Va en un Canvas (prefab ExpeditionPanel).
    /// </summary>
    public class ExpeditionUI : MonoBehaviour
    {
        [Header("Grupo")]
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private TMP_Text countText;

        [Header("Enviar")]
        [SerializeField] private Button sendButton;
        [SerializeField] private TMP_Text sendButtonText;

        [Header("Estado")]
        [Tooltip("En casa · ~18–24 hojas · 45 % presa / Fuera: 12 s / motivo por el que no se puede")]
        [SerializeField] private TMP_Text statusText;
        [Tooltip("Opcional: obreras disponibles y apuntadas")]
        [SerializeField] private TMP_Text infoText;
        [Tooltip("Opcional: Image con Image Type = Filled para el progreso de la expedición")]
        [SerializeField] private Image progressFill;
        [Tooltip("Opcional: objeto que se muestra solo con la expedición fuera (p. ej. la barra con su fondo). Vacío = progressFill")]
        [SerializeField] private GameObject progressBar;
        [Tooltip("Opcional: presas guardadas")]
        [SerializeField] private TMP_Text preyCountText;

        [Header("Aviso al volver")]
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private float resultSeconds = 4f;

        private int count;
        private float resultTimer;
        private float refreshTimer;

        private ExpeditionSystem Sys => ExpeditionSystem.Instance;

        private void Awake()
        {
            count = ExpeditionSystem.MinGroup;
            if (minusButton != null) minusButton.onClick.AddListener(() => ChangeCount(-1));
            if (plusButton != null) plusButton.onClick.AddListener(() => ChangeCount(+1));
            if (sendButton != null) sendButton.onClick.AddListener(OnSendClicked);
            if (resultText != null) resultText.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ExpeditionReturned>(OnReturned);
            EventBus.Subscribe<PreyStockChanged>(OnPreyChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ExpeditionReturned>(OnReturned);
            EventBus.Unsubscribe<PreyStockChanged>(OnPreyChanged);
        }

        private void Update()
        {
            // La UI usa tiempo sin escalar (sigue viva en pausa).
            if (resultTimer > 0f)
            {
                resultTimer -= Time.unscaledDeltaTime;
                if (resultTimer <= 0f && resultText != null) resultText.gameObject.SetActive(false);
            }

            if (progressFill != null && Sys != null) progressFill.fillAmount = Sys.Progress01;

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.25f;
            Refresh();
        }

        private void ChangeCount(int delta)
        {
            if (Locked) return;
            count = Mathf.Clamp(count + delta, ExpeditionSystem.MinGroup, MaxCount);
            Refresh();
        }

        private void OnSendClicked()
        {
            if (Sys != null && Sys.Send(count)) Refresh();
        }

        /// <summary>Con apuntadas el contador se bloquea: salen ellas.</summary>
        private bool Locked => Sys != null && Sys.HasVolunteers;

        /// <summary>Sin apuntadas, como mucho las obreras sin sala (mientras hay una fuera no se baja el número elegido).</summary>
        private int MaxCount => Sys == null ? ExpeditionSystem.MinGroup
            : Mathf.Max(ExpeditionSystem.MinGroup, Sys.IsAway ? Mathf.Max(count, Sys.CountUnassigned()) : Sys.CountUnassigned());

        private void Refresh()
        {
            if (Locked) count = Mathf.Max(ExpeditionSystem.MinGroup, Sys.VolunteersReady);
            else if (Sys != null) count = Mathf.Clamp(count, ExpeditionSystem.MinGroup, MaxCount);   // si nacen o mueren obreras
            if (countText != null) countText.text = count.ToString();
            SetInteractable(minusButton, !Locked && count > ExpeditionSystem.MinGroup);
            SetInteractable(plusButton, !Locked && count < MaxCount);

            if (Sys == null)
            {
                if (sendButton != null) sendButton.interactable = false;
                if (statusText != null) statusText.text = Loc.T("exp.ui.missing");
                return;
            }

            bool canSend = Sys.CanSendAuto(count, out var reason);
            if (sendButton != null) sendButton.interactable = canSend;
            if (sendButtonText != null) sendButtonText.text = Loc.T("exp.ui.send");

            if (statusText != null)
            {
                if (Sys.IsAway) statusText.text = Loc.T("exp.ui.away", Sys.AntsAway.Count, Mathf.CeilToInt(Sys.TimeLeft));
                else if (!canSend) statusText.text = reason;
                else statusText.text = $"{GroupText()} · {Sys.Estimate(count)}";   // D10: "~18–24 hojas · 45 % presa"
            }

            var bar = progressBar != null ? progressBar : progressFill != null ? progressFill.gameObject : null;
            if (bar != null && bar.activeSelf != Sys.IsAway) bar.SetActive(Sys.IsAway);
            if (infoText != null)
                infoText.text = Loc.T("exp.ui.info", Sys.CountUnassigned(), Sys.Volunteers.Count, Sys.CountHungry());
            if (preyCountText != null) preyCountText.text = Loc.T("exp.ui.preys", Sys.PreyCount);
        }

        /// <summary>Cuántas salen, antes de enviar: "Sale 1 (apuntada)" / "Salen 3 (libres)". Libres = obreras sin sala.</summary>
        private string GroupText()
        {
            string key = Locked ? (count == 1 ? "exp.ui.group.volunteer.one" : "exp.ui.group.volunteer.many")
                                : (count == 1 ? "exp.ui.group.free.one" : "exp.ui.group.free.many");
            return Loc.T(key, count);
        }

        /// <summary>El tinte del botón solo oscurece el fondo: el signo también se apaga para que se vea desactivado.</summary>
        private static void SetInteractable(Button button, bool on)
        {
            if (button == null) return;
            button.interactable = on;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.alpha = on ? 1f : DisabledLabelAlpha;
        }

        private const float DisabledLabelAlpha = 0.35f;

        private void OnPreyChanged(PreyStockChanged e)
        {
            if (preyCountText != null) preyCountText.text = Loc.T("exp.ui.preys", e.Count);
        }

        private void OnReturned(ExpeditionReturned e)
        {
            Refresh();
            if (resultText == null) return;
            int preys = e.Preys != null ? e.Preys.Count : 0;
            string leaves = e.Leaves == 1 ? Loc.T("exp.ui.leaf.one") : Loc.T("exp.ui.leaf.many", e.Leaves);
            resultText.text = preys == 0 ? Loc.T("exp.ui.result.none", leaves)
                : preys == 1 ? Loc.T("exp.ui.result.one", leaves, e.Prey.LocName())
                : Loc.T("exp.ui.result.many", leaves, preys);
            resultText.gameObject.SetActive(true);
            resultTimer = resultSeconds;
        }
    }
}
