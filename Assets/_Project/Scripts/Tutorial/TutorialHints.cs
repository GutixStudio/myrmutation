using System;
using System.Collections.Generic;

namespace Myrmutation.Onboarding
{
    /// <summary>Un consejo suelto: sale una sola vez en la vida, la primera vez que pasa algo (comida baja, primera larva…).</summary>
    public sealed class TutorialHint
    {
        public readonly string Id;
        public readonly string Key;
        public readonly int Priority;          // mayor = antes
        public readonly Func<bool> StillValid; // null = siempre; se mira justo antes de enseñarlo (puede haber dejado de ser cierto)

        public TutorialHint(string id, string key, int priority, Func<bool> stillValid = null)
        {
            Id = id;
            Key = key;
            Priority = priority;
            StillValid = stillValid;
        }

        public bool IsValid() => StillValid == null || StillValid();

        // Ids (se guardan en TutorialProgress.hints: no cambiarlos).
        public const string FoodLow = "foodLow";
        public const string Larva = "larva";
        public const string Prey = "prey";
        public const string Autumn = "autumn";
        public const string Winter = "winter";
        public const string Death = "death";
        public const string Mutation = "mutation";
    }

    /// <summary>
    /// Cola de consejos sueltos: no mete uno ya visto ni uno repetido, y los saca por prioridad. Lógica pura (se prueba sin escena).
    /// </summary>
    public sealed class TutorialHintQueue
    {
        private readonly List<TutorialHint> pending = new List<TutorialHint>();
        private readonly HashSet<string> queuedEver = new HashSet<string>();

        public int Count => pending.Count;

        /// <summary>Lo mete en la cola. False si ya se vio en alguna partida o ya se metió en esta.</summary>
        public bool Enqueue(TutorialHint hint, TutorialProgress progress)
        {
            if (hint == null || string.IsNullOrEmpty(hint.Id)) return false;
            if (progress != null && progress.IsHintSeen(hint.Id)) return false;
            if (!queuedEver.Add(hint.Id)) return false;
            pending.Add(hint);
            return true;
        }

        /// <summary>El consejo más prioritario que siga siendo válido (los que ya no lo son se tiran). Null si no hay.</summary>
        public TutorialHint Dequeue()
        {
            while (pending.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < pending.Count; i++)
                    if (pending[i].Priority > pending[best].Priority) best = i;
                var hint = pending[best];
                pending.RemoveAt(best);
                if (hint.IsValid()) return hint;
            }
            return null;
        }

        public void Clear()
        {
            pending.Clear();
            queuedEver.Clear();
        }
    }
}
