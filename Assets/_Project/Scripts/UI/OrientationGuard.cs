using Myrmutation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.UI
{
    /// <summary>
    /// Solo horizontal en móvil (WebGL): con la pantalla en vertical (alto > ancho) tapa todo con "Gira el móvil"
    /// y pausa la partida; al volver a horizontal lo quita y reanuda a la velocidad que tenía.
    /// Se crea solo al arrancar (no hace falta ponerlo en ninguna escena) y sobrevive a los cambios de escena:
    /// si se carga una escena en vertical, pausa su GameManager nuevo.
    /// </summary>
    public class OrientationGuard : MonoBehaviour
    {
        [Tooltip("Texto del panel que tapa el juego en vertical")]
        [SerializeField] private string message = "Gira el móvil";
        [Tooltip("Tamaño del texto (px en la resolución de referencia 1920×1080)")]
        [SerializeField] private float fontSize = 72f;
        [SerializeField] private Color background = new Color(0.08f, 0.05f, 0.04f, 1f);

        private GameObject overlay;
        private GameManager pausedManager;   // el que pausamos nosotros (null = ninguno)
        private int savedSpeed = 1;

        /// <summary>El panel está puesto (pantalla en vertical).</summary>
        public bool Blocked { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Application.isMobilePlatform) return;
            var go = new GameObject("OrientationGuard");
            DontDestroyOnLoad(go);
            go.AddComponent<OrientationGuard>();
        }
#endif

        private void Awake() => BuildOverlay();
        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        private void Update() => SetBlocked(Screen.height > Screen.width);

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Blocked) PauseCurrent();
        }

        /// <summary>Pone o quita el panel y pausa o reanuda la partida.</summary>
        public void SetBlocked(bool blocked)
        {
            if (blocked == Blocked) return;
            Blocked = blocked;
            if (overlay != null) overlay.SetActive(blocked);
            if (blocked) PauseCurrent();
            else Resume();
        }

        /// <summary>Escena nueva con el panel puesto: pausa su GameManager (llamado también desde sceneLoaded).</summary>
        public void PauseCurrent()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm == pausedManager) return;
            pausedManager = gm;
            savedSpeed = gm.Speed;
            gm.SetSpeed(0);
        }

        private void Resume()
        {
            var gm = pausedManager;
            pausedManager = null;
            // Si la escena cambió, el GameManager pausado ya no existe: no hay nada que reanudar.
            if (gm != null && gm == GameManager.Instance) gm.SetSpeed(savedSpeed);
        }

        private void BuildOverlay()
        {
            overlay = new GameObject("RotateOverlay", typeof(RectTransform), typeof(Canvas),
                                     typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;   // por encima de todo
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0f;   // en vertical manda el ancho
            overlay.GetComponent<Image>().color = background;   // recoge los toques: nada pasa al juego

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = (RectTransform)textGo.transform;
            rt.SetParent(overlay.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.text = message == "Gira el móvil" ? Loc.T("ui.rotatePhone") : message;   // E23: el texto por defecto se traduce
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            overlay.SetActive(false);
        }
    }
}
