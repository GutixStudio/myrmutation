using System.Collections.Generic;
using System.Text;
using Myrmutation.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Myrmutation.Colony
{
    /// <summary>
    /// Nombres únicos en toda la partida: un nombre usado no se repite nunca, aunque su hormiga haya muerto.
    /// Next elige al azar entre los nombres de la lista que aún no se han usado. Cuando se han usado todos,
    /// pasa a los de número romano: "Milica II", "Pizca II"… y después "III".
    /// El registro (Used) guarda todos los nombres dados en la partida y los de las hormigas que ya estaban
    /// en la escena. Se vacía al cargar una escena (partida nueva).
    /// </summary>
    public static class AntNames
    {
        public const string Fallback = "Glotona";

        private static readonly System.Random sharedRng = new System.Random();
        private static readonly HashSet<string> used = new HashSet<string>();

        /// <summary>Todos los nombres usados en esta partida (vivas y muertas).</summary>
        public static IReadOnlyCollection<string> Used => used;

        /// <summary>Apunta un nombre como usado (no volverá a salir tal cual).</summary>
        public static void MarkUsed(string name)
        {
            if (!string.IsNullOrWhiteSpace(name)) used.Add(name.Trim());
        }

        /// <summary>Vacía el registro (partida nueva y tests).</summary>
        public static void ResetUsed() => used.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            used.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Partida nueva: registro vacío, salvo los nombres de las hormigas que ya vienen en la escena.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) used.Clear();
            MarkLiving();
        }

        private static void MarkLiving()
        {
            foreach (var a in Ant.All)
                if (a != null && a.IsAlive) MarkUsed(a.Name);
        }

        /// <summary>Nombres de las hormigas vivas ahora mismo (incluye a las que están de expedición).</summary>
        public static HashSet<string> LivingNames()
        {
            var taken = new HashSet<string>();
            foreach (var a in Ant.All)
                if (a != null && a.IsAlive && !string.IsNullOrEmpty(a.Name)) taken.Add(a.Name);
            return taken;
        }

        /// <summary>
        /// Un nombre nunca usado en la partida para una hormiga nueva. Lo apunta como usado.
        /// </summary>
        public static string Next(IList<string> pool)
        {
            MarkLiving();   // por si alguna hormiga de la escena aún no estaba apuntada
            string name = Pick(pool, used);
            MarkUsed(name);
            return name;
        }

        /// <summary>
        /// Un nombre de 'pool' que no esté en 'taken'. Si no queda ninguno, el primer número romano libre
        /// (II, III…) de algún nombre de la lista. 'rng' solo para tests (null = azar normal).
        /// </summary>
        public static string Pick(IList<string> pool, ICollection<string> taken, System.Random rng = null)
        {
            rng = rng ?? sharedRng;
            var clean = Clean(pool);
            if (clean.Count == 0) clean.Add(Fallback);

            var free = new List<string>();
            foreach (var n in clean) if (!taken.Contains(n)) free.Add(n);
            if (free.Count > 0) return free[rng.Next(free.Count)];

            for (int number = 2; ; number++)
            {
                free.Clear();
                foreach (var n in clean)
                {
                    string candidate = $"{n} {ToRoman(number)}";
                    if (!taken.Contains(candidate)) free.Add(candidate);
                }
                if (free.Count > 0) return free[rng.Next(free.Count)];
            }
        }

        /// <summary>Número romano (1 → I, 4 → IV, 14 → XIV). Para n &lt;= 0 devuelve el número tal cual.</summary>
        public static string ToRoman(int n)
        {
            if (n <= 0) return n.ToString();
            int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
            string[] symbols = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
            var sb = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
                while (n >= values[i]) { n -= values[i]; sb.Append(symbols[i]); }
            return sb.ToString();
        }

        private static List<string> Clean(IList<string> pool)
        {
            var result = new List<string>();
            if (pool == null) return result;
            var seen = new HashSet<string>();
            foreach (var raw in pool)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string n = raw.Trim();
                if (seen.Add(n)) result.Add(n);
            }
            return result;
        }
    }
}
