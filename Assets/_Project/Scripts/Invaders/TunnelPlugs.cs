using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Combat;
using Myrmutation.Core;
using Myrmutation.Genetics;
using Myrmutation.Localization;
using UnityEngine;

namespace Myrmutation.Invaders
{
    /// <summary>
    /// A17 · Gen Cabeza-tapón (presa: Colobopsis, que tapa la entrada del nido con la cabeza).
    ///
    /// Durante una invasión (InvaderEvent.InProgress, aviso incluido) la portadora va a la casilla de túnel más
    /// estrecha entre la entrada y la Despensa (GridNavigator.TryFindChoke) y se queda allí: estado Taponando
    /// (AntBrain, objetivo Plug). Mientras aguanta, el corte del túnel está cerrado SOLO para los invasores
    /// (GridNavigator.SetInvaderBlocked): las hormigas pasan como siempre.
    /// Los invasores sin otro camino van hasta el tapón y forcejean con ella (Spider + Brawl). Si muere, se va o acaba la
    /// invasión, el túnel se abre.
    ///
    /// Uso desde el cerebro: TryClaim (reserva el estrechamiento y da dónde ponerse) → Hold al llegar → Release al dejarlo.
    /// Estático: no hace falta nada en la escena.
    /// </summary>
    public static class TunnelPlugs
    {
        /// <summary>behaviorTag del gen Cabeza-tapón.</summary>
        public const string GeneTag = "CabezaTapon";

        /// <summary>Casillas mínimas entre dos tapones: con varias portadoras, cada una va a un estrechamiento distinto.</summary>
        public static int Spacing = 4;

        private class Plug
        {
            public Ant Ant;
            public ICombatant Combatant;
            public GridNavigator Nav;
            public Vector2Int Cell;
            public readonly List<Vector2Int> Section = new List<Vector2Int>();
            public bool Holding;
        }

        private static readonly List<Plug> plugs = new List<Plug>();
        private static readonly List<Vector2Int> taken = new List<Vector2Int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => plugs.Clear();

        /// <summary>La hormiga tiene el gen Cabeza-tapón.</summary>
        public static bool HasGene(Ant ant) => GeneQuery.HasTag(ant, GeneTag);

        /// <summary>Hay una invasión en marcha (también durante el aviso, para que le dé tiempo a llegar).</summary>
        public static bool InvasionActive => InvaderEvent.Instance != null && InvaderEvent.Instance.InProgress;

        /// <summary>Tapones puestos ahora mismo.</summary>
        public static int HoldingCount
        {
            get
            {
                int n = 0;
                foreach (var p in plugs) if (p.Holding) n++;
                return n;
            }
        }

        /// <summary>
        /// Reserva un estrechamiento para 'ant' (o devuelve el que ya tenía): 'spot' es dónde tiene que ponerse.
        /// False si no hay entrada, Despensa construida, navegador de rejilla o ningún túnel entre ellas.
        /// </summary>
        public static bool TryClaim(Ant ant, out Vector3 spot)
        {
            spot = default;
            if (ant == null || !ant.IsAlive) return false;
            Prune();

            var p = Find(ant);
            if (p == null)
            {
                var nav = Navigation.Current as GridNavigator;
                var entrance = NestEntrance.Instance;
                var storage = Room.FindBuilt(RoomType.Storage);
                if (nav == null || entrance == null || storage == null) return false;

                taken.Clear();
                foreach (var o in plugs) taken.Add(o.Cell);
                p = new Plug { Ant = ant, Nav = nav, Combatant = ant.GetComponent<AntCombatant>() };
                if (!nav.TryFindChoke(entrance.Position, storage.WorkPosition, taken, Spacing, out p.Cell, p.Section)) return false;
                plugs.Add(p);
            }

            spot = p.Nav.GroundPoint(p.Cell);
            spot.z = ant.transform.position.z;
            return true;
        }

        /// <summary>Ha llegado a su sitio: cierra el túnel a los invasores.</summary>
        public static void Hold(Ant ant)
        {
            var p = Find(ant);
            if (p == null || p.Holding || p.Nav == null) return;
            p.Holding = true;
            foreach (var c in p.Section) p.Nav.SetInvaderBlocked(c, true);
            Log(LogCategory.Aviso, Loc.T("log.plug.hold", ant.Name), ant.transform);
        }

        /// <summary>Deja el tapón (cambia de objetivo, se suspende o muere): el túnel se abre. Llamarla de más es seguro.</summary>
        public static void Release(Ant ant)
        {
            var p = Find(ant);
            if (p != null) Remove(p);
        }

        /// <summary>Está taponando (en su sitio, con el túnel cerrado).</summary>
        public static bool IsHolding(Ant ant)
        {
            var p = Find(ant);
            return p != null && p.Holding;
        }

        /// <summary>
        /// Una portadora taponando que esté al alcance del forcejeo (Brawl.Reach) de 'position', o null.
        /// La usan los invasores que se han quedado sin camino para pelear con ella.
        /// </summary>
        public static ICombatant HolderInReach(Vector3 position)
        {
            ICombatant best = null;
            float bestSq = Brawl.Reach * Brawl.Reach;
            foreach (var p in plugs)
            {
                if (!p.Holding || !Brawl.IsAlive(p.Combatant)) continue;
                float d = ((Vector2)(p.Combatant.transform.position - position)).sqrMagnitude;
                if (d <= bestSq) { bestSq = d; best = p.Combatant; }
            }
            return best;
        }

        // ================= INTERNOS =================

        private static Plug Find(Ant ant)
        {
            if (ant == null) return null;
            foreach (var p in plugs) if (p.Ant == ant) return p;
            return null;
        }

        // Quita los tapones de hormigas muertas o destruidas.
        private static void Prune()
        {
            for (int i = plugs.Count - 1; i >= 0; i--)
                if (plugs[i].Ant == null || !plugs[i].Ant.IsAlive) Remove(plugs[i]);
        }

        private static void Remove(Plug p)
        {
            plugs.Remove(p);
            if (!p.Holding) return;
            p.Holding = false;
            if (p.Nav != null)
                foreach (var c in p.Section) p.Nav.SetInvaderBlocked(c, false);

            // Ha caído defendiendo el túnel (no al acabar la invasión ni al cerrar la escena).
            if (p.Ant != null && !p.Ant.IsAlive && InvasionActive)
                Log(LogCategory.Aviso, Loc.T("log.plug.fell", p.Ant.Name), null);
        }

        private static void Log(LogCategory c, string text, Transform focus) =>
            EventBus.Publish(new LogMessage(c, text, focus));
    }
}
