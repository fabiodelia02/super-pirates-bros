using System.Collections;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Musica della battaglia: parte quando il pannello d'ingresso esce e si ripete in loop.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class BattleMusic : MonoBehaviour
    {
        [SerializeField] private AudioClip music;
        [SerializeField] private AudioClip victoryMusic;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        public static BattleMusic Instance { get; private set; }

        private AudioSource _source;
        private Coroutine _fade;

        private void Awake()
        {
            Instance = this;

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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (music == null) return;
            StartCoroutine(PlayWhenIntroDone());
        }

        /// <summary>Interrompe subito la OST della fight e fa partire la musica di vittoria.</summary>
        public void PlayVictory()
        {
            if (_source == null) return;

            if (_fade != null)
            {
                StopCoroutine(_fade);
                _fade = null;
            }

            _source.Stop();
            _source.volume = volume;
            _source.loop = false;

            if (victoryMusic == null)
            {
                Debug.LogWarning("[Battle] 'Victory Music' vuoto su BattleMusic: nessuna musica di vittoria.");
                return;
            }

            _source.clip = victoryMusic;
            _source.Play();
        }

        /// <summary>Sfuma e ferma la musica in 'seconds' secondi.</summary>
        public void FadeOut(float seconds)
        {
            if (_source == null || !_source.isPlaying) return;

            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(FadeRoutine(Mathf.Max(0f, seconds)));
        }

        private IEnumerator FadeRoutine(float seconds)
        {
            float startVolume = _source.volume;
            float elapsed = 0f;

            while (elapsed < seconds && _source.isPlaying)
            {
                elapsed += Time.deltaTime;
                _source.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }

            _source.volume = 0f;
            _source.Stop();
            _fade = null;
        }

        private IEnumerator PlayWhenIntroDone()
        {
            while (BattleIntro.Blocking) yield return null;
            _source.Play();
        }
    }
}
