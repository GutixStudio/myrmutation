using System.Collections.Generic;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.Ants
{
    /// <summary>
    /// Panel de la hormiga seleccionada (B4). Se abre al recibir AntSelected y se cierra con AntSelected(null).
    ///
    ///  · Nombre, casta, estado ("Trabajando en Hongos"…), iconos de genes y barras de hambre/energía.
    ///  · "Asignar a sala": abre una lista de salas con el rendimiento de ESTA hormiga en cada una
    ///    (ColonyProduction.GetEfficiency) y su ocupación. Mientras la lista está abierta, también
    ///    se puede tocar la sala directamente en el mapa (AntSelection.BeginRoomPick).
    ///  · Hueco de acciones: botones que añaden otros sistemas con AntPanelAction.Register (C: Devorar).
    ///
    /// Los botones de genes, salas y acciones se crean duplicando una plantilla desactivada,
    /// igual que BuildModeUI.
    /// </summary>
    public class AntPanelUI : MonoBehaviour
    {
        [Header("Panel")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;

        [Header("Datos")]
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text casteText;
        [SerializeField] private TMP_Text stateText;
        [SerializeField] private TMP_Text roomText;

        [Header("Genes")]
        [Tooltip("Contenedor de los iconos (con Horizontal Layout Group)")]
        [SerializeField] private Transform geneContainer;
        [Tooltip("Image plantilla (desactivada) que se duplica por cada gen")]
        [SerializeField] private Image geneIconTemplate;
        [Tooltip("Opcional: texto que se muestra si no tiene genes")]
        [SerializeField] private GameObject noGenesLabel;
        [Tooltip("Opcional: texto donde se muestra el efecto del gen al tocar su icono")]
        [SerializeField] private TMP_Text geneInfoText;

        [Header("Necesidades (Image con Image Type = Filled)")]
        [SerializeField] private Image hungerFill;
        [SerializeField] private Image energyFill;
        [SerializeField] private Color hungerColor = new Color(0.55f, 0.75f, 0.35f);
        [SerializeField] private Color hungryColor = new Color(0.9f, 0.3f, 0.2f);
        [SerializeField] private Color energyColor = new Color(0.95f, 0.8f, 0.3f);
        [SerializeField] private Color tiredColor = new Color(0.6f, 0.45f, 0.75f);

        [Header("Asignar a sala")]
        [SerializeField] private Button assignButton;
        [SerializeField] private GameObject roomListPanel;
        [Tooltip("Contenedor de los botones de sala (con Vertical Layout Group)")]
        [SerializeField] private Transform roomListContainer;
        [Tooltip("Botón plantilla (desactivado) que se duplica por cada sala")]
        [SerializeField] private Button roomButtonTemplate;
        [SerializeField] private Button roomListCloseButton;

        [Header("Acciones de otros sistemas")]
        [Tooltip("Contenedor de los botones de acción (con Horizontal o Vertical Layout Group)")]
        [SerializeField] private Transform actionContainer;
        [Tooltip("Botón plantilla (desactivado) que se duplica por cada acción registrada")]
        [SerializeField] private Button actionButtonTemplate;

        [Header("Móvil (px en la resolución de referencia 1920×1080, mínimos de E11)")]
        [Tooltip("Tamaño mínimo de todos los textos del panel")]
        [SerializeField] private float minFontSize = 32f;
        [Tooltip("Alto mínimo de todo lo que se toca (botones, iconos de gen)")]
        [SerializeField] private float minTouchSize = 88f;

        private Ant ant;
        private AntNeeds needs;
        private AntBrain brain;
        private AntActuator actuator;

        private readonly List<GameObject> geneIcons = new List<GameObject>();
        private readonly List<GameObject> roomButtons = new List<GameObject>();
        private readonly Dictionary<AntPanelAction.Entry, Button> actionButtons = new Dictionary<AntPanelAction.Entry, Button>();
        private readonly List<GeneData> shownGenes = new List<GeneData>();
        private float slowTimer;

        // ================= CICLO =================

        private void Awake()
        {
            // Antes de duplicar nada: así las plantillas (y todo lo que se cree a partir de ellas) ya cumplen.
            EnforceMobileSizes();

            if (panel != null) panel.SetActive(false);
            if (roomListPanel != null) roomListPanel.SetActive(false);
            if (geneIconTemplate != null) geneIconTemplate.gameObject.SetActive(false);
            if (roomButtonTemplate != null) roomButtonTemplate.gameObject.SetActive(false);
            if (actionButtonTemplate != null) actionButtonTemplate.gameObject.SetActive(false);

            if (closeButton != null) closeButton.onClick.AddListener(() => AntSelection.Instance?.Deselect());
            if (assignButton != null) assignButton.onClick.AddListener(ToggleRoomList);
            if (roomListCloseButton != null) roomListCloseButton.onClick.AddListener(CloseRoomList);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<AntSelected>(OnAntSelected);
            AntPanelAction.Changed += RebuildActions;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<AntSelected>(OnAntSelected);
            AntPanelAction.Changed -= RebuildActions;
        }

        private void Update()
        {
            if (ant == null) { if (panel != null && panel.activeSelf) Close(); return; }

            RefreshNeeds();
            RefreshState();

            // Lo que cambia poco, dos veces por segundo.
            slowTimer -= Time.unscaledDeltaTime;
            if (slowTimer > 0f) return;
            slowTimer = 0.5f;
            RefreshGenesIfChanged();
            RefreshActionVisibility();
        }

        // ================= MÓVIL (E15) =================

        /// <summary>
        /// Aplica los mínimos de E11 a todo el panel (también a lo desactivado y a las plantillas):
        /// textos de al menos minFontSize y elementos táctiles de al menos minTouchSize de alto.
        /// Si un contenedor (Header, Actions…) tenía una altura fija menor, también se agranda.
        /// </summary>
        private void EnforceMobileSizes()
        {
            foreach (var t in GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.enableAutoSizing) t.fontSizeMin = Mathf.Max(t.fontSizeMin, minFontSize);
                if (t.fontSize < minFontSize) t.fontSize = minFontSize;
            }

            foreach (var b in GetComponentsInChildren<Button>(true))
                EnsureTouchHeight(b.gameObject, false);

            // Los iconos de gen se convierten en botones al mostrarse: la plantilla ya sale grande.
            if (geneIconTemplate != null) EnsureTouchHeight(geneIconTemplate.gameObject, true);
        }

        private void EnsureTouchHeight(GameObject go, bool square)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = Mathf.Max(le.minHeight, minTouchSize);
            if (le.preferredHeight > 0f && le.preferredHeight < minTouchSize) le.preferredHeight = minTouchSize;
            if (square)
            {
                le.minWidth = Mathf.Max(le.minWidth, minTouchSize);
                if (le.preferredWidth > 0f && le.preferredWidth < minTouchSize) le.preferredWidth = minTouchSize;
            }

            // El contenedor directo (fila de cabecera, de acciones, de genes…) no puede ser más bajo.
            var parent = go.transform.parent;
            if (parent == null) return;
            var ple = parent.GetComponent<LayoutElement>();
            if (ple != null && ple.preferredHeight > 0f && ple.preferredHeight < minTouchSize)
                ple.preferredHeight = minTouchSize;
        }

        // ================= ABRIR / CERRAR =================

        private void OnAntSelected(AntSelected e)
        {
            if (e.Ant == null) { Close(); return; }
            Open(e.Ant);
        }

        private void Open(Ant target)
        {
            ant = target;
            needs = ant.GetComponent<AntNeeds>();
            brain = ant.GetComponent<AntBrain>();
            actuator = ant.GetComponent<AntActuator>();

            CloseRoomList();
            if (nameText != null) nameText.text = ant.Name;
            if (casteText != null) casteText.text = ant.IsQueen ? Loc.T("caste.queen.name") : ant.Caste != null ? Loc.T("ui.ant.caste", ant.Caste.LocName()) : Loc.T("caste.none.name");
            if (assignButton != null) assignButton.gameObject.SetActive(!ant.IsQueen);

            shownGenes.Clear();
            RebuildGenes();
            RebuildActions();
            RefreshNeeds();
            RefreshState();
            slowTimer = 0.5f;

            if (panel != null) panel.SetActive(true);
            Myrmutation.UI.PanelRegistry.Opened(this, CloseFromRegistry);   // cierra el resto de paneles
        }

        private void Close()
        {
            CloseRoomList();
            ant = null; needs = null; brain = null; actuator = null;
            if (panel != null) panel.SetActive(false);
            Myrmutation.UI.PanelRegistry.Closed(this);
        }

        // Se ha abierto otro panel: se quita la selección (AntSelected(null) cierra este panel).
        private void CloseFromRegistry()
        {
            if (AntSelection.Instance != null && AntSelection.Current != null) AntSelection.Instance.Deselect();
            else Close();
        }

        // ================= DATOS =================

        private void RefreshNeeds()
        {
            if (needs == null) return;
            if (hungerFill != null)
            {
                hungerFill.fillAmount = needs.Hunger01;
                hungerFill.color = needs.IsHungry ? hungryColor : hungerColor;
            }
            if (energyFill != null)
            {
                energyFill.fillAmount = needs.Energy01;
                energyFill.color = needs.IsTired || needs.IsExhausted ? tiredColor : energyColor;
            }
        }

        private void RefreshState()
        {
            if (roomText != null)
                roomText.text = ant.IsQueen ? "" : Loc.T("ui.ant.room", RoomName(ant.AssignedRoom, Loc.T("ui.ant.roomNone")));
            if (stateText != null) stateText.text = DescribeState(ant);
        }

        /// <summary>
        /// Qué está haciendo una hormiga, en palabras del jugador ("Trabajando en Hongos", "Excavando"…).
        /// Pública y estática para que otras pantallas (E17: lista de hormigas) enseñen exactamente el mismo texto.
        /// </summary>
        public static string DescribeState(Ant ant)
        {
            if (ant == null) return "";
            var needs = ant.GetComponent<AntNeeds>();
            var brain = ant.GetComponent<AntBrain>();
            var actuator = ant.GetComponent<AntActuator>();
            if (ant.IsQueen) return needs != null && needs.IsResting ? Loc.T("ui.ant.resting") : Loc.T("ui.ant.ruling");
            if (brain == null) return actuator != null ? actuator.Current.ToString() : "";
            if (brain.IsSuspended) return Loc.T("ui.ant.busy");

            string room = RoomName(ant.AssignedRoom, Loc.T("ui.ant.herRoom"));
            switch (brain.Goal)
            {
                case BrainGoal.Eat:
                    return brain.Step == BrainStep.Acting ? Loc.T("ui.ant.eating") : Loc.T("ui.ant.goingToEat");
                case BrainGoal.Rest:
                    if (needs != null && needs.IsExhausted && brain.Step == BrainStep.Acting) return Loc.T("ui.ant.exhausted");
                    if (brain.IsWounded) return brain.Step == BrainStep.Acting ? Loc.T("ui.ant.woundedRecovering") : Loc.T("ui.ant.woundedGoing");
                    return brain.Step == BrainStep.Acting ? Loc.T("ui.ant.resting") : Loc.T("ui.ant.goingToRest");
                case BrainGoal.Dig:
                    if (brain.Step == BrainStep.Acting) return Loc.T("ui.ant.digging");
                    if (brain.Step == BrainStep.Moving) return Loc.T("ui.ant.goingToDig");
                    return Loc.T("ui.ant.lookingToDig");
                case BrainGoal.Idle:
                    if (brain.Step == BrainStep.Moving) return Loc.T("ui.ant.idleWalking");
                    return Loc.T("ui.ant.idleWaiting");
                case BrainGoal.Fight:
                    return brain.Step == BrainStep.Acting ? Loc.T("ui.ant.fighting") : Loc.T("ui.ant.goingToDefend");
                case BrainGoal.Flee:
                    return brain.Step == BrainStep.Acting ? Loc.T("ui.ant.hidden") : Loc.T("ui.ant.fleeing");
                case BrainGoal.Plug:
                    return brain.Step == BrainStep.Acting ? Loc.T("ui.ant.plugging") : Loc.T("ui.ant.goingToPlug");
                default:
                    if (ant.AssignedRoom == null) return Loc.T("ui.ant.noRoom");
                    if (brain.Step == BrainStep.Acting) return ant.AssignedRoom.IsBuilt ? Loc.T("ui.ant.workingIn", room) : Loc.T("ui.ant.building", room);
                    if (brain.Step == BrainStep.Moving) return Loc.T("ui.ant.goingTo", room);
                    return Loc.T("ui.ant.waiting");
            }
        }

        // ================= GENES =================

        private void RefreshGenesIfChanged()
        {
            if (shownGenes.Count != ant.Genes.Count) { RebuildGenes(); return; }
            for (int i = 0; i < shownGenes.Count; i++)
                if (shownGenes[i] != ant.Genes[i]) { RebuildGenes(); return; }
        }

        private void RebuildGenes()
        {
            foreach (var go in geneIcons) if (go != null) Destroy(go);
            geneIcons.Clear();
            shownGenes.Clear();
            shownGenes.AddRange(ant.Genes);
            if (geneInfoText != null) geneInfoText.text = "";

            if (geneIconTemplate != null && geneContainer != null)
                foreach (var gene in ant.Genes)
                {
                    if (gene == null) continue;
                    var icon = Instantiate(geneIconTemplate, geneContainer);
                    icon.gameObject.SetActive(true);
                    icon.gameObject.name = "Gene_" + gene.displayName;
                    if (gene.icon != null) { icon.sprite = gene.icon; icon.color = Color.white; }
                    else icon.color = gene.tint;   // sin icono: un cuadro del color del gen
                    var label = icon.GetComponentInChildren<TMP_Text>(true);   // opcional: nombre bajo el icono
                    if (label != null) label.text = gene.LocName();
                    var button = icon.GetComponent<Button>();
                    if (button == null) button = icon.gameObject.AddComponent<Button>();
                    button.targetGraphic = icon;
                    var shownGene = gene;
                    button.onClick.AddListener(() => ShowGeneInfo(shownGene));
                    geneIcons.Add(icon.gameObject);
                }

            if (noGenesLabel != null) noGenesLabel.SetActive(geneIcons.Count == 0);
        }

        private void ShowGeneInfo(GeneData gene)
        {
            if (geneInfoText == null || gene == null) return;
            string effect = gene.LocEffect();
            geneInfoText.text = string.IsNullOrEmpty(effect) ? gene.LocName() : Loc.T("ui.ant.geneInfo", gene.LocName(), effect);
        }

        // ================= ASIGNAR A SALA =================

        private void ToggleRoomList()
        {
            if (roomListPanel != null && roomListPanel.activeSelf) CloseRoomList();
            else OpenRoomList();
        }

        private void OpenRoomList()
        {
            if (ant == null || ant.IsQueen) return;
            ClearRoomButtons();

            AddRoomButton(null, Loc.T("ui.ant.none"), "", true);
            foreach (var room in Room.All)
            {
                if (room == null || room.Data == null || room.Data.type == RoomType.Royal) continue;

                int used = CountAssigned(room);
                int cap = Mathf.Max(1, room.Data.workerCapacity);
                bool isCurrent = ant.AssignedRoom == room;
                bool full = used >= cap && !isCurrent;

                float eff = ColonyProduction.GetEfficiency(ant, room.Data.type);
                string effText = $"x{eff:0.0#}";
                string effColored = eff > 1.01f ? $"<color=#7CC35A>{effText}</color>"
                                  : eff < 0.99f ? $"<color=#E0604A>{effText}</color>" : effText;
                string building = room.IsBuilt ? "" : Loc.T("ui.ant.underConstruction");
                string detail = $"{effColored} · {used}/{cap}{(full ? Loc.T("ui.ant.fullSuffix") : "")}";

                AddRoomButton(room, room.Data.LocName() + building, detail, !full);
            }

            if (roomListPanel != null) roomListPanel.SetActive(true);
            // Además de la lista, tocar una sala en el mapa también sirve.
            AntSelection.Instance?.BeginRoomPick(AssignTo, () => { if (roomListPanel != null) roomListPanel.SetActive(false); ClearRoomButtons(); });
        }

        private void CloseRoomList()
        {
            AntSelection.Instance?.CancelRoomPick();
            ClearRoomButtons();
            if (roomListPanel != null) roomListPanel.SetActive(false);
        }

        private void AddRoomButton(Room room, string title, string detail, bool interactable)
        {
            if (roomButtonTemplate == null || roomListContainer == null) return;
            var b = Instantiate(roomButtonTemplate, roomListContainer);
            b.gameObject.SetActive(true);
            b.interactable = interactable;
            var label = b.GetComponentInChildren<TMP_Text>();
            bool current = ant != null && ant.AssignedRoom == room;
            if (label != null)
                label.text = (current ? "► " : "") + title + (string.IsNullOrEmpty(detail) ? "" : $"\n<size=70%>{detail}</size>");
            b.onClick.AddListener(() => AssignTo(room));
            roomButtons.Add(b.gameObject);
        }

        private void ClearRoomButtons()
        {
            foreach (var go in roomButtons) if (go != null) Destroy(go);
            roomButtons.Clear();
        }

        private void AssignTo(Room room)
        {
            if (ant == null || ant.IsQueen) return;
            if (room != null && room.Data != null && room.Data.type == RoomType.Royal) return;
            if (room != null && room != ant.AssignedRoom && room.Data != null &&
                CountAssigned(room) >= Mathf.Max(1, room.Data.workerCapacity)) return;   // llena

            ant.AssignedRoom = room;
            brain?.Think();   // que reaccione ya, sin esperar a su siguiente ciclo
            CloseRoomList();
            RefreshState();
        }

        private static int CountAssigned(Room room)
        {
            int n = 0;
            foreach (var a in Ant.All)
                if (a != null && a.IsAlive && !a.IsQueen && a.AssignedRoom == room) n++;
            return n;
        }

        private static string RoomName(Room room, string fallback) =>
            room == null ? fallback : room.Data != null ? room.Data.LocName() : room.name;

        // ================= ACCIONES DE OTROS SISTEMAS =================

        private void RebuildActions()
        {
            foreach (var kv in actionButtons) if (kv.Value != null) Destroy(kv.Value.gameObject);
            actionButtons.Clear();
            if (ant == null || actionButtonTemplate == null || actionContainer == null) return;

            foreach (var entry in AntPanelAction.All)
            {
                var b = Instantiate(actionButtonTemplate, actionContainer);
                var label = b.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = Loc.Has(entry.Label) ? Loc.T(entry.Label) : entry.Label;   // E23: la etiqueta puede ser una clave
                var e = entry;
                b.onClick.AddListener(() =>
                {
                    if (ant == null) return;
                    e.OnClick(ant);
                    RefreshActionVisibility();
                });
                actionButtons[entry] = b;
            }
            RefreshActionVisibility();
        }

        private void RefreshActionVisibility()
        {
            if (ant == null) return;
            foreach (var kv in actionButtons)
            {
                if (kv.Value == null) continue;
                bool show = kv.Key.IsAvailable == null || kv.Key.IsAvailable(ant);
                if (kv.Value.gameObject.activeSelf != show) kv.Value.gameObject.SetActive(show);
            }
        }
    }
}
