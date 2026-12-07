using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.UI.EditorTools
{
    /// <summary>
    /// Layout para móvil (arreglo de la v0.2.2). Myrmutation → UI → Montar layout móvil, o en batchmode:
    /// -executeMethod Myrmutation.UI.EditorTools.MobileLayoutSetup.Run
    ///  · Las 4 escenas: CanvasScaler a 1920×1080, Match = 1 (por alto).
    ///  · Game: raíz SafeArea (SafeAreaFitter) con toda la UI dentro, en el mismo orden; barra superior que acaba antes
    ///    de Salir y recursos en una línea con "…"; pestaña Registro en la barra inferior; avisos al 35 % bajo la población.
    /// Se puede repetir: si SafeArea o LogTab ya existen no se recrean.
    /// </summary>
    public static class MobileLayoutSetup
    {
        public static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/MainMenu.unity",
            "Assets/_Project/Scenes/Game.unity",
            "Assets/_Project/Scenes/GameOver.unity",
            "Assets/_Project/Scenes/Credits.unity",
        };
        public const string GameScene = "Assets/_Project/Scenes/Game.unity";

        private const float Margin = 20f;              // margen de Salir y de las barras
        private const float ResourceMinWidth = 220f;   // "Biomasa 999" a 36 px mide 211 (MobileLayoutTests)
        private const float ResourcePrefWidth = 240f;
        private const float DayMinWidth = 240f;          // a 4:3 el día se recorta con "…"
        private const float DayPrefWidth = 640f;
        private const float TopBarSpacing = 24f;
        private const int TopBarPaddingLeft = 20;
        private const float TabWidth = 200f;
        private const float ToastFraction = 0.35f;
        private const float ToastTop = 220f;           // bajo la caja "Obreras N (M libres)"

        [MenuItem("Myrmutation/UI/Montar layout móvil")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 1f;
                    EditorUtility.SetDirty(scaler);
                }
                if (path == GameScene) SetupGame();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log("[MobileLayoutSetup] Escenas actualizadas.");
        }

        private static void SetupGame()
        {
            var hud = Object.FindAnyObjectByType<HUD>(FindObjectsInactive.Include);
            var canvas = hud.GetComponentInParent<Canvas>(true).rootCanvas;
            WrapInSafeArea((RectTransform)canvas.transform);
            SetupTopBar(new SerializedObject(hud));
            SetupBottomBar(Object.FindAnyObjectByType<HudTabs>(FindObjectsInactive.Include),
                           Object.FindAnyObjectByType<EventLogUI>(FindObjectsInactive.Include));
        }

        /// <summary>Crea SafeArea dentro del Canvas y mete en él a todos los hijos, sin cambiar su orden.</summary>
        private static void WrapInSafeArea(RectTransform canvas)
        {
            if (canvas.Find("SafeArea") != null) return;

            var children = new Transform[canvas.childCount];
            for (int i = 0; i < children.Length; i++) children[i] = canvas.GetChild(i);

            var go = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
            go.layer = canvas.gameObject.layer;
            var safe = (RectTransform)go.transform;
            safe.SetParent(canvas, false);
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            foreach (var child in children) child.SetParent(safe, false);
        }

        private static void SetupTopBar(SerializedObject hud)
        {
            var day = (TMP_Text)hud.FindProperty("dayText").objectReferenceValue;
            var quit = (RectTransform)((Button)hud.FindProperty("quitButton").objectReferenceValue).transform;
            var bar = (RectTransform)day.transform.parent;

            // La barra acaba antes de Salir: Salir tiene su sitio a la derecha.
            bar.offsetMax = new Vector2(-(quit.rect.width - quit.anchoredPosition.x + Margin), bar.offsetMax.y);
            var layout = bar.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = TopBarSpacing;
            layout.padding.left = TopBarPaddingLeft;
            EditorUtility.SetDirty(layout);
            EditorUtility.SetDirty(bar);

            foreach (var name in new[] { "foodText", "leavesText", "fungusText", "biomassText" })
                OneLine((TMP_Text)hud.FindProperty(name).objectReferenceValue, ResourceMinWidth, ResourcePrefWidth, 0f);
            OneLine(day, DayMinWidth, DayPrefWidth, 1f);
        }

        /// <summary>Sin partir palabras ni encoger la letra: si no cabe, "…".</summary>
        private static void OneLine(TMP_Text text, float min, float preferred, float flexible)
        {
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = false;
            var le = text.GetComponent<LayoutElement>();
            if (le == null) le = text.gameObject.AddComponent<LayoutElement>();
            le.minWidth = min;
            le.preferredWidth = preferred;
            le.flexibleWidth = flexible;
            EditorUtility.SetDirty(text);
            EditorUtility.SetDirty(le);
        }

        /// <summary>Guardería, Expedición, Construir y Registro en fila a la izquierda, del ancho de su contenido.</summary>
        private static void SetupBottomBar(HudTabs hudTabs, EventLogUI log)
        {
            var tabsProp = new SerializedObject(hudTabs).FindProperty("tabs");
            var template = (Button)tabsProp.GetArrayElementAtIndex(tabsProp.arraySize - 1).FindPropertyRelative("button").objectReferenceValue;
            var row = (RectTransform)template.transform.parent;

            var logTab = row.Find("LogTab");
            if (logTab == null)
            {
                var copy = Object.Instantiate(template.gameObject, row, false);
                copy.name = "LogTab";
                copy.transform.SetAsLastSibling();
                copy.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
                copy.GetComponentInChildren<TMP_Text>(true).text = "Registro";
                logTab = copy.transform;
            }

            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandWidth = false;
            EditorUtility.SetDirty(layout);
            var fitter = row.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = row.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            EditorUtility.SetDirty(fitter);
            foreach (RectTransform tab in row)
            {
                var le = tab.GetComponent<LayoutElement>();
                if (le == null) le = tab.gameObject.AddComponent<LayoutElement>();
                le.minWidth = le.preferredWidth = TabWidth;
                EditorUtility.SetDirty(le);
            }

            // EventLogUI abre su panel desde la pestaña; el botón suelto del prefab (arriba a la derecha) se apaga.
            var so = new SerializedObject(log);
            var oldButton = so.FindProperty("openButton").objectReferenceValue as Button;
            if (oldButton != null && oldButton.transform != logTab) oldButton.gameObject.SetActive(false);
            so.FindProperty("openButton").objectReferenceValue = logTab.GetComponent<Button>();
            so.FindProperty("maxWidthFraction").floatValue = ToastFraction;
            so.FindProperty("topOffset").floatValue = ToastTop;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
