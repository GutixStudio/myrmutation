using System;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// D15 · Tope de la Glándula ácida: una hormiga con el gen por cada 15 de la colonia (sin contar a la reina), y la
    /// siguiente al pasar de cada múltiplo: 1 hasta 15 hormigas, 2 de 16 a 30, 3 de 31 a 45... (siempre al menos 1).
    /// Sin tope, el ácido (que sola mata a una araña lejos del forcejeo) lo tendrían todas con la herencia de la reina.
    /// AntGenome.AddGene lo consulta: si no cabe otra, el gen no entra (ni por el Festín ni por herencia al nacer).
    /// Las que ya lo tienen lo conservan aunque la colonia se encoja.
    /// </summary>
    public static class AcidQuota
    {
        /// <summary>Hormigas de la colonia (sin reina) por cada hormiga ácida permitida.</summary>
        public const int AntsPerAcid = 15;

        /// <summary>Cuántas hormigas ácidas caben con 'ants' hormigas (sin contar a la reina). Mínimo 1.</summary>
        public static int Allowed(int ants) => Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(0, ants) / (float)AntsPerAcid));

        /// <summary>¿Es el gen de la Glándula ácida?</summary>
        public static bool IsAcid(GeneData gene) =>
            gene != null && string.Equals(gene.behaviorTag, AcidGland.Tag, StringComparison.OrdinalIgnoreCase);

        /// <summary>Hormigas vivas de la colonia sin contar a la reina.</summary>
        public static int Workers()
        {
            int n = 0;
            foreach (var a in Ant.All)
                if (a != null && a.IsAlive && !a.IsQueen) n++;
            return n;
        }

        /// <summary>Hormigas vivas (sin reina) con la Glándula ácida.</summary>
        public static int AcidCount()
        {
            int n = 0;
            foreach (var a in Ant.All)
                if (a != null && a.IsAlive && !a.IsQueen && HasAcid(a)) n++;
            return n;
        }

        /// <summary>
        /// ¿Puede 'ant' recibir la Glándula ácida? La reina no cuenta y no está limitada. Para el resto: las que ya la
        /// tienen (sin contar a 'ant') tienen que ser menos que las permitidas con las hormigas de la colonia (incluida 'ant').
        /// </summary>
        public static bool CanGive(Ant ant)
        {
            if (ant == null || ant.IsQueen) return true;
            int workers = 0, acid = 0;
            bool counted = false;
            foreach (var a in Ant.All)
            {
                if (a == null || !a.IsAlive || a.IsQueen) continue;
                workers++;
                if (a == ant) counted = true;
                else if (HasAcid(a)) acid++;
            }
            if (!counted) workers++;   // todavía no está en la lista (recién nacida): cuenta igual
            return acid < Allowed(workers);
        }

        private static bool HasAcid(Ant ant)
        {
            foreach (var g in ant.Genes)
                if (IsAcid(g)) return true;
            return false;
        }
    }
}
