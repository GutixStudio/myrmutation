using System;
using System.Collections.Generic;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using UnityEngine;

namespace Myrmutation.Ants
{
    /// <summary>
    /// B9 · Hormiga por capas en pixel art. Sustituye a las formas sueltas (círculos y cuadrados) del prefab.
    ///
    /// Capas (AntLayer), todas en el MISMO lienzo y con el pivote abajo al centro (se apilan en la misma posición):
    /// patas · patas de fondo · abdomen · tórax · 2.º tórax · cabeza · mandíbula · antenas · casco.
    ///   · Obrera con rig (AntRig, la de Naroa: 50 × 27 px): orden de dibujo, piezas y desplazamiento por fotograma y
    ///     capa salen del rig. El dibujo mira a la izquierda (facesLeft): se voltea para mirar hacia donde anda.
    ///   · Obrera antigua sin rig (32 × 20): las piezas de BodySet, sin patas de fondo, 2.º tórax ni casco.
    ///   · Reina (la de Naroa: 58 × 32 px): fotogramas enteros, todos en la capa Legs; las demás, vacías. También mira a la
    ///     izquierda (queenFacesLeft). No lleva piezas de genes ni de SetPart.
    ///   · Se crean como hijos de "Visual" (dentro de un hijo "Layers"): AntActuator sigue volteando y girando "Visual",
    ///     y AntSpread, AntSelection y AntStatusBubble lo siguen encontrando por su nombre.
    ///
    /// Animación (sin interpolar: todo se mueve a píxeles enteros):
    ///   · Andar: un fotograma de patas según la distancia recorrida. Con rig, cada capa va a su desplazamiento de ese
    ///     fotograma; sin rig, el cuerpo sube 1 px en los fotogramas impares.
    ///   · Parada: con rig, el fotograma 1; sin rig, el fotograma de patas quieto. La reina, su bucle de parada (también al
    ///     comer y descansar: no tiene capas que mover).
    ///   · Trabajar: el cuerpo sube y baja 1 px. Comer: la cabeza baja 1 px a ratos.
    ///   · Excavar: cabeceo; cabeza, mandíbula y antenas bajan y avanzan 1 px a golpes.
    ///   · Casco (con rig): mientras tiene un bloque reservado (AntBrain: Goal Dig y HasDigJob, al avisar StateChanged),
    ///     también yendo hacia él y entre bloques seguidos. Sin cerebro que mande (sin AntBrain, apagado o suspendido,
    ///     como con DigTestDriver), mientras excava.
    ///   El balanceo suave de AntActuator se desactiva solo cuando la hormiga tiene este componente.
    ///
    /// Castas: cambian la cabeza y la mandíbula (no se escala el cuerpo). Nursery.ApplyCasteVisual llama a SetCaste.
    /// Con rig, una pieza de casta que no es del lienzo del rig se ignora (se usa la del rig, la Media).
    ///
    /// Taras (en la reina, en el dibujo entero):
    /// piezas dibujadas con los 4 grises de referencia (KeyTones) → cambio de PALETA; piezas ya coloreadas (el
    /// arte de Naroa) → se cambia el tono de cada píxel y se conservan brillo y sombreado. En los dos casos sale del color
    /// de la tara (GeneData.tint) y la textura resultante se guarda en caché.
    ///
    /// Genes (C10), con rig: la pieza del gen (bodyPart, bodyPart2 en el 2.º tórax, legFrames y legBackFrames en las
    /// patas) se pone en el lienzo del rig con los desplazamientos de su capa. Si no es de ese lienzo, no se pone: se
    /// tiñen las capas de su ranura con GeneData.tint (cambio de tono, como las taras) y se avisa en el editor.
    /// API: SetPart(slot, sprite) cambia una pieza; SetPalette / ClearPalette fijan la paleta. Escucha AntMutated.
    ///
    /// Tamaño: lo que depende de él (AntSpread, AntSelection, AntStatusBubble) lee Width, Top y GroundOffset.
    /// Escala: PixelsPerUnit = PixelArt.PPU (64 px = 1 u). Las piezas se importan a ese mismo valor.
    /// </summary>
    [DisallowMultipleComponent]
    public class AntVisual : MonoBehaviour
    {
        /// <summary>Píxeles por unidad de las piezas: la escala única del pixel art (PixelArt.PPU).</summary>
        public const float PixelsPerUnit = PixelArt.PPU;

        /// <summary>Los 4 grises de referencia con los que se dibujan las piezas (oscuro → claro).</summary>
        public static readonly Color32[] KeyTones =
        {
            new Color32(32, 32, 32, 255), new Color32(96, 96, 96, 255),
            new Color32(160, 160, 160, 255), new Color32(224, 224, 224, 255),
        };

