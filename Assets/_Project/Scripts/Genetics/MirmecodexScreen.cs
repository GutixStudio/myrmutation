using System.Collections.Generic;
using Myrmutation.Core.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.Genetics
{
    /// <summary>
    /// Pantalla del Mirmecodex (C11), para el menú principal.
    ///
    ///  · Una ficha por cada gen o tara del catálogo: icono, nombre, efecto y especie (origen).
    ///  · Los que aún no se han descubierto salen como silueta con "???".
    ///  · Botón "Borrar progreso" con confirmación.
    ///
    /// Va en el prefab MirmecodexScreen (menú Myrmutation → C11 → Crear prefab MirmecodexScreen), que
    /// trae su propio botón para abrirla. Lee lo guardado en Mirmecodex; no depende de ninguna partida.
    /// </summary>
    public class MirmecodexScreen : MonoBehaviour
    {
        [Header("Abrir y cerrar")]
        [Tooltip("Parte visible de la pantalla (se muestra y se oculta). Este objeto, la raíz, debe quedar siempre activo")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;

        [Header("Fichas")]
        [SerializeField] private Transform cardContainer;
        [Tooltip("Ficha plantilla (desactivada) con hijos Icon, Texts/Name y Texts/Detail")]
        [SerializeField] private GameObject cardTemplate;
        [SerializeField] private TMP_Text counterText;

        [Header("Borrar progreso")]
        [SerializeField] private Button deleteButton;
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private Button confirmYesButton;
        [SerializeField] private Button confirmNoButton;

        [Header("Catálogo: todos los genes y taras que existen")]
        [Tooltip("Sin esta lista no se pueden enseñar las siluetas de lo no descubierto. Hay que añadir aquí los genes nuevos")]
        [SerializeField] private List<GeneData> catalog = new List<GeneData>();

        private static readonly Color SilhouetteColor = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color PlaceholderColor = new Color(0.35f, 0.40f, 0.50f, 1f);
        private const string FlawHex = "E6594D";

        private readonly List<GameObject> cards = new List<GameObject>();

        public bool IsOpen => panel != null && panel.activeSelf;

        // ================= CICLO =================

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (confirmPanel != null) confirmPanel.SetActive(false);

            if (openButton != null) openButton.onClick.AddListener(Open);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (deleteButton != null) deleteButton.onClick.AddListener(() => { if (confirmPanel != null) confirmPanel.SetActive(true); });
            if (confirmNoButton != null) confirmNoButton.onClick.AddListener(() => { if (confirmPanel != null) confirmPanel.SetActive(false); });
            if (confirmYesButton != null) confirmYesButton.onClick.AddListener(ConfirmDelete);
        }

        private void OnEnable() => Mirmecodex.Changed += OnChanged;
        private void OnDisable() => Mirmecodex.Changed -= OnChanged;

        private void OnChanged()
        {
            if (IsOpen) Refresh();
        }

        // ================= ABRIR / CERRAR =================

        public void Open()
        {
            if (panel == null) return;
            if (confirmPanel != null) confirmPanel.SetActive(false);
            panel.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (confirmPanel != null) confirmPanel.SetActive(false);
            if (panel != null) panel.SetActive(false);
        }

        private void ConfirmDelete()
        {
            Mirmecodex.Clear();   // avisa con Changed y la pantalla se refresca sola
            if (confirmPanel != null) confirmPanel.SetActive(false);
        }

        // ================= FICHAS =================

        private void Refresh()
        {
            foreach (var go in cards)
            {
                if (go == null) continue;
                go.SetActive(false);
                Destroy(go);
            }
            cards.Clear();
            if (cardTemplate == null || cardContainer == null) return;

            // Primero los genes y después las taras, cada grupo por nombre.
            var ordered = new List<GeneData>();
            foreach (var g in catalog) if (g != null && !g.isFlaw) ordered.Add(g);
            foreach (var g in catalog) if (g != null && g.isFlaw) ordered.Add(g);

            int known = 0;
            foreach (var gene in ordered)
            {
                bool discovered = Mirmecodex.IsGeneDiscovered(gene);
                if (discovered) known++;
                AddCard(gene, discovered);
            }

            if (counterText != null) counterText.text = $"Descubiertos: {known}/{ordered.Count}";
        }

        private void AddCard(GeneData gene, bool discovered)
        {
            var card = Instantiate(cardTemplate, cardContainer);
            card.SetActive(true);
            cards.Add(card);

            // Icono: a color si está descubierto; si no, su silueta en negro.
            var iconTf = card.transform.Find("Icon");
            if (iconTf != null && iconTf.TryGetComponent<Image>(out var icon))
            {
                icon.sprite = gene.icon;
                icon.color = gene.icon == null ? PlaceholderColor : (discovered ? Color.white : SilhouetteColor);
            }

            var nameTf = card.transform.Find("Texts/Name");
            if (nameTf != null && nameTf.TryGetComponent<TMP_Text>(out var nameText))
            {
                if (!discovered) nameText.text = "???";
                else
                {
                    string title = string.IsNullOrEmpty(gene.displayName) ? gene.name : gene.displayName;
                    nameText.text = gene.isFlaw ? $"<color=#{FlawHex}>{title} (tara)</color>" : title;
                }
            }

            var detailTf = card.transform.Find("Texts/Detail");
            if (detailTf != null && detailTf.TryGetComponent<TMP_Text>(out var detail))
            {
                if (!discovered) detail.text = "Aún sin descubrir";
                else
                {
                    string effect = string.IsNullOrEmpty(gene.shortEffect) ? "" : gene.shortEffect;
                    string origin = string.IsNullOrEmpty(gene.origin) ? "" : $"\n<size=80%>{gene.origin}</size>";
                    detail.text = effect + origin;
                }
            }
        }

        // ================= PRUEBAS =================

#if UNITY_EDITOR
        [ContextMenu("Rellenar catálogo con todos los GeneData del proyecto")]
        private void FillCatalog()
        {
            var found = new List<GeneData>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:GeneData"))
            {
                var gene = UnityEditor.AssetDatabase.LoadAssetAtPath<GeneData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (gene != null) found.Add(gene);
            }
            found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            catalog = found;
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"[Mirmecodex] Catálogo rellenado con {found.Count} genes y taras.", this);
        }
#endif
    }
}
