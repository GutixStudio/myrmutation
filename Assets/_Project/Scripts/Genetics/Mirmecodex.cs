using System;
using System.Collections.Generic;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using UnityEngine;

namespace Myrmutation.Genetics
{
    /// <summary>
    /// Mirmecodex persistente (C11): lo descubierto en una partida queda para las siguientes.
    ///
    /// Guarda dos listas en PlayerPrefs (en WebGL, Unity las lleva a IndexedDB):
    ///  · las ESPECIES de presa devoradas (por Prey.displayName, normalizado), y
    ///  · los GENES y TARAS descubiertos (por GeneData.id).
    ///
    /// Es una clase estática: no hay que colocar nada en ninguna escena. Sola:
    ///  · registra todo gen o tara que consigue una hormiga (escucha AntMutated desde el arranque);
    ///  · la rellena SpeciesRegistry al descubrir una especie (que además revela su gen).
    /// Se guarda al instante en cada descubrimiento: en WebGL no se puede confiar en guardar al salir.
    /// </summary>
    public static class Mirmecodex
    {
        public const string PrefsKey = "myrmutation.mirmecodex.v1";

        [Serializable]
        private class SaveData
        {
            public List<string> species = new List<string>();
            public List<string> genes = new List<string>();
        }

        private static SaveData data;

        /// <summary>Cambió algo (se descubrió algo nuevo o se borró el progreso).</summary>
        public static event Action Changed;

        private static SaveData Data
        {
            get
            {
                if (data != null) return data;
                data = new SaveData();
                try
                {
                    string json = PlayerPrefs.GetString(PrefsKey, "");
                    if (!string.IsNullOrEmpty(json))
                    {
                        var loaded = JsonUtility.FromJson<SaveData>(json);
                        if (loaded != null)
                        {
                            data = loaded;
                            if (data.species == null) data.species = new List<string>();
                            if (data.genes == null) data.genes = new List<string>();
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Mirmecodex] No se pudo leer lo guardado; se empieza de cero. {e.Message}");
                    data = new SaveData();
                }
                return data;
            }
        }

        // ================= CONSULTA =================

        /// <summary>Claves (normalizadas) de las especies devoradas. Las usa SpeciesRegistry al empezar la partida.</summary>
        public static IReadOnlyList<string> SpeciesKeys => Data.species;

        public static int SpeciesCount => Data.species.Count;
        public static int GeneCount => Data.genes.Count;

        public static bool IsSpeciesDiscovered(string displayName)
        {
            string key = SpeciesKey(displayName);
            return key.Length > 0 && Data.species.Contains(key);
        }

        public static bool IsGeneDiscovered(GeneData gene)
        {
            string key = GeneKey(gene);
            return key.Length > 0 && Data.genes.Contains(key);
        }

        // ================= DESCUBRIR =================

        /// <summary>Marca una especie como devorada. Devuelve true si era nueva.</summary>
        public static bool DiscoverSpecies(string displayName)
        {
            string key = SpeciesKey(displayName);
            if (key.Length == 0 || Data.species.Contains(key)) return false;
            Data.species.Add(key);
            Save();
            return true;
        }

        /// <summary>Marca un gen o tara como descubierto. Devuelve true si era nuevo.</summary>
        public static bool DiscoverGene(GeneData gene)
        {
            string key = GeneKey(gene);
            if (key.Length == 0 || Data.genes.Contains(key)) return false;
            Data.genes.Add(key);
            Save();
            return true;
        }

        /// <summary>Borra todo el progreso guardado.</summary>
        public static void Clear()
        {
            data = new SaveData();
            try
            {
                PlayerPrefs.DeleteKey(PrefsKey);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Mirmecodex] No se pudo borrar lo guardado: {e.Message}");
            }
            Changed?.Invoke();
        }

        // ================= CLAVES =================

        /// <summary>Clave estable de una especie (Prey no tiene id): el nombre sin espacios sobrantes y en minúsculas.</summary>
        public static string SpeciesKey(string displayName) =>
            string.IsNullOrEmpty(displayName) ? "" : displayName.Trim().ToLowerInvariant();

        /// <summary>Clave estable de un gen: su id (o el nombre del asset si no tiene).</summary>
        public static string GeneKey(GeneData gene) =>
            gene == null ? "" : (string.IsNullOrEmpty(gene.id) ? gene.name : gene.id);

        // ================= INTERNOS =================

        private static void Save()
        {
            try
            {
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Data));
                PlayerPrefs.Save();   // en WebGL esto lleva los datos a IndexedDB
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Mirmecodex] No se pudo guardar: {e.Message}");
            }
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Con "Enter Play Mode Options" sin recargar el dominio, las estáticas sobrevivirían entre ejecuciones.
            data = null;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            EventBus.Unsubscribe<AntMutated>(OnAntMutated);   // por si ya estaba suscrito
            EventBus.Subscribe<AntMutated>(OnAntMutated);
        }

        /// <summary>Todo gen o tara que consigue una hormiga queda descubierto (las taras no vienen de ninguna presa).</summary>
        private static void OnAntMutated(AntMutated e)
        {
            if (e.Gene != null) DiscoverGene(e.Gene);
        }
    }
}