        /// <summary>behaviorTag del gen/tara de pasos cortos (Patas cortas).</summary>
        public const string ShortStepTag = "PatasCortas";

        private const int LayerCount = AntRig.LayerCount;
        private static readonly Vector2Int QueenCanvas = new Vector2Int(58, 32);
        private static readonly Vector2Int OldWorkerCanvas = new Vector2Int(32, 20);

        /// <summary>Ancho (u) de la reina: su lienzo.</summary>
        public static float QueenWidth => QueenCanvas.x / PixelsPerUnit;

        [Serializable]
        public class BodySet
        {
            [Tooltip("Patas: 4 fotogramas al andar (0-3) y 1 parada (4)")]
            public Sprite[] legs = new Sprite[5];
            public Sprite abdomen;
            public Sprite thorax;
            public Sprite antenna;
        }

        [Serializable]
        public class CasteLook
        {
            public CasteType caste;
            public Sprite head;
            public Sprite mandible;
        }

        [Header("Referencias")]
        [Tooltip("Hijo Visual del prefab (lo voltea y gira AntActuator)")]
        [SerializeField] private Transform visual;
        [Tooltip("Material de los sprites (vacío = el de por defecto del proyecto)")]
        [SerializeField] private Material spriteMaterial;

        [Header("Obrera")]
        [Tooltip("Montaje por capas de la obrera (Data/Ants/ObreraRig). Vacío = las piezas de 'Worker' sin rig")]
        [SerializeField] private AntRig workerRig;
        [Tooltip("Piezas sin rig (lienzo 32 × 20). Con rig no se usan")]
        [SerializeField] private BodySet worker = new BodySet();
        [Tooltip("Cabeza y mandíbula de cada casta. Con rig, solo cuentan las del lienzo del rig")]
        [SerializeField] private CasteLook[] castes = Array.Empty<CasteLook>();
        [Tooltip("Paleta normal de las obreras: los 4 colores que sustituyen a los grises de referencia (oscuro → claro)")]
        [SerializeField]
        private Color[] workerPalette =
        {
            new Color32(42, 22, 13, 255), new Color32(110, 58, 32, 255),
            new Color32(196, 103, 63, 255), new Color32(232, 154, 106, 255),
        };

        [Header("Reina (fotogramas enteros de 58 × 32)")]
        [Tooltip("Parada, en bucle. Los asigna Myrmutation → Hormiga → Asignar fotogramas de la reina")]
        [SerializeField] private Sprite[] queenIdle = Array.Empty<Sprite>();
        [Tooltip("Andar. El 1.º es el mismo dibujo que el 1.º de la parada")]
        [SerializeField] private Sprite[] queenWalk = Array.Empty<Sprite>();
        [Tooltip("El dibujo mira a la izquierda: se voltea para que mire hacia donde anda")]
        [SerializeField] private bool queenFacesLeft = true;
        [Tooltip("Fotogramas por segundo de la parada")]
        [SerializeField] private float queenIdleRate = 6f;
        [Tooltip("Distancia (u) que recorre por cada fotograma de andar")]
        [SerializeField] private float queenStride = 0.09f;

        [Header("Taras")]
        [Tooltip("Color de la tara si su gen tiene el tinte en blanco")]
        [SerializeField] private Color defaultFlawColor = new Color(0.55f, 0.85f, 0.35f);
        [Tooltip("Saturación mínima de la paleta de una tara (para que se note aunque el color del gen sea pálido)")]
        [Range(0f, 1f)][SerializeField] private float minFlawSaturation = 0.35f;

        [Header("Colocación")]
        [Tooltip("Altura (u) de los pies respecto al punto de la hormiga: quedan en el suelo del túnel. Al borde inferior " +
                 "del lienzo se le resta además la fila opaca más baja de las patas (GroundOffset)")]
        [SerializeField] private float groundOffset = -0.175f;
        [Tooltip("Mantiene el tamaño en píxeles aunque la raíz de la hormiga esté escalada")]
        [SerializeField] private bool keepPixelSize = true;

        [Header("Animación")]
        [Tooltip("Distancia (u) que recorre por cada fotograma de patas")]
        [SerializeField] private float strideLength = 0.045f;
        [Tooltip("Con el gen de behaviorTag PatasCortas, el paso mide esto por la longitud normal (se nota como saltitos)")]
        [Range(0.2f, 1f)][SerializeField] private float shortStepFactor = 0.6f;
        [Tooltip("Cambios por segundo del balanceo al trabajar")]
        [SerializeField] private float workRate = 4f;
        [Tooltip("Cambios por segundo de la cabeza al comer")]
        [SerializeField] private float eatRate = 3f;
        [Tooltip("Golpes por segundo del cabeceo al excavar")]
        [SerializeField] private float digRate = 7f;
        [Tooltip("Mordiscos por segundo al forcejear (B11)")]
        [SerializeField] private float fightRate = 9f;

