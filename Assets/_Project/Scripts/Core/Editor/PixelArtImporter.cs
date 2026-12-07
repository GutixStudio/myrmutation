using UnityEditor;
using UnityEngine;

namespace Myrmutation.Core.EditorTools
{
    /// <summary>
    /// Importa el arte como pixel art (A13): Point, sin compresión, sin mipmaps, PPU 64 y, para las piezas del túnel
    /// (ms_* o carpeta Tiles), malla Full Rect. En Art/Pixel/Ant/, pivote abajo en el centro de la hormiga (AntPivot).
    /// Solo actúa en imágenes nuevas de Art/ (sin ajustes previos) y siempre en Art/Pixel/: el arte antiguo no cambia ni
    /// al reconstruir Library. Para convertir arte antiguo a propósito: Myrmutation → Pixel art → Reimportar selección.
    /// </summary>
    public class PixelArtImporter : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/_Project/Art/";
        private const string PixelFolder = "Assets/_Project/Art/Pixel/";
        private static bool forced;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            bool fresh = forced || assetImporter.importSettingsMissing;
            if (!fresh && !assetPath.StartsWith(PixelFolder)) return;
            var importer = (TextureImporter)assetImporter;
            // Unity 6 (proyecto 2D) importa en Multiple con corte automático, que recorta las piezas. Solo en imágenes
            // nuevas o a propósito: así no se deshace una hoja de sprites cortada a mano en Art/Pixel/.
            if (fresh) importer.spriteImportMode = SpriteImportMode.Single;
            Apply(importer);
        }

        private static void Apply(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = PixelArt.PPU;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            string path = importer.assetPath;
            if (System.IO.Path.GetFileName(path).StartsWith("ms_") || path.Contains("/Tiles/"))
                settings.spriteMeshType = SpriteMeshType.FullRect;
            // En cada importación (no solo las nuevas): al sustituir un PNG por uno más ancho el .meta se conserva.
            if (path.StartsWith(AntFolder))
            {
                importer.GetSourceTextureWidthAndHeight(out int width, out _);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = AntPivot(width);
            }
            importer.SetTextureSettings(settings);
        }

        private const string AntFolder = "Assets/_Project/Art/Pixel/Ant/";

        /// <summary>Centro horizontal de la hormiga, en px desde el borde izquierdo del lienzo.</summary>
        public const int AntCenterPx = 16;

        /// <summary>
        /// Pivote de las capas de la hormiga: abajo (los pies) y a AntCenterPx del borde izquierdo. Con 32 px de ancho es
        /// (0,5; 0); si el lienzo crece con margen a la derecha, la hormiga no se mueve ni salta al voltear.
        /// </summary>
        public static Vector2 AntPivot(int width) => new Vector2(AntCenterPx / (float)width, 0f);

        [MenuItem("Myrmutation/Pixel art/Reimportar selección como pixel art")]
        private static void ReimportSelection() =>
            Reimport(System.Array.ConvertAll(Selection.assetGUIDs, AssetDatabase.GUIDToAssetPath));

        /// <summary>
        /// Para batchmode: Unity.exe -batchmode -quit -executeMethod Myrmutation.Core.EditorTools.PixelArtImporter.ReimportFromCommandLine
        /// -pixelArtPaths "Assets/A;Assets/B" (carpetas o archivos separados por ';').
        /// </summary>
        public static void ReimportFromCommandLine()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-pixelArtPaths");
            if (i < 0 || i + 1 >= args.Length) { Debug.LogError("[PixelArt] Falta -pixelArtPaths \"ruta1;ruta2\""); return; }
            Reimport(args[i + 1].Split(';'));
        }

        // Reimporta con los ajustes de pixel art (también Single) aunque la imagen ya tuviera ajustes.
        private static void Reimport(string[] paths)
        {
            forced = true;
            try
            {
                foreach (var path in paths)
                {
                    if (AssetDatabase.IsValidFolder(path))
                        foreach (var t in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(t), ImportAssetOptions.ForceUpdate);
                    else
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
            finally { forced = false; }
        }
    }
}
