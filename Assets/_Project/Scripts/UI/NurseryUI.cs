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
    /// A5 · Barra de la Guardería en el HUD: muestra las crías y deja elegir la casta de la larva
    /// que lleva más tiempo esperando (Menor / Media / Mayor). Sin esto, en Game nadie alimenta
    /// a las larvas (BroodTester es solo de pruebas).
    /// Los botones solo se activan si hay una larva esperando y comida suficiente.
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

            if (minorButton != null) minorButton.onClick.AddListener(() => FeedOldest(CasteType.Minor));
            if (mediaButton != null) mediaButton.onClick.AddListener(() => FeedOldest(CasteType.Media));
            if (majorButton != null) majorButton.onClick.AddListener(() => FeedOldest(CasteType.Major));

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
        private void FeedOldest(CasteType type)
        {
            var nursery = Nursery.Instance;
            if (nursery == null) return;
            var larva = OldestWaiting(nursery);
            var caste = nursery.GetCaste(type);
            if (larva != null && caste != null) nursery.Feed(larva, caste);
            Refresh();
        }

        private static Brood OldestWaiting(Nursery nursery)
        {
            Brood best = null;
            foreach (var b in nursery.AllBrood)
                if (b.NeedsFood && (best == null || b.WaitingFood > best.WaitingFood)) best = b;
            return best;
        }

        // ---------- Visual ----------
        private void Refresh()
        {
            var nursery = Nursery.Instance;
            if (nursery == null)
            {
                if (statusText != null) statusText.text = Loc.T("nursery.none");
                SetInteractable(false, null);
                return;
            }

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
                sb.Append(Loc.T("nursery.count", nursery.AllBrood.Count, nursery.Capacity));
                sb.Append(Loc.T("nursery.brood", eggs, larvae, pupae));
                if (waiting > 0) sb.Append($"\n<color=#FFD24A>{Loc.T(waiting == 1 ? "nursery.waiting.one" : "nursery.waiting.many", waiting)}</color>");
                // D11 · Biomasa: si acelera la cría, se dice aquí (se activa en el panel de la Guardería)
                if (nursery.IsBoosting)
                    sb.Append($"\n<color=#7DC259>{Loc.T("nursery.boosting", nursery.BiomassSpeedMultiplier.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', Loc.DecimalSeparator), Mathf.RoundToInt(nursery.BiomassPerMinute))}</color>");
                statusText.text = sb.ToString();
            }

            if (waitingHighlight != null) waitingHighlight.SetActive(waiting > 0);
            SetInteractable(waiting > 0, nursery);
        }

        private void SetInteractable(bool anyWaiting, Nursery nursery)
        {
            Set(minorButton, CasteType.Minor);
            Set(mediaButton, CasteType.Media);
            Set(majorButton, CasteType.Major);

            void Set(Button b, CasteType type)
            {
                if (b == null) return;
                b.interactable = anyWaiting && nursery != null && nursery.CanAfford(nursery.GetCaste(type));
            }
        }

        private static void SetLabel(Button b, CasteType type, string label)
        {
            if (b == null) return;
            var text = b.GetComponentInChildren<TMP_Text>();
            var caste = Nursery.Instance != null ? Nursery.Instance.GetCaste(type) : null;
            if (text != null) text.text = caste != null ? $"{label} ({caste.foodCostToRaise})" : label;
        }
    }
}