        private Ant ant;
        private AntActuator actuator;
        private AntBrain brain;
        private Transform layersRoot;
        private readonly SpriteRenderer[] renderers = new SpriteRenderer[LayerCount];
        private readonly Sprite[] partOverride = new Sprite[LayerCount];
        private readonly Color[] layerTint = new Color[LayerCount];   // tinte de un gen que no ha podido poner su pieza
        private Sprite[] legFrames = new Sprite[5];
        private Sprite[] legBackFrames = Array.Empty<Sprite>();
        private Sprite[] geneLegFrames, geneLegBackFrames;   // fotogramas de patas de un gen (GeneData.legFrames…)
        private float stepFactor = 1f;
        private Color[] paletteOverride;
        private CasteData casteOverride;
        private bool built;
        private int feetRow;   // fila opaca más baja de las patas, en px del lienzo

        private Vector3 lastPos;
        private float walked;
        private float animTime;
        private int legFrame = -1;
        private Vector2Int bodyOffset, headOffset;

        private static readonly Dictionary<long, Sprite> recolorCache = new Dictionary<long, Sprite>();
        private static readonly Dictionary<int, int> lowestRowCache = new Dictionary<int, int>();
        private static bool warnedNotReadable;
#if UNITY_EDITOR
        private static readonly HashSet<GeneData> warnedGenes = new HashSet<GeneData>();
#endif

        /// <summary>Lienzo actual en píxeles (el del rig, 58 × 32 la reina o 32 × 20 la obrera sin rig).</summary>
        public Vector2Int CanvasSize => Rig != null ? Rig.canvas : IsQueen ? QueenCanvas : OldWorkerCanvas;

        /// <summary>Ancho (u) de la hormiga: su lienzo.</summary>
        public float Width => CanvasSize.x / PixelsPerUnit;

        /// <summary>Altura (u) del borde inferior del lienzo respecto al punto de la hormiga (pies en el suelo).</summary>
        public float GroundOffset => groundOffset - feetRow / PixelsPerUnit;

        /// <summary>Altura (u) del borde superior del lienzo respecto al punto de la hormiga.</summary>
        public float Top => GroundOffset + CanvasSize.y / PixelsPerUnit;

        /// <summary>Capa de la cabeza (Layers/Head): se mueve con el rig y el cabeceo, y se voltea con la hormiga. Null hasta construir las capas.</summary>
        public SpriteRenderer HeadLayer => built ? renderers[(int)AntLayer.Head] : null;

        /// <summary>Rig en uso (null en la reina o sin rig).</summary>
        public AntRig Rig => IsQueen ? null : workerRig;

        private Ant Owner => ant != null ? ant : ant = GetComponent<Ant>();
        private bool IsQueen => Owner != null && Owner.IsQueen;

        // ================= CICLO =================

        private void Awake()
        {
            ant = GetComponent<Ant>();
            actuator = GetComponent<AntActuator>();
            brain = GetComponent<AntBrain>();
            if (visual == null) visual = transform.Find("Visual");
            if (visual == null) visual = transform;
            BuildLayers();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<AntMutated>(OnMutated);
            if (brain != null) brain.StateChanged += OnBrainChanged;
            lastPos = transform.position;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<AntMutated>(OnMutated);
            if (brain != null) brain.StateChanged -= OnBrainChanged;
        }

        private void Start() => Refresh();

        private void LateUpdate()
        {
            if (!built) return;
            PlaceRoot();
            Animate();
        }

        // ================= API =================

        /// <summary>Cambia la casta (cabeza y mandíbula). La llama Nursery.ApplyCasteVisual al nacer.</summary>
        public void SetCaste(CasteData caste)
        {
            casteOverride = caste;
            if (built) Refresh();
        }

        /// <summary>
        /// Sustituye la pieza de un hueco del cuerpo por otro sprite del mismo lienzo (null = vuelve a la de su casta).
        /// Legs con un solo sprite deja las patas sin animar. En la reina no hace nada: su dibujo no va por piezas.
        /// </summary>
        public void SetPart(BodySlot slot, Sprite sprite)
        {
            int i = SlotToLayer(slot);
            if (i < 0 || IsQueen) return;
            partOverride[i] = sprite;
            if (built) ApplySprites();
        }

