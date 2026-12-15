using System.Collections;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Musica della battaglia: parte quando il pannello d'ingresso esce e si ripete in loop.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class BattleMusic : MonoBehaviour
    {
        [SerializeField] private AudioClip music;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private AudioSource _source;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();

            _source.playOnAwake = false;
            _source.loop = true;
            _source.volume = volume;
            _source.clip = music;

            if (music == null)
            {
                Debug.LogWarning("[Battle] 'Music' vuoto su BattleMusic: nessuna OST in riproduzione.");
            }
        }

        private void Start()
        {
            if (music == null) return;
            StartCoroutine(PlayWhenIntroDone());
        }

        private IEnumerator PlayWhenIntroDone()
        {
            while (BattleIntro.Blocking) yield return null;
            _source.Play();
        }
    }
}
