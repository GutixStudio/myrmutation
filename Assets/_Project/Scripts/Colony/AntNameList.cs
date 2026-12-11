using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Colony
{
    /// <summary>
    /// Lista de nombres de hormiga, editable sin tocar código.
    /// La de la partida es Assets/_Project/Resources/AntNames.asset: la Guardería la carga sola si no tiene otra puesta.
    /// Los nombres repetidos o vacíos se ignoran.
    /// </summary>
    [CreateAssetMenu(menuName = "Myrmutation/Nombres de hormiga", fileName = "AntNames")]
    public class AntNameList : ScriptableObject
    {
        /// <summary>Ruta dentro de Resources de la lista por defecto.</summary>
        public const string ResourcePath = "AntNames";

        [Tooltip("Nombres posibles. Un nombre usado no se repite en la partida: agotados, salen con número romano (Pizca II).")]
        [SerializeField] private List<string> names = new List<string>();

        public IList<string> Names => names;

        private static AntNameList cachedDefault;

        /// <summary>La lista de Resources/AntNames (null si no existe).</summary>
        public static AntNameList Default
        {
            get
            {
                if (cachedDefault == null) cachedDefault = Resources.Load<AntNameList>(ResourcePath);
                return cachedDefault;
            }
        }

        /// <summary>Un nombre no usado aún en la partida (y lo apunta como usado).</summary>
        public string NextFree() => AntNames.Next(names);
    }
}
