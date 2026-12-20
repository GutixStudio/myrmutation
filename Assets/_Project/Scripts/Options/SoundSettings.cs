using System;
using UnityEngine;

namespace Myrmutation.Options
{
    /// <summary>Lo que se guarda del sonido: dos volúmenes de 0 a 1. Sin PlayerPrefs, para poder probarlo (ToJson / FromJson).</summary>
    [Serializable]
    public class SoundSettingsData
    {
        public const float DefaultVolume = 0.8f;

        public float music = DefaultVolume;
        public float sfx = DefaultVolume;

        public static float Clamp(float v) => float.IsNaN(v) ? DefaultVolume : Mathf.Clamp01(v);

        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>Lee lo guardado. Con texto vacío o roto, o con números imposibles, usa los valores por defecto (nunca lanza).</summary>
        public static SoundSettingsData FromJson(string json)
        {
            SoundSettingsData data = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { data = JsonUtility.FromJson<SoundSettingsData>(json); }
                catch (Exception e) { Debug.LogWarning($"[Opciones] No se pudo leer el volumen guardado; se usan los de por defecto. {e.Message}"); }
            }
            if (data == null) data = new SoundSettingsData();
            data.music = Clamp(data.music);
            data.sfx = Clamp(data.sfx);
            return data;
        }
    }

    /// <summary>
    /// E25 · Volumen de música y de efectos que elige el jugador en Opciones. Se guarda en PlayerPrefs (en WebGL, Unity lo lleva
    /// a IndexedDB), como el idioma y el Mirmecodex.
    ///
    /// PARA EL AUDIO (E24): todo el sonido tiene que pasar por aquí. La música se reproduce con
    /// <c>source.volume = baseVolume * SoundSettings.Music</c> y los efectos con <c>* SoundSettings.Sfx</c>. Si cambia mientras suena
    /// algo, avisa <see cref="Changed"/> (para reajustar el AudioSource de la música). Si se usa un AudioMixer, basta con leer
    /// Music y Sfx en <see cref="Changed"/> y ponerlos en sus parámetros.
    ///
    /// Los cambios se aplican al momento (en memoria); se escriben en disco con <see cref="Save"/> (el panel de Opciones lo llama
    /// al soltar el deslizador y al cerrar, no en cada fotograma: en WebGL guardar es lento).
    /// </summary>
    public static class SoundSettings
    {
        public const string PrefsKey = "myrmutation.sound.v1";

        private static SoundSettingsData data;

        /// <summary>Avisa de que Music o Sfx han cambiado.</summary>
        public static event Action Changed;

        private static SoundSettingsData Data => data ?? (data = Load());

        /// <summary>Volumen de la música, de 0 a 1.</summary>
        public static float Music => Data.music;

        /// <summary>Volumen de los efectos, de 0 a 1.</summary>
        public static float Sfx => Data.sfx;

        public static void SetMusic(float value) => Set(value, Data.sfx);

        public static void SetSfx(float value) => Set(Data.music, value);

        private static void Set(float music, float sfx)
        {
            music = SoundSettingsData.Clamp(music);
            sfx = SoundSettingsData.Clamp(sfx);
            if (Mathf.Approximately(music, Data.music) && Mathf.Approximately(sfx, Data.sfx)) return;
            Data.music = music;
            Data.sfx = sfx;
            Changed?.Invoke();
        }

        /// <summary>Escribe los volúmenes en PlayerPrefs.</summary>
        public static void Save()
        {
            try
            {
                PlayerPrefs.SetString(PrefsKey, Data.ToJson());
                PlayerPrefs.Save();   // en WebGL esto lleva los datos a IndexedDB
            }
            catch (Exception e) { Debug.LogWarning($"[Opciones] No se pudo guardar el volumen: {e.Message}"); }
        }

        private static SoundSettingsData Load()
        {
            string json = "";
            try { json = PlayerPrefs.GetString(PrefsKey, ""); }
            catch (Exception e) { Debug.LogWarning($"[Opciones] No se pudo leer PlayerPrefs: {e.Message}"); }
            return SoundSettingsData.FromJson(json);
        }

        // Sin recarga de dominio al entrar en Play, lo de la sesión anterior se quedaría en memoria.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            data = null;
            Changed = null;
        }
    }
}
