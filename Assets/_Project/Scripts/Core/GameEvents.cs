using Myrmutation.Core.Data;
using UnityEngine;

namespace Myrmutation.Core
{
    // Eventos del juego. Se pueden AÑADIR eventos nuevos al final (avisando en Teams).
    // No cambiar los existentes sin acuerdo del equipo.

    public struct GameStateChanged { public GameState State; public GameStateChanged(GameState s) { State = s; } }
    public struct DayPassed { public int Day; public DayPassed(int d) { Day = d; } }
    public struct SeasonChanged { public Season Season; public int SeasonIndex; public SeasonChanged(Season s, int i) { Season = s; SeasonIndex = i; } }
    public struct ResourceChanged { public ResourceType Type; public int Amount; public ResourceChanged(ResourceType t, int a) { Type = t; Amount = a; } }
    public struct RoomBuilt { public Room Room; public RoomBuilt(Room r) { Room = r; } }
    public struct AntSpawned { public Ant Ant; public AntSpawned(Ant a) { Ant = a; } }
    public struct AntDied { public Ant Ant; public DeathCause Cause; public AntDied(Ant a, DeathCause c) { Ant = a; Cause = c; } }
    public struct AntSelected { public Ant Ant; public AntSelected(Ant a) { Ant = a; } }
    public struct AntMutated { public Ant Ant; public GeneData Gene; public AntMutated(Ant a, GeneData g) { Ant = a; Gene = g; } }
    public struct GeneInherited { public CasteType Caste; public GeneData Gene; public GeneInherited(CasteType c, GeneData g) { Caste = c; Gene = g; } }
    public struct CellDug { public Vector2Int Cell; public CellDug(Vector2Int c) { Cell = c; } }
    public struct BuildPlanned { public RoomData Room; public Vector2Int Origin; public BuildPlanned(RoomData r, Vector2Int o) { Room = r; Origin = o; } }   // Room = null para túneles
    public struct RoomDug { public RoomData Room; public Vector2Int Origin; public RoomDug(RoomData r, Vector2Int o) { Room = r; Origin = o; } }   // huella excavada entera; A10 pone el prefab

    // ---------- E11 · Registro de eventos (EventLog) ----------
    // Cualquier sistema puede contar algo al jugador: EventBus.Publish(new LogMessage(LogCategory.Mutacion, "Texto", hormiga.transform));
    // Focus es opcional: si se indica, tocar el mensaje centra la cámara en ese objeto.
    public enum LogCategory { Info, Nacimiento, Muerte, Construccion, Mutacion, Expedicion, Aviso, Estacion }
    public struct LogMessage { public LogCategory Category; public string Text; public Transform Focus; public LogMessage(LogCategory c, string t, Transform f = null) { Category = c; Text = t; Focus = f; } }

    // ---------- E23 · Localización ----------
    // Cambió el idioma (lo publica Loc.SetLanguage). Code = "es" | "en". Quien pinte textos a mano: escuchar y volver a pedir Loc.T.
    public struct LanguageChanged { public string Code; public LanguageChanged(string c) { Code = c; } }
}
