using Myrmutation.Building;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Ants
{
    /// <summary>
    /// Dibujo en pixel art de la hormiga (A13), en el hijo "Visual" del prefab. Nunca gira ni escala:
    /// · Capas (patas, abdomen, tórax, cabeza, mandíbulas, antenas) en el mismo lienzo, pivote abajo en el centro de la
    ///   hormiga (lo pone PixelArtImporter). El tamaño del lienzo no importa aquí: basta con reasignar los sprites.
    /// · Si alguna capa tiene sprite, se ocultan las formas antiguas del prefab; si no, siguen de respaldo.
    /// · Patas por fotogramas: avanzan con la distancia recorrida (pxPerFrame), así no patinan, con un tope de cambios
    ///   por segundo reales (maxLegFps) para que a ×2 y ×3 no sean un borrón; sin Moving, la de parada.
    /// · En pozos (tramo vertical) gira el hijo de las capas (Pixel) ±90° exactos, cabeza hacia donde va y patas contra
    ///   la pared (la más cercana; en un pozo simétrico, la del lado al que mira). En llano y rampas, sin giro.
    /// · Excavando (DigPose), postura decidida por bloque: de lado, recta, mirando al bloque y a 0–12 px de su cara, con
    ///   los pies en el suelo real; hacia arriba o abajo en un pozo estrecho, ±90° con la cabeza en el bloque y una obrera
    ///   en cada pared; en salas y huecos anchos, recta en el suelo con la cabeza cabeceando hacia el bloque.
    ///   El cabeceo de excavar también es de aquí (AntActuator solo pone el estado Digging), con fase y ritmo propios.
    /// · Cabeza según la casta (la casta ya no se nota por el tamaño).
    /// · Voltea con flipX según AntActuator.FacingRight y refleja la x y el giro de sus hijos (así también vale el dibujo
    ///   por formas del prefab mientras no haya sprites).
    /// · En LateUpdate ajusta su posición a los píxeles de arte (1/64 u); la posición lógica de la hormiga sigue continua.
    ///   Lo que otros escriban en localPosition (balanceo de AntActuator, desplazamiento de AntSpread) se respeta.
    /// </summary>
    [DisallowMultipleComponent]
    public class AntPixelVisual : MonoBehaviour
    {
        [Header("Capas (todas vacías = se deja el dibujo del prefab; mandíbulas y antenas pueden ir vacías)")]
        [SerializeField] private SpriteRenderer legs;
        [SerializeField] private SpriteRenderer abdomen;
        [SerializeField] private SpriteRenderer thorax;
        [SerializeField] private SpriteRenderer head;
        [SerializeField] private SpriteRenderer mandible;
        [SerializeField] private SpriteRenderer antennae;

        [Header("Fotogramas")]
        [Tooltip("Patas al andar (4 fotogramas). Vacío = patas sin animar")]
        [SerializeField] private Sprite[] legsWalk = new Sprite[0];
        [Tooltip("Patas parada")]
        [SerializeField] private Sprite legsIdle;
        [Tooltip("Píxeles de arte que avanza la hormiga por cada fotograma de patas (así no patinan a ninguna velocidad)")]
        [SerializeField] private float pxPerFrame = 5f;
        [Tooltip("Máximo de cambios de fotograma de patas por segundo real (con ×2 y ×3 no pasa de aquí)")]
        [SerializeField] private float maxLegFps = 12f;
        [Tooltip("Cabeza por casta, en el orden de CasteType (Minor, Media, Major). Vacía = la del prefab")]
        [SerializeField] private Sprite[] headByCaste = new Sprite[0];

        [Header("Pozos")]
        [Tooltip("El tramo es vertical (capas giradas 90°) si |dy| > esto × |dx|")]
        [SerializeField] private float verticalRatio = 2f;
        [Tooltip("Píxeles de arte del centro de la ruta a la pared si no hay rejilla o no se encuentra pared (pozo de 3 casillas)")]
        [SerializeField] private int fallbackWallPx = 24;
        [Tooltip("Casillas que se miran a cada lado buscando la pared del pozo (y arriba/abajo buscando suelo o techo al excavar)")]
        [SerializeField] private int maxWallScanCells = 8;

        [Header("Excavar")]
        [Tooltip("Píxeles de arte del pivote (centro de la hormiga) a la punta de la cabeza: cavando en vertical, la cabeza toca el bloque")]
        [SerializeField] private int headReachPx = 16;
        [Tooltip("De lado: al empezar el bloque, la cabeza se queda a una distancia al azar de 0 a esto (px de arte) de la cara")]
        [SerializeField] private int maxFaceGapPx = 12;
        [Tooltip("De lado: píxeles de arte por segundo (de juego) al andar hasta su sitio cuando la cara retrocede o da un pasito")]
        [SerializeField] private float approachPxPerSecond = 24f;
        [Tooltip("Excavar en vertical (±90°, patas en la pared) solo en un pozo de como mucho estas casillas de ancho, fuera " +
                 "de salas. En salas en obras, galerías y huecos anchos, recta en el suelo")]
        [SerializeField] private int narrowShaftCells = 3;
        [Tooltip("Píxeles de arte (enteros) que se adelanta la cabeza hacia el bloque en cada golpe")]
        [SerializeField] private int digBobPx = 2;
        [Tooltip("Golpes por segundo (aprox.) al excavar")]
        [SerializeField] private float digFrequency = 7f;
        [Tooltip("Variación del ritmo de golpes por hormiga (0,15 = ±15 %)")]
        [SerializeField] private float digRhythmVariation = 0.15f;
        [Tooltip("Segundos (de juego) entre gestos al azar mientras excava: un pasito de 1–2 px (de lado) o una pausa")]
        [SerializeField] private Vector2 gestureInterval = new Vector2(2f, 5f);
        [Tooltip("Segundos (de juego) que dura la pausa del cabeceo")]
        [SerializeField] private Vector2 pauseDuration = new Vector2(0.4f, 1f);

        [Header("Depuración (temporal)")]
        [Tooltip("Temporal: escribe en consola la postura cuando cambia o cambia su bloque (hormiga, cerebro, acción, bloque, " +
                 "Visual/Pixel, suelo o pared calculados)")]
        [SerializeField] private bool debugDigPose;

        private AntActuator actuator;
        private SpriteRenderer[] renderers;
        private Transform[] parts;
        private float[] partX, partAngle;
        private bool facingRight = true;
        private Vector3 logicalLocal, snappedLocal;
        private Vector3 lastAntPos;
        private float stride;   // fotogramas de patas avanzados (con decimales)
        private Transform layersRoot;   // hijo con las capas (Pixel): es lo que gira en los pozos
        private Vector3 layersBase;
        private bool climbing, goingUp;
        private Ant ant;
        private DigJob digJob;          // bloque que excava (se busca una vez al empezar)
        private bool digJobSearched;
        // Postura de excavar decidida para el bloque actual (Decide); se guarda hasta soltarlo.
        private bool hasDecision, decidedVertical, decidedDown, decidedSecond, decidedWallFound;
        private DigJob decidedJob;
        private Vector2Int decidedChunk, decidedWallCell;
        private int decidedWallPx;
        private Vector2Int lastChunk;   // el bloque anterior y su lado, para conservarlo en uno contiguo
        private bool lastSecond, hadLastSide;
        // De lado: hacia dónde mira, distancia deseada de la cabeza a la cara (px) y dónde está ahora el pivote (px locales).
        private bool decidedRight, faceDirty;
        private int decidedInPlace;   // recta con el bloque encima (1) o debajo (−1): no se acerca a ninguna cara; 0 = de lado
        private int faceGapPx;
        private float faceX, pivotPx, floorY;
        private int floorColumn;
        private NestGrid subscribedGrid;
        // Cabeceo y gestos al excavar: fase y ritmo propios de cada hormiga.
        private float bobPhase, bobRate = 1f, bobTime, pauseLeft, gestureTimer;
        private SpriteRenderer[] headLayers = new SpriteRenderer[0];   // cabeza, mandíbula y antenas: lo único que cabecea
        private float[] headBaseY = new float[0];
        private string poseName = "", poseDetail = "", loggedPose;   // depuración (debugDigPose)
        private DigJob loggedJob;
        private bool warnedScale;

        private void Awake()
        {
            actuator = GetComponentInParent<AntActuator>();
            ant = GetComponentInParent<Ant>();
            renderers = GetComponentsInChildren<SpriteRenderer>(true);
            var all = GetComponentsInChildren<Transform>(true);
            parts = new Transform[all.Length - 1];
            partX = new float[parts.Length];
            partAngle = new float[parts.Length];
            for (int i = 1; i < all.Length; i++)   // all[0] es este mismo objeto
            {
                parts[i - 1] = all[i];
                partX[i - 1] = all[i].localPosition.x;
                partAngle[i - 1] = all[i].localEulerAngles.z;
            }
            logicalLocal = transform.localPosition;
            snappedLocal = logicalLocal;
            if (actuator != null) lastAntPos = actuator.transform.position;
            // Las capas cuelgan de un mismo hijo; si cuelgan del propio Visual no se gira nada (el Visual no gira nunca).
            if (legs != null && legs.transform.parent != transform) layersRoot = legs.transform.parent;
            if (layersRoot != null) layersBase = layersRoot.localPosition;
            headLayers = new[] { head, mandible, antennae };
            headBaseY = new float[headLayers.Length];
            for (int i = 0; i < headLayers.Length; i++) if (headLayers[i] != null) headBaseY[i] = headLayers[i].transform.localPosition.y;
            bobPhase = Random.Range(0f, 2f * Mathf.PI);
            bobRate = 1f + Random.Range(-digRhythmVariation, digRhythmVariation);

            if (!HasArt()) return;
            foreach (var sr in renderers)
                if (!IsLayer(sr)) sr.enabled = false;   // formas antiguas
        }

        private bool HasArt() =>
            legsWalk.Length > 0 || HasSprite(legs) || HasSprite(abdomen) || HasSprite(thorax) ||
            HasSprite(head) || HasSprite(mandible) || HasSprite(antennae);

        private static bool HasSprite(SpriteRenderer sr) => sr != null && sr.sprite != null;

        private bool IsLayer(SpriteRenderer sr) =>
            sr == legs || sr == abdomen || sr == thorax || sr == head || sr == mandible || sr == antennae;

        /// <summary>Pone la cabeza de la casta (Nursery.ApplyCasteVisual).</summary>
        public void SetCaste(CasteType caste)
        {
            int i = (int)caste;
            if (head != null && i < headByCaste.Length && headByCaste[i] != null) head.sprite = headByCaste[i];
        }

        /// <summary>Mira a la derecha (true) o a la izquierda (false), sin escalar ni girar el Visual.</summary>
        public void SetFacing(bool right)
        {
            if (right == facingRight) return;
            facingRight = right;
            foreach (var sr in renderers) sr.flipX = !right;
            for (int i = 0; i < parts.Length; i++)
            {
                Vector3 p = parts[i].localPosition;
                p.x = right ? partX[i] : -partX[i];
                parts[i].localPosition = p;
                parts[i].localRotation = Quaternion.Euler(0f, 0f, right ? partAngle[i] : -partAngle[i]);
            }
        }

        private void OnDisable()
        {
            if (subscribedGrid != null) subscribedGrid.CellChanged -= OnCellChanged;
            subscribedGrid = null;
        }

        // Solo se recalculan la cara y el suelo cuando cambia una casilla de su bloque (no cada frame).
        private void OnCellChanged(Vector2Int cell)
        {
            if (hasDecision && !decidedVertical && subscribedGrid != null && subscribedGrid.CellToChunk(cell) == decidedChunk)
                faceDirty = true;
        }

        private void LateUpdate() => Tick(Time.deltaTime, Time.unscaledDeltaTime);

        private void Tick(float deltaTime, float realDeltaTime)
        {
            // Si otro ha movido el Visual desde el último ajuste, esa es la nueva posición lógica.
            if (transform.localPosition != snappedLocal) logicalLocal = transform.localPosition;
            transform.localRotation = Quaternion.identity;
            Transform parent = transform.parent;
            transform.localScale = UnscaledFrom(parent);
            Vector3 world = parent != null ? parent.TransformPoint(logicalLocal) : logicalLocal;
            transform.position = PixelArt.Snap(world);
            snappedLocal = transform.localPosition;

            if (actuator == null) return;
            Vector3 pos = actuator.transform.position;
            Vector2 moved = pos - lastAntPos;
            lastAntPos = pos;
            bool moving = actuator.Current == AntAction.Moving;
            float walkedPx = UpdatePose(moving, moved, deltaTime);
            AnimateLegs(moving || walkedPx > 0f, moved.magnitude * PixelArt.PPU + walkedPx, realDeltaTime);
            if (debugDigPose) LogPose();
        }

        /// <summary>
        /// Escala local que deja el dibujo a 1:1 aunque la raíz de la hormiga esté escalada (p. ej. una reina a ×1,5 en
        /// una escena): el pixel art no se escala. Avisa una vez por hormiga.
        /// </summary>
        private Vector3 UnscaledFrom(Transform parent)
        {
            if (parent == null) return Vector3.one;
            Vector3 s = parent.lossyScale;
            if (s == Vector3.one || s.x == 0f || s.y == 0f) return Vector3.one;
            if (!warnedScale)
            {
                warnedScale = true;
                Debug.LogWarning($"[AntPixelVisual] {(ant != null ? ant.Name : name)}: la raíz está escalada ({s}); el dibujo se " +
                                 "deja a escala 1. Quita la escala de la instancia en la escena.", this);
            }
            return new Vector3(1f / s.x, 1f / s.y, 1f);
        }

        // Temporal (debugDigPose): una línea al cambiar de postura o de bloque reservado.
        private void LogPose()
        {
            var job = digJob ?? FindDigJob();
            if (poseName == loggedPose && job == loggedJob) return;
            loggedPose = poseName;
            loggedJob = job;
            var brain = GetComponentInParent<IAntBrain>();
            string brainText = brain != null ? $"{brain.Goal}{(brain.IsSuspended ? " (suspendido)" : "")}" : "sin cerebro";
            string jobText = job != null ? $"{job.Chunk} hueco {(job.WorkerAt(1) == ant ? 1 : 0)}" : "no encontrado";
            string pixelText = layersRoot != null ? $"{layersRoot.localPosition.ToString("F4")} {layersRoot.localEulerAngles.z:0}°" : "-";
            Debug.Log($"[AntPixelVisual] {(ant != null ? ant.Name : name)}: cerebro {brainText}, acción {actuator.Current}, " +
                      $"bloque {jobText}, postura {poseName}, Visual {transform.position.ToString("F4")}, Pixel {pixelText}, {poseDetail}", this);
        }

        /// <summary>Volteo y giro de las capas: 0° en llano y rampas, ±90° en pozos. Sin moverse en el frame, se queda como estaba.</summary>
        /// <summary>Postura de este frame. Devuelve los px que el dibujo ha andado por su cuenta (excavando de lado).</summary>
        private float UpdatePose(bool moving, Vector2 moved, float deltaTime)
        {
            if (actuator.Current == AntAction.Digging && layersRoot != null && NestGrid.Instance != null)
            {
                climbing = false;
                return DigPose(NestGrid.Instance, deltaTime);
            }
            digJob = null;
            digJobSearched = false;
            if (hasDecision)
            {
                // Suelta el bloque: la cabeza vuelve a su sitio y se recuerda el lado por si el siguiente es contiguo.
                NudgeHead(0f);
                hasDecision = false;
                lastChunk = decidedChunk;
                lastSecond = decidedSecond;
                hadLastSide = true;
            }

            if (!moving || layersRoot == null) climbing = false;
            else if (moved.sqrMagnitude > 0f)
            {
                climbing = Mathf.Abs(moved.y) > verticalRatio * Mathf.Abs(moved.x);
                goingUp = moved.y > 0f;
            }

            poseName = climbing ? "pozo" : "recta";
            poseDetail = "";
            if (!climbing)
            {
                SetFacing(actuator.FacingRight);
                if (layersRoot == null) return 0f;
                layersRoot.localPosition = layersBase;
                layersRoot.localRotation = Quaternion.identity;
                return 0f;
            }

            // Girada +90° las patas (−y) miran a +x; −90°, a −x. Con el volteo, la cabeza queda hacia donde va.
            bool feetRight = WallOnRight(out int wallPx);
            poseDetail = $"pared {(feetRight ? "derecha" : "izquierda")} a {wallPx} px";
            SetFacing(feetRight == goingUp);
            layersRoot.localPosition = new Vector3((feetRight ? wallPx : -wallPx) / (float)PixelArt.PPU, 0f, layersBase.z);
            layersRoot.localRotation = Quaternion.Euler(0f, 0f, feetRight ? 90f : -90f);
            return 0f;
        }

        /// <summary>
        /// Postura al excavar, según dónde está el bloque respecto a la hormiga (no según el último movimiento), decidida
        /// una vez por bloque (Decide) y guardada hasta soltarlo:
        /// · Vertical: ±90° con la cabeza tocando el fondo o el techo y las patas contra una pared (una obrera en cada una);
        ///   la pared solo se recalcula si la guardada se excava.
        /// · De lado: recta, mirando al bloque, con la cabeza a una distancia propia (0–maxFaceGapPx) de la cara de casillas
        ///   que quedan y los pies en el suelo real. Cuando la cara retrocede, anda hasta su distancia (patas animadas).
        /// Además, cabeceo con fase y ritmo propios y, cada pocos segundos, un pasito o una pausa. Todo en px enteros.
        /// Devuelve los px que ha andado el dibujo en este frame (para las patas).
        /// </summary>
        private float DigPose(NestGrid grid, float deltaTime)
        {
            if (!digJobSearched || (digJob != null && !digJob.HasWorker(ant))) { digJob = FindDigJob(); digJobSearched = true; }
            // Desde la hormiga y no desde el Visual: su posición lógica no cambia mientras excava.
            Vector3 at = PixelArt.Snap(actuator.transform.position);
            Vector2Int cell = grid.WorldToCell(at);
            if (!hasDecision || decidedJob != digJob) Decide(grid, at, cell);
            else if (decidedVertical && decidedWallFound && IsOpen(grid.Get(decidedWallCell))) FindWall(grid, cell);   // la pared se excavó

            float nudge = DigBob(deltaTime, out bool step);
            float walked = decidedVertical ? VerticalPose(grid, at, cell) : SidePose(grid, at, cell, step, deltaTime);
            NudgeHead(nudge);   // después del volteo, que deja la x de las capas en su sitio
            return walked;
        }

        // Vertical: ±90° con la cabeza en el fondo o el techo y las patas contra la pared decidida.
        private float VerticalPose(NestGrid grid, Vector3 at, Vector2Int cell)
        {
            bool feetRight = decidedSecond;   // vertical: la primera a la izquierda, la segunda a la derecha
            SetFacing(feetRight != decidedDown);   // como en los pozos: cabeza hacia el bloque
            poseName = $"{(decidedDown ? "excavar abajo" : "excavar arriba")} ({(feetRight ? "derecha" : "izquierda")})";
            poseDetail = $"{(decidedDown ? "fondo" : "techo")} y = {EdgeY(grid, cell, decidedDown ? -1 : 1):F4}, " +
                         $"pared a {decidedWallPx} px";
            // La cabeza (a headReachPx del pivote) toca el fondo o el techo, que es el bloque.
            float y = decidedDown
                ? Px(EdgeY(grid, cell, -1) - at.y, 0f) + headReachPx / (float)PixelArt.PPU
                : Px(EdgeY(grid, cell, 1) - at.y, 0f) - headReachPx / (float)PixelArt.PPU;
            layersRoot.localPosition = new Vector3((feetRight ? decidedWallPx : -decidedWallPx) / (float)PixelArt.PPU, y, layersBase.z);
            layersRoot.localRotation = Quaternion.Euler(0f, 0f, feetRight ? 90f : -90f);
            return 0f;
        }

        /// <summary>
        /// De lado: la cara es el primer frente de casillas sin vaciar del bloque en la dirección a la que mira (se recalcula
        /// solo al cambiar una casilla del bloque). El pivote anda en px enteros hasta quedar a faceGapPx de ella.
        /// </summary>
        private float SidePose(NestGrid grid, Vector3 at, Vector2Int cell, bool step, float deltaTime)
        {
            int dir = decidedRight ? 1 : -1;
            if (faceDirty)
            {
                faceDirty = false;
                float x = decidedInPlace != 0 ? float.NaN : FaceX(grid, decidedChunk, decidedRight);
                if (!float.IsNaN(x)) faceX = x;
                floorColumn = int.MinValue;   // el suelo también puede haber cambiado (con el bloque debajo, es el suelo)
            }
            if (step) faceGapPx = Mathf.Clamp(faceGapPx + Random.Range(1, 3) * (Random.value < 0.5f ? 1 : -1), 0, maxFaceGapPx);

            // Donde quiere estar (px locales del pivote): la cabeza, a faceGapPx de la cara; con el bloque encima o debajo,
            // en su sitio.
            float target = decidedInPlace != 0 ? 0f
                : Mathf.Round((faceX - dir * (headReachPx + faceGapPx) / (float)PixelArt.PPU - at.x) * PixelArt.PPU);
            float before = pivotPx;
            if (pivotPx != target)
            {
                float next = Mathf.MoveTowards(pivotPx, target, approachPxPerSecond * deltaTime);
                // Un pasito no puede dejarla donde el suelo cambia de altura: se queda donde estaba.
                if (step && SideFloorY(grid, at, cell, next) != SideFloorY(grid, at, cell, pivotPx)) next = pivotPx;
                pivotPx = next;
            }
            float px = Mathf.Round(pivotPx);
            float floorPx = Px(SideFloorY(grid, at, cell, px) - at.y, layersBase.y);

            SetFacing(decidedRight);
            poseName = decidedInPlace > 0 ? "excavar recta, bloque encima" : decidedInPlace < 0 ? "excavar recta, bloque debajo"
                : $"excavar de lado ({faceGapPx} px)";
            poseDetail = $"cara x = {faceX:F4}, suelo y = {floorY:F4}";
            layersRoot.localPosition = new Vector3(px / PixelArt.PPU, floorPx, layersBase.z);
            layersRoot.localRotation = Quaternion.identity;
            // Distancia real andada (sin redondear): avanzando 0,4 px por frame, el dibujo salta 1 px cada pocos frames, pero
            // las patas siguen andando en todos (si no, vuelven a la de parada y nunca pasan del primer fotograma).
            return Mathf.Abs(pivotPx - before);
        }

        // Suelo real bajo la columna del pivote (px locales); se recalcula solo si cambia la columna o una casilla del bloque.
        private float SideFloorY(NestGrid grid, Vector3 at, Vector2Int cell, float localPx)
        {
            int column = grid.WorldToCell(new Vector3(at.x + localPx / PixelArt.PPU, at.y, 0f)).x;
            if (column != floorColumn) { floorColumn = column; floorY = EdgeY(grid, new Vector2Int(column, cell.y), -1); }
            return floorY;
        }

        // Primer frente de casillas sin vaciar del bloque mirando hacia 'right' (borde que da a la hormiga). NaN si no queda.
        private static float FaceX(NestGrid grid, Vector2Int chunk, bool right)
        {
            Vector2Int origin = chunk * NestGrid.ChunkSize;
            for (int k = 0; k < NestGrid.ChunkSize; k++)
            {
                int x = origin.x + (right ? k : NestGrid.ChunkSize - 1 - k);
                for (int y = 0; y < NestGrid.ChunkSize; y++)
                    if (!IsOpen(grid.Get(new Vector2Int(x, origin.y + y))))
                        return grid.CellToWorld(new Vector2Int(x, origin.y)).x + (right ? -0.5f : 0.5f) * grid.CellSize;
            }
            return float.NaN;
        }

        /// <summary>
        /// Cabeceo de excavar: solo la cabeza, la mandíbula y las antenas se adelantan 'px' hacia el bloque y vuelven: hacia
        /// donde mira (de lado; en vertical, con las capas giradas, también da al bloque) o, recta con el bloque encima o
        /// debajo, hacia arriba o abajo. Patas, tórax y abdomen quietos.
        /// </summary>
        private void NudgeHead(float px)
        {
            int up = hasDecision && !decidedVertical ? decidedInPlace : 0;
            float x = up != 0 ? 0f : (facingRight ? px : -px) / PixelArt.PPU;
            for (int i = 0; i < headLayers.Length; i++)
            {
                var sr = headLayers[i];
                if (sr == null) continue;
                Vector3 p = sr.transform.localPosition;
                p.x = x;
                p.y = headBaseY[i] + up * px / PixelArt.PPU;
                sr.transform.localPosition = p;
            }
        }

        /// <summary>
        /// Cabeceo de excavar con fase y ritmo propios (px enteros que se adelanta la cabeza). Cada gestureInterval, al
        /// azar, una pausa del cabeceo o (step = true) un pasito de 1–2 px, que solo usa la postura de lado.
        /// </summary>
        private float DigBob(float deltaTime, out bool step)
        {
            step = false;
            gestureTimer -= deltaTime;
            if (gestureTimer <= 0f)
            {
                gestureTimer = Random.Range(gestureInterval.x, gestureInterval.y);
                if (!decidedVertical && decidedInPlace == 0 && Random.value < 0.5f) step = true;
                else pauseLeft = Random.Range(pauseDuration.x, pauseDuration.y);
            }
            if (pauseLeft > 0f) pauseLeft -= deltaTime;
            else bobTime += deltaTime * digFrequency * bobRate * 2f * Mathf.PI;
            return Mathf.Round(Mathf.Max(0f, Mathf.Sin(bobTime + bobPhase)) * digBobPx);
        }

        /// <summary>
        /// Decide la postura de este bloque y la guarda.
        /// Vertical solo si el bloque está más arriba o abajo que de lado, en un pozo estrecho (InNarrowShaft) y con pared y
        /// fondo o techo encontrados. Si no (salas en obras, galerías, huecos anchos), recta en el suelo real:
        /// · Bloque de lado: mira al bloque y elige al azar su distancia a la cara (0–maxFaceGapPx); anda hasta su sitio.
        /// · Bloque encima o debajo: se queda en su sitio mirando hacia el lado del bloque (justo encima: el lado que tenía),
        ///   y la cabeza cabecea hacia arriba o abajo.
        /// En vertical, el lado ('second': derecha):
        /// 1) si la compañera del bloque ya tiene el suyo, el contrario (la que llega después coge el libre: nadie se mueve);
        /// 2) si empiezan a la vez, la de id menor a la izquierda y la otra a la derecha;
        /// 3) sola, el lado que tenía si viene de un bloque contiguo; si no, la izquierda.
        /// No usa el índice de obrera de DigJob (puede intercambiarse), la pared más cercana (empata y oscila) ni el
        /// movimiento de ningún frame.
        /// </summary>
        private void Decide(NestGrid grid, Vector3 at, Vector2Int cell)
        {
            if (hasDecision) { lastChunk = decidedChunk; lastSecond = decidedSecond; hadLastSide = true; }
            hasDecision = true;
            decidedJob = digJob;
            decidedChunk = digJob != null ? digJob.Chunk : new Vector2Int(int.MinValue, int.MinValue);
            Vector2 toBlock = digJob != null
                ? (Vector2)(grid.CellToWorld(digJob.Chunk * NestGrid.ChunkSize + Vector2Int.one) - at)
                : new Vector2(actuator.FacingRight ? 1f : -1f, 0f);
            bool blockAboveOrBelow = Mathf.Abs(toBlock.y) > Mathf.Abs(toBlock.x);
            decidedDown = toBlock.y < 0f;
            gestureTimer = Random.Range(gestureInterval.x, gestureInterval.y);

            // Vertical solo en un pozo estrecho de verdad, con su pared y su fondo o techo; si falta algo, recta.
            decidedVertical = blockAboveOrBelow && InNarrowShaft(grid, cell);
            if (decidedVertical)
            {
                DecideWallSide();
                FindWall(grid, cell);
                if (decidedWallFound && !float.IsNaN(EdgeY(grid, cell, decidedDown ? -1 : 1))) return;
                decidedVertical = false;
            }

            decidedInPlace = blockAboveOrBelow ? (decidedDown ? -1 : 1) : 0;
            // Con el bloque encima o debajo mira hacia su lado; si está justo encima o debajo, conserva el que tenía.
            decidedRight = !blockAboveOrBelow ? (digJob != null ? digJob.FacingRight : actuator.FacingRight)
                : Mathf.Abs(toBlock.x) > grid.CellSize * 0.5f ? toBlock.x > 0f : facingRight;
            faceGapPx = Random.Range(0, maxFaceGapPx + 1);
            faceX = digJob != null && decidedInPlace == 0 ? FaceX(grid, decidedChunk, decidedRight) : float.NaN;
            if (float.IsNaN(faceX)) faceX = at.x + (decidedRight ? 1f : -1f) * (headReachPx + faceGapPx) / (float)PixelArt.PPU;
            faceDirty = false;
            floorColumn = int.MinValue;
            // Sale de donde está el dibujo ahora y anda hasta su sitio (SidePose), sin aparecer de golpe.
            pivotPx = Mathf.Round(layersRoot.localPosition.x * PixelArt.PPU);
            if (subscribedGrid != grid)
            {
                if (subscribedGrid != null) subscribedGrid.CellChanged -= OnCellChanged;
                grid.CellChanged += OnCellChanged;
                subscribedGrid = grid;
            }
        }

        // Lado de la pared en vertical (ver Decide).
        private void DecideWallSide()
        {
            Ant partner = digJob == null ? null : digJob.WorkerAt(0) == ant ? digJob.WorkerAt(1) : digJob.WorkerAt(0);
            var partnerVisual = partner != null ? partner.GetComponentInChildren<AntPixelVisual>(true) : null;
            if (partnerVisual != null && partnerVisual.hasDecision && partnerVisual.decidedVertical && partnerVisual.decidedJob == digJob)
                decidedSecond = !partnerVisual.decidedSecond;
            else if (partner != null)
                decidedSecond = ant.GetInstanceID() > partner.GetInstanceID();
            else
                decidedSecond = hadLastSide && IsNextTo(lastChunk, decidedChunk) && lastSecond;
        }

        /// <summary>
        /// Pozo estrecho: ni la hormiga ni el bloque están en la huella de una sala (hecha o en plano) y el hueco libre a su
        /// altura mide como mucho narrowShaftCells casillas (con pared a los dos lados).
        /// </summary>
        private bool InNarrowShaft(NestGrid grid, Vector2Int cell)
        {
            if (InRoomFootprint(grid, cell)) return false;
            if (digJob != null && InRoomFootprint(grid, digJob.Chunk * NestGrid.ChunkSize + Vector2Int.one)) return false;
            int width = 1;
            for (int dir = -1; dir <= 1; dir += 2)
                for (int i = 1; IsOpen(grid.Get(new Vector2Int(cell.x + dir * i, cell.y))); i++)
                    if (++width > narrowShaftCells) return false;
            return true;
        }

        private static bool InRoomFootprint(NestGrid grid, Vector2Int c)
        {
            if (grid.Get(c) == CellType.Room) return true;
            if (!(Digging.Current is DigPlanner planner)) return false;
            for (int i = 0; i < planner.RoomCount; i++)
            {
                planner.GetRoom(i, out _, out RectInt rect);
                if (rect.Contains(c)) return true;
            }
            return false;
        }

        // Pared del lado decidido: la primera casilla no libre a ese lado (respaldo fallbackWallPx si no hay).
        private void FindWall(NestGrid grid, Vector2Int cell)
        {
            int dir = decidedSecond ? 1 : -1;
            decidedWallFound = TryWallCell(grid, cell, dir, out decidedWallCell);
            decidedWallPx = decidedWallFound
                ? Mathf.RoundToInt(Mathf.Abs(grid.CellToWorld(decidedWallCell).x - dir * grid.CellSize * 0.5f
                                             - PixelArt.Snap(actuator.transform.position).x) * PixelArt.PPU)
                : fallbackWallPx;
        }

        private bool TryWallCell(NestGrid grid, Vector2Int cell, int dir, out Vector2Int wall)
        {
            for (int i = 1; i <= maxWallScanCells; i++)
            {
                wall = new Vector2Int(cell.x + dir * i, cell.y);
                if (!IsOpen(grid.Get(wall))) return true;
            }
            wall = default;
            return false;
        }

        private static bool IsNextTo(Vector2Int a, Vector2Int b) =>
            Mathf.Abs(a.x - b.x) <= 1 && Mathf.Abs(a.y - b.y) <= 1;

        private DigJob FindDigJob()
        {
            if (!(Digging.Current is DigPlanner planner) || ant == null) return null;
            for (int i = 0; i < planner.ActiveJobCount; i++)
            {
                var job = planner.GetActiveJob(i);
                if (job != null && job.HasWorker(ant)) return job;
            }
            return null;
        }

        // Borde de la primera casilla no libre hacia abajo (dir −1: el suelo) o hacia arriba (dir 1: el techo), desde esta
        // misma casilla. NaN si no la hay en maxWallScanCells.
        private float EdgeY(NestGrid grid, Vector2Int cell, int dir)
        {
            for (int i = 0; i <= maxWallScanCells; i++)
            {
                var c = new Vector2Int(cell.x, cell.y + dir * i);
                if (!IsOpen(grid.Get(c))) return grid.CellToWorld(c).y - dir * grid.CellSize * 0.5f;
            }
            return float.NaN;
        }

        // Distancia redondeada a píxeles de arte; 'fallback' (en u) si no se encontró el borde.
        private static float Px(float v, float fallback) =>
            float.IsNaN(v) ? fallback : Mathf.Round(v * PixelArt.PPU) / PixelArt.PPU;

        private bool WallOnRight(out int px) => WallOnRight(out px, out _);

        /// <summary>
        /// Pared del pozo para las patas (la más cercana; si están igual, la del lado al que mira) y su distancia en px;
        /// 'otherPx', la de la pared de enfrente. Sin rejilla o sin pared encontrada, fallbackWallPx.
        /// </summary>
        private bool WallOnRight(out int px, out int otherPx)
        {
            px = otherPx = fallbackWallPx;
            var grid = NestGrid.Instance;
            if (grid == null) return actuator.FacingRight;
            Vector3 at = transform.position;
            Vector2Int cell = grid.WorldToCell(at);
            if (!IsOpen(grid.Get(cell))) return actuator.FacingRight;
            float left = at.x - WallX(grid, cell, -1), right = WallX(grid, cell, 1) - at.x;
            if (float.IsInfinity(left) && float.IsInfinity(right)) return actuator.FacingRight;
            bool toRight = Mathf.Abs(left - right) * PixelArt.PPU < 1f ? actuator.FacingRight : right < left;
            float near = toRight ? right : left, far = toRight ? left : right;
            px = Mathf.RoundToInt(near * PixelArt.PPU);
            if (!float.IsInfinity(far)) otherPx = Mathf.RoundToInt(far * PixelArt.PPU);
            return toRight;
        }

        // Borde de la primera casilla no libre en esa dirección (±infinito si no la hay en maxWallScanCells).
        private float WallX(NestGrid grid, Vector2Int cell, int dir)
        {
            for (int i = 1; i <= maxWallScanCells; i++)
            {
                var c = new Vector2Int(cell.x + dir * i, cell.y);
                if (!IsOpen(grid.Get(c))) return grid.CellToWorld(c).x - dir * grid.CellSize * 0.5f;
            }
            return dir * float.PositiveInfinity;
        }

        private static bool IsOpen(CellType t) => t == CellType.Dug || t == CellType.Room || t == CellType.Surface;

        /// <summary>
        /// Un fotograma cada pxPerFrame px recorridos de verdad (velocidad, B8 y pausa incluidos), como mucho maxLegFps
        /// cambios por segundo real.
        /// </summary>
        private void AnimateLegs(bool moving, float movedPx, float realDeltaTime)
        {
            if (legs == null || legsWalk.Length == 0) return;
            if (!moving) { stride = 0f; if (legsIdle != null) legs.sprite = legsIdle; return; }
            stride = (stride + Mathf.Min(movedPx / pxPerFrame, maxLegFps * realDeltaTime)) % legsWalk.Length;
            legs.sprite = legsWalk[(int)stride];
        }
    }
}
