using System;
using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Todos los textos del tutorial, con clave. Nada del tutorial lleva texto escrito en el código: todo sale de aquí.
    ///
    /// E23 (tabla de localización): cuando exista, basta con enganchar su búsqueda a 'Resolver' (una sola línea, p. ej. en su
    /// arranque: TutorialTexts.Resolver = clave => MiTabla.Get(clave)); si devuelve vacío para una clave, se usa el español de
    /// aquí. Las claves tienen la forma "tutorial.capitulo.paso" y están todas en la clase Keys.
    ///
    /// Los textos van en español con etiquetas de TextMeshPro (&lt;b&gt;negrita&lt;/b&gt;). Máximo MaxVisibleLength letras
    /// (cabe en el globo de la doctora; TutorialTests lo comprueba).
    /// </summary>
    public static class TutorialTexts
    {
        /// <summary>Letras visibles máximas de un texto (sin contar etiquetas).</summary>
        public const int MaxVisibleLength = 170;

        public static class Keys
        {
            // Capítulo 1 · excavar un túnel
            public const string RoomsRoyal = "tutorial.rooms.royal";
            public const string RoomsNursery = "tutorial.rooms.nursery";
            public const string RoomsStorage = "tutorial.rooms.storage";
            public const string RoomsDone = "tutorial.rooms.done";

            public const string DigOpen = "tutorial.dig.open";
            public const string DigPaint = "tutorial.dig.paint";
            public const string DigReach = "tutorial.dig.reach";
            public const string DigConfirm = "tutorial.dig.confirm";
            public const string DigDone = "tutorial.dig.done";
            // Capítulo 2 · colocar una sala
            public const string RoomOpen = "tutorial.room.open";
            public const string RoomPick = "tutorial.room.pick";
            public const string RoomPlace = "tutorial.room.place";
            public const string RoomConfirm = "tutorial.room.confirm";
            public const string RoomDone = "tutorial.room.done";
            // Capítulo 3 · elegir casta
            public const string CasteTab = "tutorial.caste.tab";
            public const string CastePick = "tutorial.caste.pick";
            public const string CasteDone = "tutorial.caste.done";
            // Capítulo 4 · mandar una expedición
            public const string ExpTab = "tutorial.exp.tab";
            public const string ExpSend = "tutorial.exp.send";
            public const string ExpDone = "tutorial.exp.done";
            // Capítulo 5 · el Festín
            public const string FeastRoom = "tutorial.feast.room";
            public const string FeastMenu = "tutorial.feast.menu";
            public const string FeastDone = "tutorial.feast.done";
            // Capítulo 6 · el invierno
            public const string WinterLook = "tutorial.winter.look";
            public const string WinterEnd = "tutorial.winter.end";

            // Botones del globo y del menú
            public const string SkipStep = "tutorial.ui.skipStep";
            public const string SkipAll = "tutorial.ui.skipAll";
            public const string MenuReplay = "tutorial.menu.replay";

            // Consejos sueltos (partidas posteriores)
            public const string HintFoodLow = "tutorial.hint.foodLow";
            public const string HintLarva = "tutorial.hint.larva";
            public const string HintPrey = "tutorial.hint.prey";
            public const string HintAutumn = "tutorial.hint.autumn";
            public const string HintWinter = "tutorial.hint.winter";
            public const string HintDeath = "tutorial.hint.death";
            public const string HintMutation = "tutorial.hint.mutation";
        }

        /// <summary>Gancho para la tabla de localización (E23). Debe devolver null o "" si no tiene la clave.</summary>
        public static Func<string, string> Resolver;

        private static readonly Dictionary<string, string> Es = new Dictionary<string, string>
        {
            // ---- 0 · Las salas ----
            { Keys.RoomsRoyal, "¡Saludos, mente de la colonia! Soy la Dra. Coleóptera. Toca la <b>Sala Real</b>: aquí la reina pone huevos y devora a las mutantes." },
            { Keys.RoomsNursery, "Ahora la <b>Guardería</b>: los huevos se hacen larvas y pupas, y tú eliges qué casta nacerá: Menor, Media o Mayor." },
            { Keys.RoomsStorage, "Y la <b>Despensa</b>: la reserva de comida de la colonia. Si se vacía, tus obreras pasan hambre." },
            { Keys.RoomsDone, "Faltan dos que construirás tú: la <b>Sala de Hongos</b> (hojas en hongo, hongo en comida) y la <b>Cámara del Festín</b>, donde se muta. Empecemos por esta." },
            // ---- Túnel (2.º, tras colocar la sala) ----
            { Keys.DigOpen, "Pulsa <b>Construir</b> otra vez: hay que conectar la sala nueva con el nido." },
            { Keys.DigPaint, "Dibuja con el dedo (o el ratón) un túnel desde el nido hasta la entrada de la sala, que está a sus lados. Las obreras picarán lo que marques." },
            { Keys.DigReach, "Todavía no llega. El túnel tiene que unir el nido con la entrada de la sala: el hueco que hay a uno de sus lados." },
            { Keys.DigConfirm, "¡Buen trazo! Pulsa <b>Aceptar</b> y las obreras se pondrán a picar." },
            { Keys.DigDone, "¡Excelente! Ya hay obreras picando. Si algo sale mal, la culpa es del terreno. Nunca mía." },
            // ---- Sala (1.ª) ----
            { Keys.RoomOpen, "Pulsa <b>Construir</b> para colocar la Cámara del Festín." },
            { Keys.RoomPick, "Toca <b>Salas</b> y elige la <b>Cámara del Festín</b>: ahí es donde la ciencia se pone interesante." },
            { Keys.RoomPlace, "Colócala en tierra firme, algo apartada del nido y de los túneles (en táctil, confirma con √). Si no cabe, la barra de abajo te dice por qué." },
            { Keys.RoomConfirm, "Pulsa <b>Aceptar</b> para dejarla en los planos." },
            { Keys.RoomDone, "¡Sala en los planos! Pero está aislada: las obreras no llegan. Hace falta un túnel que la conecte con el nido." },
            // ---- 3 · Casta ----
            { Keys.CasteTab, "¡Una larva con hambre! Abre la pestaña <b>Guardería</b> (la que avisa con un !)." },
            { Keys.CastePick, "Elige su casta: <b>Menor</b>, <b>Media</b> o <b>Mayor</b>. Las grandes aguantan y cargan más, pero cuestan más comida." },
            { Keys.CasteDone, "Una obrera más para la causa. (La causa soy yo.)" },
            // ---- 4 · Expedición ----
            { Keys.ExpTab, "Para ganar el invierno hace falta comida, y la comida está fuera. Abre la pestaña <b>Expedición</b>." },
            { Keys.ExpSend, "Elige con - y + cuántas salen y pulsa <b>Enviar expedición</b>. Traen hojas y, con suerte, presas." },
            { Keys.ExpDone, "¡Allá van! Mándalas pronto y a menudo: en invierno ya no se puede salir." },
            // ---- 5 · Festín ----
            { Keys.FeastRoom, "Tienes una presa guardada. Toca la <b>Cámara del Festín</b> para probar suerte con sus genes." },
            { Keys.FeastMenu, "Elige la presa, quién se la come y confirma. Puede salir un gen nuevo… o una tara. ¡Ciencia!" },
            { Keys.FeastDone, "¡Glup! Todo queda anotado en mi Mirmecodex. Sin presas también sirve una obrera (<b>Devorar</b> en su panel)… pero no les hace gracia." },
            // ---- 6 · Invierno ----
            { Keys.WinterLook, "Arriba, bajo el día, está la previsión del invierno. Toca <b>Comida</b> para ver cuánto entra y cuánto sale." },
            { Keys.WinterEnd, "Sobrevive al invierno y ganas. Previsión en verde: vas sobrado. En rojo: ¡más expediciones! Yo seguiré anotando." },
            // ---- Botones ----
            { Keys.SkipStep, "Saltar paso" },
            { Keys.SkipAll, "Saltar tutorial" },
            { Keys.MenuReplay, "Repetir tutorial" },
            // ---- Consejos sueltos ----
            { Keys.HintFoodLow, "Queda poca comida. Manda una expedición: una presa se puede comer en el Festín (+8 comida). Y ojo con criar más bocas." },
            { Keys.HintLarva, "Una larva espera comida. Abre la pestaña <b>Guardería</b> y elige su casta: sin tu decisión no crece." },
            { Keys.HintPrey, "¡Una presa! Llévala a la <b>Cámara del Festín</b> y prueba suerte con sus genes." },
            { Keys.HintAutumn, "Llega el otoño: el invierno está a la vuelta de la esquina. Revisa la previsión de comida, arriba." },
            { Keys.HintWinter, "¡Invierno! Ya no hay expediciones y se come más. Aguanta con lo que tengas hasta el final." },
            { Keys.HintDeath, "Una obrera menos. La ciencia exige sacrificios; la colonia, obreras: vigila su hambre y las amenazas." },
            { Keys.HintMutation, "¡Una mutación! Toca la hormiga para ver su gen. Los genes dan ventajas… y las taras, problemas." },
        };

        /// <summary>Todas las claves que tienen texto en español.</summary>
        public static IEnumerable<string> AllKeys => Es.Keys;

        /// <summary>El español de la clave, o null si no existe. Ignora la localización.</summary>
        public static string Spanish(string key) => key != null && Es.TryGetValue(key, out var s) ? s : null;

        /// <summary>El texto de la clave: de la tabla de localización si la hay, si no el español. Sin texto devuelve la propia clave.</summary>
        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (Resolver != null)
            {
                string localized = null;
                try { localized = Resolver(key); }
                catch (Exception e) { Debug.LogWarning($"[Tutorial] La tabla de localización falló con '{key}': {e.Message}"); }
                if (!string.IsNullOrEmpty(localized)) return localized;
            }
            return Es.TryGetValue(key, out var es) ? es : key;
        }

        /// <summary>Letras que se ven de verdad (sin etiquetas de TextMeshPro como &lt;b&gt;).</summary>
        public static int VisibleLength(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = 0;
            bool inTag = false;
            foreach (char c in text)
            {
                if (c == '<') inTag = true;
                else if (c == '>' && inTag) inTag = false;
                else if (!inTag) n++;
            }
            return n;
        }
    }
}
