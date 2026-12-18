using System.Collections.Generic;
using System.Text;
using Myrmutation.Colony;
using Myrmutation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.UI
{
    /// <summary>
    /// A5 · Barra de la Guardería en el HUD: muestra las crías y deja elegir casta (Menor / Media / Mayor).
    /// B12 · Elegir casta encarga un huevo a la reina (Queen.OrderEgg): lo pone en la Sala Real y una obrera lo trae.
    /// El botón dice lo que cuesta (huevo + criar la casta) y solo se activa si la reina puede ponerlo ya (Guardería
    /// construida, hueco libre y comida). También dice cuántos hay encargados o de camino, y avisa si un huevo espera a
    /// una obrera libre.
    /// </summary>
    public class NurseryUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text statusText;

        [Header("Botones de casta (texto: se rellena solo con el coste)")]
        [SerializeField] private Button minorButton;
        [SerializeField] private Button mediaButton;
        [SerializeField] private Button majorButton;

        [Tooltip("Objeto que parpadea/se muestra cuando hay una larva esperando (opcional)")]
        [SerializeField] private GameObject waitingHighlight;

        private float refreshTimer;

        // Protección: si por error hay dos NurseryUI con los mismos botones, cada clic alimentaría
        // dos larvas. Solo se queda activo uno (el que tenga Waiting Highlight, o el primero).
        private static readonly List<NurseryUI> instances = new List<NurseryUI>();

        private void Awake() => instances.Add(this);
        private void OnDestroy()
        {
            instances.Remove(this);
            EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);
        }

        private static NurseryUI Primary()
        {
            NurseryUI first = null;
            foreach (var n in instances)
            {
                if (n == null) continue;
                if (n.waitingHighlight != null) return n;
                if (first == null) first = n;
            }
            return first;
        }

        private void Start()
        {
            if (Primary() != this)
            {
                Debug.LogWarning("[NurseryUI] Hay más de un NurseryUI en la escena; se desactiva este (quítalo).", this);
                enabled = false;
                return;
            }

            if (minorButton != null) minorButton.onClick.AddListener(() => Order(CasteType.Minor));
            if (mediaButton != null) mediaButton.onClick.AddListener(() => Order(CasteType.Media));
            if (majorButton != null) majorButton.onClick.AddListener(() => Order(CasteType.Major));

            SetLabels();
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);   // E23
            Refresh();
        }

        private void OnLanguageChanged(LanguageChanged e) { SetLabels(); Refresh(); }

        private void SetLabels()
        {
            SetLabel(minorButton, CasteType.Minor, CasteType.Minor.LocName());
            SetLabel(mediaButton, CasteType.Media, CasteType.Media.LocName());
            SetLabel(majorButton, CasteType.Major, CasteType.Major.LocName());
        }

        private void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.25f;
            Refresh();
        }

        // ---------- Acciones ----------
        // B12: elegir casta encarga el huevo a la reina (paga y reserva el hueco).
        private void Order(CasteType type)
        {
            var nursery = Nursery.Instance;
            var queen = Queen.Current;
            if (nursery == null || queen == null) return;
            queen.OrderEgg(nursery.GetCaste(type));
            Refresh();
        }

        // ---------- Visual ----------
        private void Refresh()
        {
            var nursery = Nursery.Instance;
            if (nursery == null)
            {
                if (statusText != null) statusText.text = Loc.T("nursery.none");
                SetInteractable(null, null);
                return;
            }

            SetLabels();   // el coste depende de la reina, que puede despertar después que este panel
            var queen = Queen.Current;
            var transport = BroodTransport.Instance;
            int ordered = queen != null ? queen.PendingOrders : 0;
            int onTheWay = transport != null ? transport.InTransit : 0;
            int total = nursery.AllBrood.Count + nursery.Incoming;
            bool canOrder = CanOrderAny(nursery, queen);

            int eggs = 0, larvae = 0, waiting = 0, pupae = 0;
            foreach (var b in nursery.AllBrood)
            {
                switch (b.Stage)
                {
                    case BroodStage.Egg: eggs++; break;
                    case BroodStage.Larva: larvae++; if (b.NeedsFood) waiting++; break;
                    case BroodStage.Pupa: pupae++; break;
                }
            }

            if (statusText != null)
            {
                var sb = new StringBuilder();
                sb.Append(Loc.T("nursery.count", total, nursery.Capacity));
                sb.Append(Loc.T("nursery.brood", eggs, larvae, pupae));
                if (ordered + onTheWay > 0) sb.Append("\n" + Loc.T("nursery.incoming", ordered, onTheWay));
                if (transport != null && transport.AnyWaitingForCarrier) sb.Append($"\n<color=#FFD24A>{Loc.T("nursery.noCarrier")}</color>");
                else if (total == 0 && canOrder) sb.Append($"\n<color=#FFD24A>{Loc.T("nursery.pick")}</color>");
                // Huevos sin casta (solo de pruebas, BroodTester): la larva espera a que se la alimente.
                if (waiting > 0) sb.Append($"\n<color=#FFD24A>{Loc.T(waiting == 1 ? "nursery.waiting.one" : "nursery.waiting.many", waiting)}</color>");
                // D11 · Biomasa: si acelera la cría, se dice aquí (se activa en el panel de la Guardería)
                if (nursery.IsBoosting)
                    sb.Append($"\n<color=#7DC259>{Loc.T("nursery.boosting", nursery.BiomassSpeedMultiplier.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', Loc.DecimalSeparator), Mathf.RoundToInt(nursery.BiomassPerMinute))}</color>");
                statusText.text = sb.ToString();
            }

            // El "!" de la pestaña: la Guardería está vacía y se puede encargar un huevo.
            if (waitingHighlight != null) waitingHighlight.SetActive(total == 0 && canOrder);
            SetInteractable(nursery, queen);
        }

        private static bool CanOrderAny(Nursery nursery, Queen queen)
        {
            if (nursery == null || queen == null) return false;
            foreach (var c in nursery.Castes) if (queen.CanOrder(c)) return true;
            return false;
        }

        private void SetInteractable(Nursery nursery, Queen queen)
        {
            Set(minorButton, CasteType.Minor);
            Set(mediaButton, CasteType.Media);
            Set(majorButton, CasteType.Major);

            void Set(Button b, CasteType type)
            {
                if (b == null) return;
                b.interactable = nursery != null && queen != null && queen.CanOrder(nursery.GetCaste(type));
            }
        }

        private static void SetLabel(Button b, CasteType type, string label)
        {
            if (b == null) return;
            var text = b.GetComponentInChildren<TMP_Text>();
            var caste = Nursery.Instance != null ? Nursery.Instance.GetCaste(type) : null;
            int cost = caste == null ? 0 : Queen.Current != null ? Queen.Current.OrderCost(caste) : caste.foodCostToRaise;
            string want = caste != null ? $"{label} ({cost})" : label;
            if (text != null && text.text != want) text.text = want;
        }
    }
}
