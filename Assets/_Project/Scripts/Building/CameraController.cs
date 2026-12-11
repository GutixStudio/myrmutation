using System;
using System.Collections.Generic;
using Myrmutation.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Myrmutation.Building
{
    /// <summary>
    /// Cámara 2D para ratón y táctil:
    /// - Arrastrar (ratón o 1 dedo) mueve la cámara.
    /// - Rueda o pellizco (2 dedos) salta al nivel de zoom siguiente (1–4, pixel art: una casilla = 16 × nivel px)
    ///   hacia el punto señalado. La posición se ajusta a los píxeles de pantalla.
    /// - Por debajo del nivel más alejado, "ajustar al mapa" (FitZoomLevel): el mapa entero en pantalla, centrado, sin zoom
    ///   entero ni ajuste a píxeles. Al acercar desde ahí, vuelve al nivel entero centrada en el punto señalado.
    /// - Un toque/clic sin arrastrar lanza el evento Tapped con la posición en el mundo
    ///   (lo usan la construcción y la selección de hormigas).
    /// - Ignora los toques que empiezan sobre la UI.
    /// - No deja que la cámara salga del mapa (NestGrid).
    /// Con ToolMode (modo herramienta, §5): el clic izquierdo y un dedo son de la herramienta; la cámara se mueve con el
    /// clic derecho o la rueda pulsada y con dos dedos, y no se lanza Tapped.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        /// <summary>Toque o clic sin arrastrar, en coordenadas de mundo.</summary>
        public static event Action<Vector2> Tapped;

        /// <summary>
        /// Modo herramienta (pintar planos, §5): el clic izquierdo y un dedo no mueven la cámara.
        /// Se mueve con clic derecho o rueda pulsada (arrastrar) y con dos dedos; la rueda y el pellizco hacen zoom.
        /// </summary>
        public static bool ToolMode { get; set; }

        // Sin recarga de dominio (Enter Play Mode Options) lo estático sobrevive entre partidas.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ToolMode = false;
            Tapped = null;
        }

        public const int MinZoomLevel = 1;
        public const int MaxZoomLevel = 4;
        /// <summary>Nivel "ajustar al mapa": el mapa entero en pantalla, sin pixel perfect.</summary>
        public const int FitZoomLevel = 0;

        [Header("Zoom (niveles enteros)")]
        [Tooltip("Nivel de zoom al empezar: cada casilla mide 16 × nivel px en pantalla")]
        [Range(MinZoomLevel, MaxZoomLevel)] [SerializeField] private int zoomLevel = 2;
        [Tooltip("Cuánto hay que abrir o cerrar los dedos (0.25 = 25 %) para saltar un nivel; evita saltos por temblores")]
        [SerializeField] private float pinchStep = 0.25f;
        [Tooltip("Segundos (sin escala) entre saltos de rueda, para que un panel táctil no salte varios niveles de golpe")]
        [SerializeField] private float wheelCooldown = 0.15f;

        [Header("Gestos")]
        [Tooltip("Píxeles que hay que mover para que cuente como arrastre y no como toque")]
        [SerializeField] private float dragThresholdPx = 12f;
        [SerializeField] private bool debugTaps;

        private Camera cam;
        private bool pressing, dragging, pinching, wasToolMode;
        private Vector2 pressScreenPos;
        private Vector3 grabWorld;
        private float pinchStartDist;
        private float lastTouchTime = -10f, lastWheelTime = -10f;
        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.allowMSAA = false;   // el MSAA emborrona los bordes del pixel art
        }

        private void OnEnable() => EnhancedTouchSupport.Enable();
        private void OnDisable() => EnhancedTouchSupport.Disable();

        private void LateUpdate()
        {
            // Al cambiar de modo a mitad de gesto, la pulsación sería del botón equivocado: se cancela.
            if (ToolMode != wasToolMode)
            {
                wasToolMode = ToolMode;
                pressing = false;
                dragging = false;
            }

            if (Touch.activeTouches.Count > 0)
            {
                lastTouchTime = Time.unscaledTime;
                HandleTouch();
            }
            else if (Time.unscaledTime - lastTouchTime > 0.5f)
            {
                // En navegadores móviles el toque también genera eventos de ratón: los ignoramos un momento.
                HandleMouse();
            }
            ClampToBounds();
        }

        // ---------------- Ratón ----------------
        private void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 pos = mouse.position.ReadValue();

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && Time.unscaledTime - lastWheelTime >= wheelCooldown && !IsOverUI(pos))
            {
                lastWheelTime = Time.unscaledTime;
                ZoomAt(pos, scroll > 0f ? 1 : -1);
            }

            if (ToolMode)
            {
                bool held = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
                bool pressed = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
                if (!pressing && pressed && !IsOverUI(pos)) BeginPress(pos);
                else if (pressing && held) DragTo(pos);
                if (pressing && !held) EndPress(pos);
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame && !IsOverUI(pos)) BeginPress(pos);
            else if (pressing && mouse.leftButton.isPressed) DragTo(pos);
            if (pressing && mouse.leftButton.wasReleasedThisFrame) EndPress(pos);
        }

        // ---------------- Táctil ----------------
        private void HandleTouch()
        {
            var touches = Touch.activeTouches;

            if (touches.Count >= 2)
            {
                // Pellizco: zoom + desplazamiento con el punto medio. Cancela cualquier toque simple.
                Vector2 a = touches[0].screenPosition, b = touches[1].screenPosition;
                Vector2 mid = (a + b) * 0.5f;
                float dist = Vector2.Distance(a, b);
                pressing = false;
                dragging = false;

                if (!pinching)
                {
                    pinching = true;
                    pinchStartDist = dist;
                    grabWorld = ScreenToWorld(mid);
                    return;
                }
                // Salta de nivel solo al pasar el umbral; la distancia de referencia y el punto agarrado se reinician en cada
                // salto (al salir de "ajustar al mapa" la cámara se centra en el pellizco y el arrastre no debe deshacerlo).
                int step = 0;
                if (pinchStartDist > 1f && dist > pinchStartDist * (1f + pinchStep)) step = 1;
                else if (pinchStartDist > 1f && dist * (1f + pinchStep) < pinchStartDist) step = -1;
                if (step != 0)
                {
                    ZoomAt(mid, step);
                    pinchStartDist = dist;
                    grabWorld = ScreenToWorld(mid);
                }
                transform.position += grabWorld - ScreenToWorld(mid);
                return;
            }

            pinching = false;
            if (ToolMode) return;   // un dedo es de la herramienta
            var t = touches[0];
            Vector2 pos = t.screenPosition;
            switch (t.phase)
            {
                case TouchPhase.Began:
                    if (!IsOverUI(pos)) BeginPress(pos);
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    if (pressing) DragTo(pos);
                    break;
                case TouchPhase.Ended:
                    if (pressing) EndPress(pos);
                    break;
                case TouchPhase.Canceled:
                    pressing = false;
                    dragging = false;
                    break;
            }
        }

        // ---------------- Lógica común ----------------
        private void BeginPress(Vector2 screenPos)
        {
            pressing = true;
            dragging = false;
            pressScreenPos = screenPos;
            grabWorld = ScreenToWorld(screenPos);
        }

        private void DragTo(Vector2 screenPos)
        {
            if (!dragging && (screenPos - pressScreenPos).magnitude > dragThresholdPx) dragging = true;
            if (dragging)
                transform.position += grabWorld - ScreenToWorld(screenPos);
        }

        private void EndPress(Vector2 screenPos)
        {
            if (!dragging && !ToolMode)
            {
                Vector2 world = ScreenToWorld(screenPos);
                if (debugTaps) Debug.Log($"[Camera] Tap en {world}");
                Tapped?.Invoke(world);
            }
            pressing = false;
            dragging = false;
        }

        // step: +1 acerca, −1 aleja.
        private void ZoomAt(Vector2 screenPos, int step)
        {
            int min = TryGetBounds(out Bounds b) ? MinFittingZoom(b.size, Screen.width, Screen.height) : MinZoomLevel;
            int next = StepZoom(zoomLevel, step, min);
            if (next == zoomLevel) return;
            bool fromFit = zoomLevel == FitZoomLevel;
            Vector3 before = ScreenToWorld(screenPos);
            zoomLevel = next;
            ApplyZoom();
            // Al entrar en "ajustar al mapa" la centra ClampToBounds; al salir, se centra en el punto señalado.
            if (fromFit) transform.position = new Vector3(before.x, before.y, transform.position.z);
            else transform.position += before - ScreenToWorld(screenPos);
        }

        // "Ajustar al mapa": tamaño para que quepa el mapa. Si no, nivel dentro de 1–4 y sin que la vista se salga del mapa,
        // con el tamaño ortográfico exacto para ese nivel.
        private void ApplyZoom()
        {
            bool hasBounds = TryGetBounds(out Bounds b);
            if (zoomLevel == FitZoomLevel && hasBounds)
            {
                cam.orthographicSize = FitOrthoSize(b.size, Screen.width, Screen.height);
                return;
            }
            int min = hasBounds ? MinFittingZoom(b.size, Screen.width, Screen.height) : MinZoomLevel;
            zoomLevel = ClampZoom(zoomLevel, min);
            cam.orthographicSize = OrthoSize(Screen.height, zoomLevel);
        }

        // Se recalcula cada frame, así que también sigue los cambios de resolución y de aspecto.
        private void ClampToBounds()
        {
            ApplyZoom();
            if (TryGetBounds(out Bounds b))
            {
                float h = cam.orthographicSize, w = h * cam.aspect;
                Vector3 p = transform.position;
                p.x = b.size.x <= w * 2f ? b.center.x : Mathf.Clamp(p.x, b.min.x + w, b.max.x - w);
                p.y = b.size.y <= h * 2f ? b.center.y : Mathf.Clamp(p.y, b.min.y + h, b.max.y - h);
                transform.position = p;
            }
            if (zoomLevel != FitZoomLevel) transform.position = SnapToScreenPixels(transform.position, zoomLevel);
        }

        /// <summary>
        /// Tamaño ortográfico con el que el mapa entero cabe en pantalla, justo por el lado que limita (nivel "ajustar al mapa").
        /// </summary>
        public static float FitOrthoSize(Vector2 mapSize, int screenWidth, int screenHeight) =>
            Mathf.Max(mapSize.y, mapSize.x * Mathf.Max(1, screenHeight) / Mathf.Max(1, screenWidth)) * 0.5f;

        /// <summary>
        /// Nivel al acercar (step &gt; 0) o alejar (step &lt; 0) desde 'current'. minAllowed es el nivel entero más alejado que
        /// cabe en el mapa (MinFittingZoom): al alejar desde él se pasa a "ajustar al mapa" y al acercar desde ahí se vuelve a él.
        /// </summary>
        public static int StepZoom(int current, int step, int minAllowed)
        {
            int min = ClampZoom(minAllowed, minAllowed);
            if (current == FitZoomLevel) return step > 0 ? min : FitZoomLevel;
            int next = current + Math.Sign(step);
            return next < min ? FitZoomLevel : ClampZoom(next, min);
        }

        /// <summary>Tamaño ortográfico con el que cada píxel de arte mide exactamente 'zoom' píxeles de pantalla.</summary>
        public static float OrthoSize(int screenHeight, int zoom) => screenHeight / (2f * PixelArt.PPU * zoom);

        /// <summary>Nivel de zoom entero que corresponde a un tamaño ortográfico (lo usan las burbujas de estado).</summary>
        public static int ZoomLevelOf(float orthoSize, int screenHeight) =>
            orthoSize > 0f ? Mathf.RoundToInt(screenHeight / (2f * PixelArt.PPU * orthoSize)) : MaxZoomLevel;

        /// <summary>Ajusta x e y a la rejilla de píxeles de pantalla (1 / (PPU × zoom) unidades).</summary>
        public static Vector3 SnapToScreenPixels(Vector3 p, int zoom) => PixelArt.Snap(p, PixelArt.PPU * zoom);

        /// <summary>El nivel más alejado con el que la vista cabe en el mapa; si ninguno cabe, el más cercano.</summary>
        public static int MinFittingZoom(Vector2 mapSize, int screenWidth, int screenHeight)
        {
            for (int z = MinZoomLevel; z < MaxZoomLevel; z++)
            {
                float h = OrthoSize(screenHeight, z), w = h * screenWidth / screenHeight;
                if (h * 2f <= mapSize.y && w * 2f <= mapSize.x) return z;
            }
            return MaxZoomLevel;
        }

        /// <summary>Nivel entre minAllowed (como poco 1) y 4.</summary>
        public static int ClampZoom(int zoom, int minAllowed) =>
            Mathf.Clamp(zoom, Mathf.Clamp(minAllowed, MinZoomLevel, MaxZoomLevel), MaxZoomLevel);

        // Límites de NestGrid; sin rejilla, sin límites.
        private bool TryGetBounds(out Bounds b)
        {
            b = NestGrid.Instance != null ? NestGrid.Instance.WorldBounds : default;
            return NestGrid.Instance != null;
        }

        private Vector3 ScreenToWorld(Vector2 screenPos)
        {
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            w.z = 0f;
            return w;
        }

        /// <summary>El punto de pantalla está sobre la UI (también lo usa el modo Construcción).</summary>
        public static bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screenPos };
            UiHits.Clear();
            es.RaycastAll(data, UiHits);
            return UiHits.Count > 0;
        }
    }
}