        /// <summary>Paleta propia (4 colores, oscuro → claro) en vez de la de su casta y sus taras. null = ClearPalette.</summary>
        public void SetPalette(Color[] palette)
        {
            paletteOverride = palette != null && palette.Length >= KeyTones.Length ? palette : null;
            if (built) ApplySprites();
        }

        public void ClearPalette() => SetPalette(null);

        /// <summary>Vuelve a leer casta y genes y redibuja todas las capas.</summary>
        public void Refresh()
        {
            if (!built) return;
            ApplyGenes();
            ApplySprites();
        }

        // ================= CONSTRUCCIÓN =================

        private void BuildLayers()
        {
            var old = visual.Find("Layers");
            layersRoot = old != null ? old : new GameObject("Layers").transform;
            layersRoot.SetParent(visual, false);
            layersRoot.localRotation = Quaternion.identity;

            for (int i = 0; i < LayerCount; i++)
            {
                string n = ((AntLayer)i).ToString();
                var t = layersRoot.Find(n);
                var go = t != null ? t.gameObject : new GameObject(n);
                go.transform.SetParent(layersRoot, false);
                var sr = go.GetComponent<SpriteRenderer>();
                if (sr == null) sr = go.AddComponent<SpriteRenderer>();
                if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
                renderers[i] = sr;
            }
            built = true;
            PlaceRoot();
        }

        private void ApplyGenes()
        {
            for (int i = 0; i < LayerCount; i++) { partOverride[i] = null; layerTint[i] = Color.white; }
            geneLegFrames = geneLegBackFrames = null;
            stepFactor = 1f;
            if (Owner == null || Owner.Genes == null) return;
            var rig = Rig;
            foreach (var g in Owner.Genes)
            {
                if (g == null) continue;
                if (g.behaviorTag == ShortStepTag) stepFactor = shortStepFactor;
                if (IsQueen) continue;   // dibujo entero: sin piezas ni tinte por ranura
                if (rig != null) ApplyGeneWithRig(g, rig);
                else ApplyGeneWithoutRig(g);
            }
        }

        private void ApplyGeneWithoutRig(GeneData g)
        {
            if (g.slot == BodySlot.Legs)
            {
                // Las patas se cambian con legFrames (4 de andar + 1 parada), nunca con bodyPart.
                if (g.legFrames != null && g.legFrames.Length >= 5) geneLegFrames = g.legFrames;
                return;
            }
            int i = SlotToLayer(g.slot);
            if (g.bodyPart != null && i >= 0) partOverride[i] = g.bodyPart;
        }

        /// <summary>Pone las piezas del gen si son del lienzo del rig; si no, tiñe las capas de su ranura.</summary>
        private void ApplyGeneWithRig(GeneData g, AntRig rig)
        {
            if (g.slot == BodySlot.None) return;
            int n = rig.FrameCount;
            bool hasArt, fits;
            if (g.slot == BodySlot.Legs)
            {
                bool front = HasAny(g.legFrames), back = HasAny(g.legBackFrames);
                hasArt = front || back;
                fits = hasArt && (!front || FramesFit(g.legFrames, n, rig)) && (!back || FramesFit(g.legBackFrames, n, rig));
                if (fits) { if (front) geneLegFrames = g.legFrames; if (back) geneLegBackFrames = g.legBackFrames; }
            }
            else
            {
                Sprite second = g.slot == BodySlot.Thorax ? g.bodyPart2 : null;
                hasArt = g.bodyPart != null || second != null;
                fits = hasArt && (g.bodyPart == null || rig.Fits(g.bodyPart)) && (second == null || rig.Fits(second));
                if (fits)
                {
                    if (g.bodyPart != null) partOverride[SlotToLayer(g.slot)] = g.bodyPart;
                    if (second != null) partOverride[(int)AntLayer.Thorax2] = second;
                }
            }
            if (fits) return;

            if (!g.isFlaw)   // las taras ya cambian el tono de toda la hormiga
                foreach (var layer in SlotLayers(g.slot)) layerTint[(int)layer] = g.tint;
#if UNITY_EDITOR
            if (hasArt && warnedGenes.Add(g))
                Debug.LogWarning($"[AntVisual] La pieza del gen {g.name} no es del lienzo del rig ({rig.canvas.x} × {rig.canvas.y}): " +
                                 "no se pone, solo se tiñe su ranura.", g);
#endif
        }

