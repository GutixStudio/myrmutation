using System;
using Myrmutation.Core;

namespace Myrmutation.Genetics
{
    /// <summary>Preguntas sobre los genes de las hormigas por su behaviorTag (C12).</summary>
    public static class GeneQuery
    {
        /// <summary>behaviorTag del gen Antenas-radar.</summary>
        public const string RadarTag = "Radar";

        /// <summary>behaviorTag del gen Hibernante (C13): pesa la mitad en invierno y va más lenta el resto del año.</summary>
        public const string HibernatorTag = "Hibernante";

        /// <summary>behaviorTag del gen Legionaria (C13): carga más en expedición y vuelve con hambre.</summary>
        public const string LegionaryTag = "Legionaria";

        /// <summary>behaviorTag de la tara Mandíbula torcida (C13): menos carga, con un mínimo de 1.</summary>
        public const string CrookedJawTag = "MandibulaTorcida";

        /// <summary>behaviorTag de la tara Estéril (C13): la reina no hereda sus genes.</summary>
        public const string SterileTag = "Esteril";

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
