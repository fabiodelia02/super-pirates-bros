using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Musica della battaglia: parte all'avvio della scena e si ripete in loop.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class BattleMusic : MonoBehaviour
    {
        [SerializeField] private AudioClip music;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private void Awake()
        {
            AudioSource source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();

            source.playOnAwake = false;
            source.loop = true;
            source.volume = volume;
            source.clip = music;

            if (music == null)
            {
                Debug.LogWarning("[Battle] 'Music' vuoto su BattleMusic: nessuna OST in riproduzione.");
                return;
            }

            source.Play();
        }
    }
}
