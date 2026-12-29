using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Expedition;
using UnityEngine;

namespace Myrmutation.Genetics
{
    /// <summary>
    /// C13 · Gen Legionaria: las que vuelven de una expedición llegan con más hambre.
    /// No hay que colocarlo en ninguna escena: se apunta solo al arrancar el juego.
    /// (La carga extra es un modificador del propio gen.)
    /// </summary>
    public static class LegionaryHunger
    {
        private const float ExtraHunger = 0.2f;   // +20 %

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            EventBus.Unsubscribe<ExpeditionReturned>(OnReturned);
            EventBus.Subscribe<ExpeditionReturned>(OnReturned);
        }

        private static void OnReturned(ExpeditionReturned e)
        {
            if (e.Ants == null) return;
            foreach (var ant in e.Ants)
            {
                if (ant == null || !ant.IsAlive || !GeneQuery.HasTag(ant, GeneQuery.LegionaryTag)) continue;
                if (ant.TryGetComponent<AntNeeds>(out var needs))
                    needs.SetHungerForTesting(needs.Hunger01 + ExtraHunger);   // único método público que fija el hambre
            }
        }
    }
}