        private void ApplySprites()
        {
            var rig = Rig;
            var palette = CurrentPalette(out var flaw);
            if (IsQueen) ApplyQueenSprites();
            else if (rig != null) ApplyRigSprites(rig, palette, flaw);
            else ApplyBodySetSprites(palette, flaw);

            feetRow = int.MaxValue;
            foreach (var s in legFrames) if (s != null) feetRow = Mathf.Min(feetRow, LowestOpaqueRow(s));
            foreach (var s in legBackFrames) if (s != null) feetRow = Mathf.Min(feetRow, LowestOpaqueRow(s));
            if (feetRow == int.MaxValue) feetRow = 0;

            for (int i = 0; i < LayerCount; i++) renderers[i].sortingOrder = i;   // dentro del SortingGroup de Visual (AntSpread)
            if (rig != null)
                for (int i = 0; i < rig.drawOrder.Length; i++) renderers[(int)rig.drawOrder[i]].sortingOrder = i;

            for (int i = 0; i < LayerCount; i++) Recolor(i, palette, flaw);
            legFrames = Recolored(legFrames, (int)AntLayer.Legs, palette, flaw);
            legBackFrames = Recolored(legBackFrames, (int)AntLayer.LegsBack, palette, flaw);

            ShowHelmet(BrainInCharge && HasDigJob());
            legFrame = -1;   // que Animate vuelva a poner las patas y las capas
            ShowFrame(rig != null || IsQueen ? 0 : 4, Vector2Int.zero, Vector2Int.zero);
            PlaceRoot();
        }

        private void ApplyRigSprites(AntRig rig, Color[] palette, Color flaw)
        {
            int n = rig.FrameCount;
            if (legFrames.Length != n) legFrames = new Sprite[n];
            if (legBackFrames.Length != n) legBackFrames = new Sprite[n];
            var legsOverride = partOverride[(int)AntLayer.Legs];
            for (int f = 0; f < n; f++)
            {
                legFrames[f] = geneLegFrames != null ? geneLegFrames[f] : legsOverride != null ? legsOverride : rig.frames[f].legs;
                legBackFrames[f] = geneLegBackFrames != null ? geneLegBackFrames[f] : rig.frames[f].legsBack;
            }

            var look = LookFor(casteOverride != null ? casteOverride : Owner != null ? Owner.Caste : null);
            Sprite head = look != null && rig.Fits(look.head) ? look.head : rig.head;
            Sprite mandible = look != null && rig.Fits(look.mandible) ? look.mandible : rig.mandible;
            for (int i = 0; i < LayerCount; i++)
            {
                var layer = (AntLayer)i;
                if (layer == AntLayer.Legs || layer == AntLayer.LegsBack) continue;
                renderers[i].sprite = layer == AntLayer.Head ? head : layer == AntLayer.Mandible ? mandible : rig.Single(layer);
            }
        }

        /// <summary>Reina: los fotogramas enteros en la capa Legs (primero la parada y luego el andar) y las demás, vacías.</summary>
        private void ApplyQueenSprites()
        {
            legFrames = new Sprite[queenIdle.Length + queenWalk.Length];
            queenIdle.CopyTo(legFrames, 0);
            queenWalk.CopyTo(legFrames, queenIdle.Length);
            legBackFrames = Array.Empty<Sprite>();
            foreach (var r in renderers) r.sprite = null;
        }

        private void ApplyBodySetSprites(Color[] palette, Color flaw)
        {
            var set = worker;
            var look = LookFor(casteOverride != null ? casteOverride : Owner != null ? Owner.Caste : null);
            Sprite head = look?.head, mandible = look?.mandible;

            if (legFrames.Length != 5) legFrames = new Sprite[5];
            legBackFrames = Array.Empty<Sprite>();
            for (int f = 0; f < 5; f++)
            {
                if (geneLegFrames != null && f < geneLegFrames.Length && geneLegFrames[f] != null) legFrames[f] = geneLegFrames[f];
                else if (partOverride[(int)AntLayer.Legs] != null) legFrames[f] = partOverride[(int)AntLayer.Legs];
                else legFrames[f] = set.legs != null && f < set.legs.Length ? set.legs[f] : null;
            }
            renderers[(int)AntLayer.Abdomen].sprite = set.abdomen;
            renderers[(int)AntLayer.Thorax].sprite = set.thorax;
            renderers[(int)AntLayer.Head].sprite = head;
            renderers[(int)AntLayer.Mandible].sprite = mandible;
            renderers[(int)AntLayer.Antenna].sprite = set.antenna;
            renderers[(int)AntLayer.Thorax2].sprite = null;
            renderers[(int)AntLayer.Helmet].sprite = null;
            renderers[(int)AntLayer.LegsBack].sprite = null;
        }

        /// <summary>Capa de un solo dibujo: la pieza del gen o de SetPart (si hay) o la de base, con paleta y tinte.</summary>
        private void Recolor(int layer, Color[] palette, Color flaw)
        {
            if (layer == (int)AntLayer.Legs || layer == (int)AntLayer.LegsBack) return;
            var s = partOverride[layer] != null ? partOverride[layer] : renderers[layer].sprite;
            renderers[layer].sprite = Recolor(s, palette, flaw, layerTint[layer], minFlawSaturation);
        }

