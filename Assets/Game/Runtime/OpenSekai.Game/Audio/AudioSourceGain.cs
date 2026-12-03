using UnityEngine;

namespace Sekai
{
    /// <summary>
    /// Volume past an <see cref="AudioSource"/>'s ceiling of 1: the sources on this object play at the setting divided
    /// by the boost, and this filter scales their samples back up. It is added only once a setting goes above 100%;
    /// at or under that it passes the samples through untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioSourceGain : MonoBehaviour
    {
        /// <summary>Highest volume the settings offer: 200%.</summary>
        public const float MAX_VOLUME = 2f;

        private volatile float _boost = 1f;

        /// <summary>
        /// Plays <paramref name="source"/> at <paramref name="volume"/> (a setting, up to <see cref="MAX_VOLUME"/>)
        /// times <paramref name="fade"/>. The boost follows the setting alone, so a fade stays a smooth ramp on the source.
        /// </summary>
        public static void Apply(AudioSource source, float volume, float fade = 1f)
        {
            if (source == null)
            {
                return;
            }

            float boost = SetBoost(source.gameObject, volume);
            source.volume = Mathf.Max(0f, volume) * Mathf.Max(0f, fade) / boost;
        }

        /// <summary>Sets the boost on <paramref name="target"/> for this setting and returns it; divide the sources' volume by it.</summary>
        public static float SetBoost(GameObject target, float volume)
        {
            float boost = Mathf.Clamp(volume, 1f, MAX_VOLUME);
            if (target == null)
            {
                return 1f;
            }

            if (target.TryGetComponent(out AudioSourceGain gain))
            {
                gain._boost = boost;
            }
            else if (boost > 1f)
            {
                target.AddComponent<AudioSourceGain>()._boost = boost;
            }

            return boost;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float boost = _boost;
            if (boost == 1f)
            {
                return;
            }

            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= boost;
            }
        }
    }
}
