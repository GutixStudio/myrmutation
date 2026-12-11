using System;
using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// Adónde apunta la flecha del tutorial: un rectángulo en píxeles de pantalla (origen abajo a la izquierda).
    /// Default = no apunta a nada.
    /// </summary>
    public readonly struct TutorialTarget
    {
        public readonly bool Valid;
        public readonly Rect ScreenRect;

        private TutorialTarget(Rect rect) { Valid = true; ScreenRect = rect; }

        public static TutorialTarget FromRect(Rect rect) => new TutorialTarget(rect);
    }

    /// <summary>
    /// Un paso corto dentro de un capítulo: un texto de la doctora y lo que hay que hacer. Done se mira cada frame: cuando es
    /// cierto, pasa al siguiente (nunca hay un botón "Siguiente"). Si Done ya es cierto al llegar, el paso ni se enseña.
    /// </summary>
    public sealed class TutorialStage
    {
        public readonly string Key;
        public readonly Func<bool> Done;
        public readonly Func<TutorialTarget> Target;   // null = sin flecha
        public readonly Func<bool> Abort;              // null = nunca; si es cierto, el capítulo vuelve a su primer paso pendiente

        public TutorialStage(string key, Func<bool> done, Func<TutorialTarget> target = null, Func<bool> abort = null)
        {
            Key = key;
            Done = done;
            Target = target;
            Abort = abort;
        }
    }

    /// <summary>
    /// Uno de los seis pasos de la tarjeta (túnel, sala, casta, expedición, Festín, invierno). Se enseña cuando está Listo
    /// (Ready), en el orden de la lista; si el jugador ya lo ha hecho por su cuenta (Satisfied) se da por hecho sin enseñarlo.
    /// </summary>
    public sealed class TutorialChapter
    {
        public readonly string Id;
        public readonly string DoneKey;        // lo que dice la doctora al terminarlo (null = nada)
        public readonly Func<bool> Ready;      // null = siempre
        public readonly Func<bool> Satisfied;  // null = nunca
        public readonly bool DropIfNotReady;   // si deja de estar Listo a medias, se abandona sin darlo por hecho
        public readonly List<TutorialStage> Stages = new List<TutorialStage>();

        public TutorialChapter(string id, string doneKey = null, Func<bool> ready = null, Func<bool> satisfied = null, bool dropIfNotReady = false)
        {
            Id = id;
            DoneKey = doneKey;
            Ready = ready;
            Satisfied = satisfied;
            DropIfNotReady = dropIfNotReady;
        }

        public TutorialChapter Add(TutorialStage stage)
        {
            Stages.Add(stage);
            return this;
        }

        public bool IsReady() => Ready == null || Ready();
        public bool IsSatisfied() => Satisfied != null && Satisfied();
    }

    /// <summary>Qué capítulo toca ahora. Lógica pura (se prueba sin escena).</summary>
    public static class TutorialFlow
    {
        /// <summary>
        /// El primer capítulo, por orden, que no esté hecho y esté Listo. Los que el jugador ya ha cumplido por su cuenta se
        /// dan por hechos (markDone) y se pasan de largo. Devuelve null si ahora no toca ninguno.
        /// </summary>
        public static TutorialChapter PickNext(IReadOnlyList<TutorialChapter> chapters, Func<string, bool> isDone, Action<TutorialChapter> markDone)
        {
            if (chapters == null) return null;
            for (int i = 0; i < chapters.Count; i++)
            {
                var ch = chapters[i];
                if (ch == null || isDone(ch.Id)) continue;
                if (ch.IsSatisfied())
                {
                    markDone?.Invoke(ch);
                    continue;
                }
                if (ch.IsReady()) return ch;
            }
            return null;
        }

        /// <summary>
        /// Primer paso, desde 'from', cuyo Done aún no se cumple. Devuelve el número de pasos si ya están todos cumplidos.
        /// </summary>
        public static int FirstPending(IReadOnlyList<TutorialStage> stages, int from)
        {
            if (stages == null) return 0;
            for (int i = Mathf.Max(0, from); i < stages.Count; i++)
                if (stages[i].Done == null || !stages[i].Done()) return i;
            return stages.Count;
        }
    }
}