        private Sprite[] Recolored(Sprite[] frames, int layer, Color[] palette, Color flaw)
        {
            for (int f = 0; f < frames.Length; f++) frames[f] = Recolor(frames[f], palette, flaw, layerTint[layer], minFlawSaturation);
            return frames;
        }

        private CasteLook LookFor(CasteData caste)
        {
            if (castes == null || castes.Length == 0) return null;
            if (caste != null) foreach (var c in castes) if (c != null && c.caste == caste.caste) return c;
            foreach (var c in castes) if (c != null && c.caste == CasteType.Media) return c;
            return castes[0];
        }

        // ================= PALETA Y TINTE =================

        /// <summary>Paleta de los grises de referencia y color de la tara (alfa 0 = sin tara).</summary>
        private Color[] CurrentPalette(out Color flaw)
        {
            flaw = Color.clear;
            GeneData flawGene = null;
            if (Owner != null && Owner.Genes != null)
                foreach (var g in Owner.Genes) if (g != null && g.isFlaw) flawGene = g;   // la última tara manda
            if (flawGene != null) flaw = flawGene.tint != Color.white ? flawGene.tint : defaultFlawColor;

            if (paletteOverride != null) return paletteOverride;
            if (IsQueen) return null;   // arte ya coloreado: no tiene grises que cambiar
            return flawGene == null ? workerPalette : FlawPalette(workerPalette, flaw);
        }

        /// <summary>Misma luminosidad que la paleta base (conserva el sombreado), con el tono y la saturación de la tara.</summary>
        private Color[] FlawPalette(Color[] basePalette, Color flawColor)
        {
            var result = new Color[basePalette.Length];
            for (int i = 0; i < basePalette.Length; i++) result[i] = Shade(basePalette[i], flawColor, minFlawSaturation);
            return result;
        }

        /// <summary>El color c con el tono de 'target' y su saturación (al menos minSat), conservando su brillo.</summary>
        private static Color Shade(Color c, Color target, float minSat)
        {
            Color.RGBToHSV(target, out float h, out float s, out _);
            s = Mathf.Max(s, minSat);
            Color.RGBToHSV(c, out _, out float cs, out float cv);
            var r = Color.HSVToRGB(h, Mathf.Clamp01(s * (0.6f + 0.6f * cs)), cv);
            r.a = c.a;
            return r;
        }

