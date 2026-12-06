#if UNITY_EDITOR
using System.Collections.Generic;
using Myrmutation.Core.Data;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Myrmutation.Genetics.EditorTools
{
    /// <summary>
    /// Menú Myrmutation → C11 → Crear prefab MirmecodexScreen.
    /// Genera Assets/_Project/Prefabs/Genetics/MirmecodexScreen.prefab: un botón "Mirmecodex" (abajo a la
    /// derecha) y la pantalla completa con las fichas, ya enlazados a MirmecodexScreen y con el catálogo
    /// rellenado con todos los GeneData del proyecto. Si la escena abierta NO es Game, lo coloca en su Canvas.
    /// Se puede volver a ejecutar (por ejemplo, al crear genes nuevos): sobrescribe el prefab.
    /// Mismos tamaños de móvil que el resto de la UI (texto ≥ 32 y botones ≥ 88 px en 1920×1080).
    /// </summary>
    public static class MirmecodexPanelBuilder
    {
        private const string Folder = "Assets/_Project/Prefabs/Genetics";
        private const string PrefabPath = Folder + "/MirmecodexScreen.prefab";

        private static readonly Color PanelColor = new Color(0.10f, 0.15f, 0.26f, 0.96f);
        private static readonly Color ButtonColor = new Color(0.20f, 0.27f, 0.40f, 1f);
        private static readonly Color DangerColor = new Color(0.78f, 0.30f, 0.25f, 1f);
        private static readonly Color ListBackColor = new Color(0f, 0f, 0f, 0.5f);
        private static readonly Color CardColor = new Color(0.16f, 0.22f, 0.34f, 1f);
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.78f);
        private static readonly Color TextColor = new Color(0.92f, 0.92f, 0.92f, 1f);

        private static Sprite uiSprite;
        private static Sprite bgSprite;

        [MenuItem("Myrmutation/C11/Crear prefab MirmecodexScreen")]
        public static void Build()
        {
            uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            bgSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");

            // ---------- Raíz: ocupa todo el Canvas (sin Graphic, no bloquea toques) ----------
            var root = NewUI("MirmecodexScreen", null);
            Stretch((RectTransform)root.transform, 0f);

            // ---------- Botón para abrir (abajo a la derecha) ----------
            var open = NewButton("OpenButton", root.transform, "Mirmecodex", ButtonColor, out _);
            var ort = (RectTransform)open.transform;
            ort.anchorMin = ort.anchorMax = ort.pivot = new Vector2(1f, 0f);
            ort.anchoredPosition = new Vector2(-30f, 30f);
            ort.sizeDelta = new Vector2(380f, 88f);

            // ---------- Pantalla: fondo oscuro que bloquea los toques + ventana ----------
            var panel = NewUI("Panel", root.transform);
            Stretch((RectTransform)panel.transform, 0f);
            AddImage(panel, null, DimColor, Image.Type.Simple);

            var window = NewUI("Window", panel.transform);
            var wrt = (RectTransform)window.transform;
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.anchoredPosition = Vector2.zero;
            wrt.sizeDelta = new Vector2(1500f, 920f);
            AddImage(window, bgSprite, PanelColor, Image.Type.Sliced);

            var vlg = window.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 20, 20);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var title = NewText("Title", window.transform, "MIRMECODEX", 44, TextAlignmentOptions.Left, FontStyles.Bold);
            Height(title.gameObject, 56);
            var counter = NewText("CounterText", window.transform, "Descubiertos: 0/0", 32, TextAlignmentOptions.Left);
            Height(counter.gameObject, 42);

            // Lista con scroll y cuadrícula de 2 columnas
            var scroll = NewUI("Scroll", window.transform);
            AddImage(scroll, uiSprite, ListBackColor, Image.Type.Sliced);
            var sle = scroll.AddComponent<LayoutElement>();
            sle.minHeight = 560f; sle.preferredHeight = 560f; sle.flexibleHeight = 1f;
            var scrollRect = scroll.AddComponent<ScrollRect>();

            var viewport = NewUI("Viewport", scroll.transform);
            Stretch((RectTransform)viewport.transform, 6f);
            viewport.AddComponent<RectMask2D>();

            var content = NewUI("Content", viewport.transform);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = Vector2.zero;
            var grid = content.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.cellSize = new Vector2(700f, 140f);
            grid.spacing = new Vector2(16f, 16f);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = (RectTransform)viewport.transform;
            scrollRect.content = crt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 40f;

            // Botones: Cerrar · Borrar progreso
            var row = NewUI("ButtonRow", window.transform);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            Height(row, 88);
            var close = NewButton("CloseButton", row.transform, "Cerrar", ButtonColor, out _);
            var delete = NewButton("DeleteButton", row.transform, "Borrar progreso", ButtonColor, out _);

            // Ficha plantilla (desactivada)
            var card = BuildCardTemplate(window.transform);

            // Confirmación de borrado (encima de todo, fuera del layout)
            var confirm = NewUI("ConfirmPanel", window.transform);
            Stretch((RectTransform)confirm.transform, 0f);
            AddImage(confirm, bgSprite, new Color(0.05f, 0.07f, 0.12f, 0.97f), Image.Type.Sliced);
            confirm.AddComponent<LayoutElement>().ignoreLayout = true;
            var cvlg = confirm.AddComponent<VerticalLayoutGroup>();
            cvlg.padding = new RectOffset(60, 60, 60, 60);
            cvlg.spacing = 30f;
            cvlg.childAlignment = TextAnchor.MiddleCenter;
            cvlg.childControlWidth = cvlg.childControlHeight = true;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;
            var msg = NewText("ConfirmText", confirm.transform, "¿Borrar todo lo descubierto?\nNo se puede deshacer.", 40, TextAlignmentOptions.Center, FontStyles.Bold);
            Height(msg.gameObject, 140);
            var crow = NewUI("ConfirmRow", confirm.transform);
            var chlg = crow.AddComponent<HorizontalLayoutGroup>();
            chlg.spacing = 24f;
            chlg.childAlignment = TextAnchor.MiddleCenter;
            chlg.childControlWidth = chlg.childControlHeight = true;
            chlg.childForceExpandWidth = true;
            chlg.childForceExpandHeight = true;
            Height(crow, 96);
            var no = NewButton("NoButton", crow.transform, "Cancelar", ButtonColor, out _);
            var yes = NewButton("YesButton", crow.transform, "Borrar", DangerColor, out _);

            // ---------- Script y referencias ----------
            var screen = root.AddComponent<MirmecodexScreen>();
            var so = new SerializedObject(screen);
            Set(so, "panel", panel);
            Set(so, "openButton", open);
            Set(so, "closeButton", close);
            Set(so, "cardContainer", content.transform);
            Set(so, "cardTemplate", card);
            Set(so, "counterText", counter);
            Set(so, "deleteButton", delete);
            Set(so, "confirmPanel", confirm);
            Set(so, "confirmYesButton", yes);
            Set(so, "confirmNoButton", no);
            FillCatalog(so);
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---------- Guardar ----------
            EnsureFolder(Folder);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
            Object.DestroyImmediate(root);
            if (!ok || prefab == null) { Debug.LogError("[C11] No se pudo guardar el prefab"); return; }
            Debug.Log($"[C11] Prefab creado: {PrefabPath}", prefab);

            PlaceInOpenScene(prefab);
        }

        [MenuItem("Myrmutation/C11/Borrar Mirmecodex guardado (pruebas)")]
        public static void ClearSaved()
        {
            Mirmecodex.Clear();
            Debug.Log("[C11] Mirmecodex guardado borrado.");
        }

        private static GameObject BuildCardTemplate(Transform parent)
        {
            var card = NewUI("CardTemplate", parent);
            AddImage(card, uiSprite, CardColor, Image.Type.Sliced);
            var hlg = card.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 12, 12);
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var icon = NewUI("Icon", card.transform);
            var img = AddImage(icon, null, Color.white, Image.Type.Simple);
            img.preserveAspect = true;
            img.raycastTarget = false;
            Width(icon, 96);
            Height(icon, 96);

            var texts = NewUI("Texts", card.transform);
            var tvlg = texts.AddComponent<VerticalLayoutGroup>();
            tvlg.spacing = 4f;
            tvlg.childAlignment = TextAnchor.MiddleLeft;
            tvlg.childControlWidth = tvlg.childControlHeight = true;
            tvlg.childForceExpandWidth = true;
            tvlg.childForceExpandHeight = false;
            texts.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var name = NewText("Name", texts.transform, "Mandíbula cortadora", 34, TextAlignmentOptions.Left, FontStyles.Bold);
            Height(name.gameObject, 44);
            var detail = NewText("Detail", texts.transform, "+30 % fuerza, carga 1 más\n<size=80%>Presa: hormiga cortadora de hojas (Atta)</size>", 30, TextAlignmentOptions.TopLeft);
            detail.enableAutoSizing = true;
            detail.fontSizeMin = 22;
            detail.fontSizeMax = 30;
            detail.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            card.SetActive(false);
            return card;
        }

        private static void FillCatalog(SerializedObject so)
        {
            var genes = new List<GeneData>();
            foreach (var guid in AssetDatabase.FindAssets("t:GeneData"))
            {
                var g = AssetDatabase.LoadAssetAtPath<GeneData>(AssetDatabase.GUIDToAssetPath(guid));
                if (g != null) genes.Add(g);
            }
            genes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var prop = so.FindProperty("catalog");
            if (prop == null) { Debug.LogWarning("[C11] MirmecodexScreen no tiene el campo 'catalog'"); return; }
            prop.arraySize = genes.Count;
            for (int i = 0; i < genes.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = genes[i];
            Debug.Log($"[C11] Catálogo del Mirmecodex: {genes.Count} genes y taras.");
        }

        // ================= ESCENA DE PRUEBA =================

        private static void PlaceInOpenScene(GameObject prefab)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "Game")
            {
                Debug.Log("[C11] Escena Game abierta: no se coloca. El Mirmecodex va en el menú principal.");
                Selection.activeObject = prefab;
                return;
            }

            var canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[C11] No hay Canvas en la escena abierta: arrastra el prefab a un Canvas a mano.");
                Selection.activeObject = prefab;
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            Undo.RegisterCreatedObjectUndo(instance, "Colocar MirmecodexScreen");
            Selection.activeGameObject = instance;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[C11] MirmecodexScreen colocado en el Canvas de {scene.name}. Guarda la escena.", instance);
        }

        // ================= UTILIDADES =================

        private static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        private static Image AddImage(GameObject go, Sprite sprite, Color color, Image.Type type)
        {
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = type;
            return img;
        }

        private static TextMeshProUGUI NewText(string name, Transform parent, string text, float size,
                                               TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var go = NewUI(name, parent);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = TextColor;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static Button NewButton(string name, Transform parent, string label, Color color, out TextMeshProUGUI text)
        {
            var go = NewUI(name, parent);
            var img = AddImage(go, uiSprite, color, Image.Type.Sliced);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            text = NewText("Text (TMP)", go.transform, label, 32, TextAlignmentOptions.Center);
            Stretch((RectTransform)text.transform, 0f);
            return btn;
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Height(GameObject go, float h)
        {
            if (!go.TryGetComponent<LayoutElement>(out var le)) le = go.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = h;
        }

        private static void Width(GameObject go, float w)
        {
            if (!go.TryGetComponent<LayoutElement>(out var le)) le = go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = w;
        }

        private static void Set(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[C11] MirmecodexScreen no tiene el campo '{field}'"); return; }
            p.objectReferenceValue = value;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
#endif
