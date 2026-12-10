using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Myrmutation.Building
{
    /// <summary>
    /// Dibuja el hormiguero con marching squares (diseno-construccion-beta.md §2).
    /// Rejilla dual: el Tilemap va desplazado media casilla y cada pieza tiene sus 4 esquinas
    /// en los centros de 4 casillas. La máscara sigue el nombre del sprite (ms_ + sup-izq, sup-der,
    /// inf-der, inf-izq; 1 = excavada). Las sillas (0101 y 1010) ya vienen dibujadas conectadas.
    /// Las piezas 1111 con alguna esquina en una casilla profunda (IsDeep) usan el interior oscuro ms_1111_d<máscara>_<v> (A17b);
    /// las demás, una variante de borde ms_XXXX, _v1 o _v2 elegida por posición. El Tilemap usa el material de multiplicar
    /// (TunelSombra): las piezas en gris oscurecen el fondo que hay debajo.
    /// Debajo pone un fondo de color por estrato (placeholder si no hay UndergroundBackdrop) y, entre el fondo y el Tilemap,
    /// el montículo de la entrada (§6) y la superficie (SurfaceBackdrop).
    /// </summary>
    public class NestRenderer : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private NestGrid nest;
        [Tooltip("Tilemap hijo de un Grid; el renderer ajusta el tamaño y la posición del Grid")]
        [SerializeField] private Tilemap tilemap;
        [Tooltip("Las 15 piezas ms_XXXX en cualquier orden: la forma se lee del nombre")]
        [SerializeField] private Sprite[] pieces;
        [Tooltip("Variantes de borde de las piezas: ms_XXXX_v1 y ms_XXXX_v2 en cualquier orden (la ms_1111 no tiene). Cada posición elige " +
                 "ms_XXXX, _v1 o _v2 con el mismo hash que los interiores; si falta una, se usa ms_XXXX")]
        [SerializeField] private Sprite[] pieceVariants;
        [Tooltip("Interior oscuro de los túneles: las 45 piezas ms_1111_d<máscara de profundidad>_<variante 0–2>, en cualquier orden")]
        [SerializeField] private Sprite[] interiorPieces;

        [Header("Fondo placeholder y color de los estratos (terrones de DigChunks)")]
        [SerializeField] private Color skyColor = new Color(0.55f, 0.75f, 0.9f);
        [SerializeField] private Color soilColor = new Color(0.45f, 0.3f, 0.18f);
        [SerializeField] private Color clayColor = new Color(0.6f, 0.38f, 0.25f);
        [SerializeField] private Color rockColor = new Color(0.35f, 0.33f, 0.32f);
        [Tooltip("Orden de dibujo del fondo; tiene que quedar por debajo de SurfaceBackdrop y del Tilemap")]
        [SerializeField] private int backgroundSortingOrder = -14;

        [Header("Puertas de las salas")]
        [Tooltip("Casillas de la sala, hacia dentro desde cada puerta con túnel, que se dibujan como túnel (debajo del arte de la sala, " +
                 "que lo tapa donde es opaco): sin franja de tierra entre el túnel y la boca de la cueva. Solo dibujo, no navegación")]
        [SerializeField] private int doorTunnelCells = 1;

        [Header("Montículo")]
        [Tooltip("Arte del montículo con su cráter (nest_mound, F11): se estira al ancho de sus casillas, con la base sobre el terreno " +
                 "y centrado en el cráter. Vacío: placeholder generado con el color de la tierra")]
        [SerializeField] private Sprite moundSprite;

        private const int InteriorVariants = 3;

        private Tile[] tiles;   // índice = máscara; 0 = sin pieza
        private Tile[,] variantTiles;   // [máscara, variante]; la 0 es tiles[máscara]
        private Tile[,] interiorTiles;   // [máscara de profundidad, variante]; [0, *] sin uso (es ms_1111)
        private Sprite whiteSprite, generatedMound;
        private Texture2D moundTexture;

        private void Awake()
        {
            tiles = BuildTiles(pieces, this);
            variantTiles = BuildVariantTiles();
            interiorTiles = BuildInteriorTiles();
        }

        /// <summary>Un Tile por pieza ms_XXXX, en el índice de su máscara (también lo usa BlueprintOverlay).</summary>
        public static Tile[] BuildTiles(Sprite[] pieces, UnityEngine.Object context)
        {
            var result = new Tile[16];
            foreach (var sprite in pieces)
            {
                string n = sprite.name;   // "ms_0101", "ms_0101_bp" o "ms_0101_0" si se importó como Multiple
                if (n.Length < 7 || !n.StartsWith("ms_")) { Debug.LogError($"[NestRenderer] Pieza sin nombre ms_XXXX: {n}", context); continue; }
                result[Convert.ToInt32(n.Substring(3, 4), 2)] = NewTile(sprite);
            }
            return result;
        }

        private static Tile NewTile(Sprite sprite)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;
            return tile;
        }

        // ms_XXXX_vN en [XXXX, N]; la 0 y las que faltan, ms_XXXX.
        private Tile[,] BuildVariantTiles()
        {
            var result = new Tile[16, InteriorVariants];
            foreach (var sprite in pieceVariants ?? Array.Empty<Sprite>())
            {
                string n = sprite != null ? sprite.name : "";
                if (n.Length != 10 || !n.StartsWith("ms_") || n[7] != '_' || n[8] != 'v' || n[9] < '1' || n[9] >= '0' + InteriorVariants)
                {
                    Debug.LogError($"[NestRenderer] Variante sin nombre ms_XXXX_vN: {n}", this);
                    continue;
                }
                result[Convert.ToInt32(n.Substring(3, 4), 2), n[9] - '0'] = NewTile(sprite);
            }
            for (int m = 0; m < 16; m++)
                for (int v = 0; v < InteriorVariants; v++)
                    if (result[m, v] == null) result[m, v] = tiles[m];
            return result;
        }

        // ms_1111_dXXXX_V en [XXXX, V]. Sin variante V, la _0; sin la máscara entera, ms_1111 (y un aviso por máscara).
        private Tile[,] BuildInteriorTiles()
        {
            var result = new Tile[16, InteriorVariants];
            foreach (var sprite in interiorPieces ?? Array.Empty<Sprite>())
            {
                string n = sprite != null ? sprite.name : "";
                if (n.Length != 15 ||!n.StartsWith("ms_1111_d") || n[13] != '_' || n[14] < '0' || n[14] >= '0' + InteriorVariants)
                {
                    Debug.LogError($"[NestRenderer] Interior sin nombre ms_1111_dXXXX_V: {n}", this);
                    continue;
                }
                result[Convert.ToInt32(n.Substring(9, 4), 2), n[14] - '0'] = NewTile(sprite);
            }
            for (int m = 1; m < 16; m++)
            {
                if (result[m, 0] == null)
                    Debug.LogWarning($"[NestRenderer] Falta el interior ms_1111_d{Convert.ToString(m, 2).PadLeft(4, '0')}_0: se usa ms_1111", this);
                for (int v = 1; v < InteriorVariants; v++)
                    if (result[m, v] == null) result[m, v] = result[m, 0];   // null si falta la _0: TileAt usa ms_1111
            }
            return result;
        }

        private void OnEnable() => nest.CellChanged += OnCellChanged;
        private void OnDisable() => nest.CellChanged -= OnCellChanged;

        private void Start()
        {
            float cs = nest.CellSize;
            var grid = tilemap.GetComponentInParent<Grid>();
            grid.cellSize = new Vector3(cs, cs, 0f);
            grid.transform.position = nest.transform.position - new Vector3(cs, cs, 0f) * 0.5f;

            // Pintado completo una sola vez; luego solo se repinta alrededor de cada cambio.
            int w = nest.Width + 1, h = nest.Height + 1;
            var positions = new Vector3Int[w * h];
            var arr = new TileBase[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    positions[y * w + x] = new Vector3Int(x, y, 0);
                    arr[y * w + x] = TileAt(x, y);
                }
            tilemap.SetTiles(positions, arr);

            BuildBackground();
            BuildMound();
        }

        private void OnDestroy()
        {
            foreach (var t in tiles) if (t != null) Destroy(t);
            for (int m = 0; m < 16; m++)
                for (int v = 1; v < InteriorVariants; v++)
                    if (variantTiles[m, v] != tiles[m]) Destroy(variantTiles[m, v]);
            for (int m = 1; m < 16; m++)
                for (int v = 0; v < InteriorVariants; v++)
                    if (interiorTiles[m, v] != null && (v == 0 || interiorTiles[m, v] != interiorTiles[m, 0])) Destroy(interiorTiles[m, v]);
            if (whiteSprite != null) Destroy(whiteSprite);
            if (generatedMound != null) Destroy(generatedMound);
            if (moundTexture != null) Destroy(moundTexture);
        }

        // Se repintan las piezas con alguna esquina a 2 casillas o menos (más doorTunnelCells en horizontal): la casilla cambia el
        // hueco de las 4 piezas que la tocan, el de las puertas de sala vecinas y las casillas de dentro junto a ellas (ver
        // IsHollow) y la profundidad de sus 8 vecinas (ver IsDeep).
        private void OnCellChanged(Vector2Int c)
        {
            int rx = 2 + Mathf.Max(0, doorTunnelCells);
            for (int dy = -2; dy <= 3; dy++)
                for (int dx = -rx; dx <= rx + 1; dx++)
                    tilemap.SetTile(new Vector3Int(c.x + dx, c.y + dy, 0), TileAt(c.x + dx, c.y + dy));
        }

        // La pieza dual (x, y) tiene sus esquinas en las casillas (x-1, y), (x, y), (x, y-1) y (x-1, y-1).
        private TileBase TileAt(int x, int y)
        {
            int mask = (IsHollow(x - 1, y) || IsMouth(x - 1, y) ? 8 : 0) | (IsHollow(x, y) || IsMouth(x, y) ? 4 : 0)
                     | (IsHollow(x, y - 1) ? 2 : 0) | (IsHollow(x - 1, y - 1) ? 1 : 0);
            int variant = InteriorVariant(x, y);
            if (mask != 15) return variantTiles[mask, variant];
            int depth = (IsDeep(x - 1, y) ? 8 : 0) | (IsDeep(x, y) ? 4 : 0) | (IsDeep(x, y - 1) ? 2 : 0) | (IsDeep(x - 1, y - 1) ? 1 : 0);
            Tile interior = depth == 0 ? null : interiorTiles[depth, variant];
            return interior != null ? interior : tiles[15];
        }

        // Variante fija por posición (bordes e interiores): el mismo sitio siempre da la misma pieza, sin parpadeo al repintar.
        private static int InteriorVariant(int x, int y) => (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % InteriorVariants;

        // Profunda: hueca (IsHollow) y sus 8 vecinas también; fuera del mapa Get da Blocked, que no es hueca.
        private bool IsDeep(int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (!IsHollow(x + dx, y + dy)) return false;
            return true;
        }

        // Boca del cráter: la superficie justo encima de un túnel cuenta como hueco solo en las esquinas de arriba de la pieza que
        // la une con él. Así el túnel queda abierto, cortado en recto media casilla por encima, en vez de cerrado con una tapa.
        private bool IsMouth(int x, int y) =>
            nest.Get(new Vector2Int(x, y)) == CellType.Surface && nest.Get(new Vector2Int(x, y - 1)) == CellType.Dug;

        // Para el dibujo la superficie cuenta como cerrada: si no, se pintaría túnel sobre el cielo. Las salas las dibuja su
        // prefab (§3); de ellas solo es hueca la casilla de puerta con túnel al lado y las doorTunnelCells de dentro junto a
        // ella: el túnel sigue por debajo del arte de la sala hasta la boca de la cueva, sin franja de tierra en medio.
        // Por el anillo de pared, una casilla Room con Dug en horizontal solo puede ser de puerta (las 3 filas de abajo).
        // Solo es el dibujo: la casilla sigue siendo Room y la navegación no cambia.
        private bool IsHollow(int x, int y)
        {
            CellType t = nest.Get(new Vector2Int(x, y));
            if (t == CellType.Dug) return true;
            return t == CellType.Room && (DoorWithin(x, y, -1) || DoorWithin(x, y, 1));
        }

        // Hay túnel (Dug) a como mucho doorTunnelCells + 1 casillas en la dirección 'step', con solo casillas Room en medio.
        private bool DoorWithin(int x, int y, int step)
        {
            for (int d = 1; d <= doorTunnelCells + 1; d++)
            {
                CellType t = nest.Get(new Vector2Int(x + d * step, y));
                if (t == CellType.Dug) return true;
                if (t != CellType.Room) return false;
            }
            return false;
        }

        // Una franja por cada tramo de filas seguidas con el mismo fondo (cielo, tierra, arcilla, roca).
        // Con SurfaceBackdrop en el NestGrid, el cielo lo pone su arte: solo se pintan las filas de terreno. Con UndergroundBackdrop,
        // el terreno también: no se pinta nada.
        private void BuildBackground()
        {
            if (nest.TryGetComponent<UndergroundBackdrop>(out _)) return;
            whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.zero, 4f);
            float cs = nest.CellSize;
            int rows = nest.TryGetComponent<SurfaceBackdrop>(out _) ? nest.TerrainRows : nest.Height;
            int start = 0;
            Color current = RowColor(0);
            for (int y = 1; y <= rows; y++)
            {
                Color c = y < rows ? RowColor(y) : Color.clear;
                if (y < rows && c == current) continue;

                var go = new GameObject("Fondo");
                go.transform.SetParent(transform, false);
                go.transform.position = nest.transform.position + new Vector3(0f, start * cs, 0f);
                go.transform.localScale = new Vector3(nest.Width * cs, (y - start) * cs, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = whiteSprite;
                sr.color = current;
                sr.sortingOrder = backgroundSortingOrder;

                start = y;
                current = c;
            }
        }

        // El sprite va con la base sobre el terreno, centrado en el montículo y estirado a su ancho. El generado sigue
        // GroundHeightAt, que sobresale media casilla por cada lado de las casillas del montículo.
        private void BuildMound()
        {
            int minX = -1, maxX = -1, top = 0;
            for (int x = 0; x < nest.Width; x++)
            {
                int h = nest.MoundHeight(x);
                if (h == 0) continue;
                if (minX < 0) minX = x;
                maxX = x;
                top = Mathf.Max(top, h);
            }
            if (minX < 0) return;

            int widthCells = maxX - minX + 1;
            Sprite sprite = moundSprite;
            if (sprite == null)
            {
                widthCells += 2;
                sprite = generatedMound = BuildMoundSprite(minX - 1, widthCells, top);
            }

            float cs = nest.CellSize;
            Bounds b = sprite.bounds;
            float scale = widthCells * cs / b.size.x;
            var go = new GameObject("Montículo");
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            go.transform.position = nest.transform.position
                + new Vector3((minX + maxX + 1) * 0.5f * cs - b.center.x * scale, nest.TerrainRows * cs - b.min.y * scale, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = backgroundSortingOrder + 1;
        }

        private Sprite BuildMoundSprite(int x0, int widthCells, int heightCells)
        {
            const int pixelsPerCell = 8;
            int w = widthCells * pixelsPerCell, h = heightCells * pixelsPerCell;
            var pixels = new Color32[w * h];   // transparente
            Color32 soil = soilColor;
            for (int i = 0; i < w; i++)
            {
                float ground = (nest.GroundHeightAt(x0 + (i + 0.5f) / pixelsPerCell) - nest.TerrainRows) * pixelsPerCell;
                for (int j = 0; j < h && j + 0.5f < ground; j++) pixels[j * w + i] = soil;
            }
            moundTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            moundTexture.SetPixels32(pixels);
            moundTexture.Apply();
            return Sprite.Create(moundTexture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f), pixelsPerCell);
        }

        private Color RowColor(int y)
        {
            // La columna 0 es borde (Blocked); la 1 dice si la fila es superficie.
            if (nest.Get(new Vector2Int(1, y)) == CellType.Surface) return skyColor;
            return StratumColor(nest.StratumAt(new Vector2Int(1, y)));
        }

        /// <summary>Color del terreno de un estrato (lo usan también los terrones de DigChunks).</summary>
        public Color StratumColor(Stratum s) => s == Stratum.Soil ? soilColor : s == Stratum.Clay ? clayColor : rockColor;
    }
}