        /// <summary>
        /// Devuelve el sprite con:
        ///   · los grises de referencia cambiados por la paleta (los demás colores, como los ojos o la corona, se quedan);
        ///   · si la pieza no tiene ningún gris de referencia (arte ya coloreado) y hay tara, el tono de la tara en todos
        ///     sus píxeles;
        ///   · si la capa tiene tinte de gen (no blanco), el tono del gen en todos sus píxeles.
        /// Necesita la textura con Read/Write activado; si no, usa el original.
        /// </summary>
        private static Sprite Recolor(Sprite source, Color[] palette, Color flaw, Color tint, float minFlawSat)
        {
            bool hasFlaw = flaw.a > 0f, hasTint = tint != Color.white;
            if (source == null || (palette == null && !hasFlaw && !hasTint)) return source;
            int hash;
            unchecked { hash = (PaletteHash(palette) * 31 + ((Color32)flaw).GetHashCode()) * 31 + ((Color32)tint).GetHashCode(); }
            long key = ((long)source.GetInstanceID() << 32) ^ (uint)hash;
            if (recolorCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var tex = source.texture;
            if (!tex.isReadable)
            {
                if (!warnedNotReadable)
                    Debug.LogWarning($"[AntVisual] La textura {tex.name} no tiene Read/Write activado: no se puede cambiar su paleta.", tex);
                warnedNotReadable = true;
                return source;
            }

            var r = source.rect;   // no textureRect: la malla Tight recorta las filas vacías y el pivote es del lienzo
            var pixels = tex.GetPixels32();
            int texW = tex.width;
            int w = Mathf.RoundToInt(r.width), hgt = Mathf.RoundToInt(r.height);
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
            var outPixels = new Color32[w * hgt];

            bool colored = true;
            for (int y = 0; y < hgt && colored; y++)
                for (int x = 0; x < w; x++)
                    if (KeyIndex(pixels[(y0 + y) * texW + x0 + x]) >= 0) { colored = false; break; }

            for (int y = 0; y < hgt; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 c = pixels[(y0 + y) * texW + x0 + x];
                    if (c.a > 0)
                    {
                        int k = KeyIndex(c);
                        if (k >= 0 && palette != null) { Color32 p = palette[k]; p.a = c.a; c = p; }
                        else if (colored && hasFlaw) c = Shade(c, flaw, minFlawSat);
                        if (hasTint) c = Shade(c, tint, 0f);
                    }
                    outPixels[y * w + x] = c;
                }

            var copy = new Texture2D(w, hgt, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = tex.name + "_pal",
            };
            copy.SetPixels32(outPixels);
            copy.Apply(false, true);
            var pivot = new Vector2(source.pivot.x / r.width, source.pivot.y / r.height);
            var sprite = Sprite.Create(copy, new Rect(0, 0, w, hgt), pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = source.name;
            recolorCache[key] = sprite;
            return sprite;
        }

        private static int KeyIndex(Color32 c)
        {
            if (c.a == 0 || c.r != c.g || c.g != c.b) return -1;
            for (int i = 0; i < KeyTones.Length; i++) if (KeyTones[i].r == c.r) return i;
            return -1;
        }

        private static int PaletteHash(Color[] palette)
        {
            if (palette == null) return 0;
            unchecked
            {
                int h = 17;
                foreach (var c in palette) h = h * 31 + ((Color32)c).GetHashCode();
                return h;
            }
        }

        /// <summary>Primera fila (desde abajo, en px del sprite) con algún píxel opaco; 0 si no se puede leer.</summary>
        private static int LowestOpaqueRow(Sprite s)
        {
            int id = s.GetInstanceID();
            if (lowestRowCache.TryGetValue(id, out int row)) return row;
            row = 0;
            var tex = s.texture;
            if (tex.isReadable)
            {
                var r = s.rect;
                int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y), w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
                var px = tex.GetPixels32();
                row = -1;
                for (int y = 0; y < h && row < 0; y++)
                    for (int x = 0; x < w; x++)
                        if (px[(y0 + y) * tex.width + x0 + x].a > 0) { row = y; break; }
                if (row < 0) row = 0;
            }
            lowestRowCache[id] = row;
            return row;
        }

        // ================= ANIMACIÓN =================

        private void Animate()
        {
            Vector3 pos = transform.position;
            float moved = (pos - lastPos).magnitude;
            lastPos = pos;
            var action = actuator != null ? actuator.Current : AntAction.Idle;
            animTime += Time.deltaTime;

            var rig = Rig;
            bool queen = IsQueen;
            int frame = rig != null ? 0 : 4;   // parada: fotograma 1 del rig o patas quietas
            if (queen) frame = Mathf.FloorToInt(animTime * queenIdleRate) % Mathf.Max(1, queenIdle.Length);
            Vector2Int body = Vector2Int.zero, head = Vector2Int.zero;
            switch (action)
            {
                case AntAction.Moving:
                    walked += moved;
                    int step = Mathf.FloorToInt(walked / Mathf.Max(0.001f, (queen ? queenStride : strideLength) * stepFactor));
                    if (queen)
                    {
                        frame = queenIdle.Length + step % Mathf.Max(1, queenWalk.Length);
                        animTime = 0f;   // al pararse, el bucle empieza en su fotograma 1 (= el 1 de andar)
                    }
                    else if (rig != null && rig.FrameCount > 0)
                    {
                        int n = rig.FrameCount;
                        frame = step % n;
                        if (rig.playBackwards) frame = (n - frame) % n;
                    }
                    else
                    {
                        frame = step % 4;
                        if (frame % 2 == 1) body = Vector2Int.up;
                    }
                    break;
                case AntAction.Working:
                    if (Tick(workRate)) body = Vector2Int.up;
                    break;
                case AntAction.Eating:
                    if (Tick(eatRate)) head = Vector2Int.down;
                    break;
                case AntAction.Digging:
                    if (Tick(digRate)) head = new Vector2Int(1, -1);   // cabeceo: abajo y hacia delante
                    break;
                case AntAction.Fighting:
                    // Forcejeo (B11): muerde hacia delante, más rápido que al excavar.
                    if (Tick(fightRate)) head = new Vector2Int(1, 0);
                    break;
                default:
                    walked = 0f;
                    break;
            }

            if (!BrainInCharge) ShowHelmet(action == AntAction.Digging);   // escenas de prueba (DigTestDriver)
            ShowFrame(frame, body, head);
        }

        /// <summary>Pone las patas del fotograma y coloca cada capa en su desplazamiento (rig + cuerpo + cabeza), en px.</summary>
        private void ShowFrame(int frame, Vector2Int body, Vector2Int head)
        {
            var rig = Rig;
            bool changed = frame != legFrame;
            if (changed)
            {
                int legs = rig == null && partOverride[(int)AntLayer.Legs] != null ? 0 : frame;
                if (legs < legFrames.Length && legFrames[legs] != null) renderers[(int)AntLayer.Legs].sprite = legFrames[legs];
                renderers[(int)AntLayer.LegsBack].sprite = frame < legBackFrames.Length ? legBackFrames[frame] : null;
                legFrame = frame;
            }
            if (!changed && body == bodyOffset && head == headOffset) return;
            bodyOffset = body;
            headOffset = head;

            var rigFrame = rig != null && frame < rig.FrameCount ? rig.frames[frame] : null;
            for (int i = 0; i < LayerCount; i++)
            {
                var layer = (AntLayer)i;
                if (layer == AntLayer.Legs || layer == AntLayer.LegsBack) continue;
                var px = rigFrame != null ? rigFrame.Offset(layer) : Vector2Int.zero;
                px += body;
                if (layer >= AntLayer.Head) px += head;   // cabeza, mandíbula, antenas y casco
                renderers[i].transform.localPosition = new Vector3(px.x, px.y, 0f) / PixelsPerUnit;
            }
        }

        private bool BrainInCharge => brain != null && brain.enabled && !brain.IsSuspended;

        private bool HasDigJob() => brain.Goal == BrainGoal.Dig && brain.HasDigJob;

        private void OnBrainChanged(BrainGoal goal, BrainStep step)
        {
            if (BrainInCharge) ShowHelmet(HasDigJob());
        }

        private void ShowHelmet(bool on)
        {
            var helmet = renderers[(int)AntLayer.Helmet];
            on &= helmet.sprite != null;
            if (helmet.enabled != on) helmet.enabled = on;
        }

        private bool Tick(float rate) => Mathf.FloorToInt(animTime * Mathf.Max(0.01f, rate)) % 2 == 1;

        /// <summary>
        /// Coloca "Layers": pies en el suelo, volteado si el dibujo mira a la izquierda (AntActuator voltea "Visual" para
        /// mirar a la derecha) y, con keepPixelSize, compensando la escala de la raíz para que un píxel mida siempre lo mismo.
        /// </summary>
        private void PlaceRoot()
        {
            float k = 1f;
            if (keepPixelSize)
            {
                float s = Mathf.Abs(transform.lossyScale.x);
                k = s > 0.0001f ? 1f / s : 1f;
            }
            var rig = Rig;
            bool facesLeft = IsQueen ? queenFacesLeft : rig != null && rig.facesLeft;
            var scale = new Vector3(facesLeft ? -k : k, k, 1f);
            if (layersRoot.localScale != scale) layersRoot.localScale = scale;
            var p = new Vector3(0f, GroundOffset * k, 0f);
            if (layersRoot.localPosition != p) layersRoot.localPosition = p;
        }

        // ================= AUXILIARES =================

        private void OnMutated(AntMutated e)
        {
            if (e.Ant == ant) Refresh();
        }

        private static bool HasAny(Sprite[] frames)
        {
            if (frames == null) return false;
            foreach (var s in frames) if (s != null) return true;
            return false;
        }

        private static bool FramesFit(Sprite[] frames, int count, AntRig rig)
        {
            if (frames.Length < count) return false;
            for (int f = 0; f < count; f++) if (!rig.Fits(frames[f])) return false;
            return true;
        }

        private static readonly AntLayer[] LegsLayers = { AntLayer.Legs, AntLayer.LegsBack };
        private static readonly AntLayer[] ThoraxLayers = { AntLayer.Thorax, AntLayer.Thorax2 };

        /// <summary>Capas que forman una ranura (las que se tiñen con el gen).</summary>
        private static AntLayer[] SlotLayers(BodySlot slot) => slot switch
        {
            BodySlot.Legs => LegsLayers,
            BodySlot.Thorax => ThoraxLayers,
            BodySlot.Head or BodySlot.Antennae or BodySlot.Abdomen or BodySlot.Mandible => new[] { (AntLayer)SlotToLayer(slot) },   // solo al refrescar
            _ => Array.Empty<AntLayer>(),
        };

        private static int SlotToLayer(BodySlot slot) => slot switch
        {
            BodySlot.Head => (int)AntLayer.Head,
            BodySlot.Antennae => (int)AntLayer.Antenna,
            BodySlot.Thorax => (int)AntLayer.Thorax,
            BodySlot.Abdomen => (int)AntLayer.Abdomen,
            BodySlot.Legs => (int)AntLayer.Legs,
            BodySlot.Mandible => (int)AntLayer.Mandible,
            _ => -1,
        };
    }
}
