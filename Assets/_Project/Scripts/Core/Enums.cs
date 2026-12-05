namespace Myrmutation.Core
{
    public enum GameState { Playing, Paused, Victory, GameOver }
    public enum Season { Spring, Summer, Autumn, Winter }
    public enum ResourceType { Food, Leaves, Fungus, Biomass }
    public enum CasteType { Minor, Media, Major }
    public enum RoomType { Royal, Nursery, Storage, FungusGarden, Feast }
    public enum BodySlot { None, Head, Antennae, Thorax, Abdomen, Legs, Mandible }
    public enum StatType { Strength, Speed, HungerRate, EnergyRate, CarryCapacity, WorkRate, MaxHealth, DamageTakenMult, FirstHitMult } // nuevos SIEMPRE al final (los genes guardan el número)
    public enum CombatSide { Colony, Invader }
    public enum DeathCause { Starvation, Eaten, Combat, Infection, Other }
}
