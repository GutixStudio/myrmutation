using System;
using Myrmutation.Core;

namespace Myrmutation.Genetics
{
    /// <summary>Preguntas sobre los genes de las hormigas por su behaviorTag (C12).</summary>
    public static class GeneQuery
    {
        /// <summary>behaviorTag del gen Antenas-radar.</summary>
        public const string RadarTag = "Radar";

        /// <summary>¿Esta hormiga tiene algún gen con este behaviorTag? (sin distinguir mayúsculas)</summary>
        public static bool HasTag(Ant ant, string tag)
        {
            if (ant == null || ant.Genes == null || string.IsNullOrEmpty(tag)) return false;
            foreach (var g in ant.Genes)
                if (g != null && string.Equals(g.behaviorTag, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>¿Hay alguna hormiga viva en el nido con este behaviorTag? (las de expedición no cuentan)</summary>
        public static bool ColonyHasTag(string tag)
        {
            foreach (var a in Ant.All)
                if (a != null && a.IsAlive && HasTag(a, tag)) return true;
            return false;
        }
    }
}
