using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Effetti sonori del menu di battaglia: cursore, conferma e scelta finale.</summary>
    public class BattleSfx : MonoBehaviour
    {
        [SerializeField] private AudioClip cursorClip;
        [SerializeField] private AudioClip confirmClip;
        [SerializeField] private AudioClip finalClip;
        [SerializeField] private AudioClip backClip;
        [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

        private AudioSource _source;

        private void Awake()
        {
            GameObject sourceObject = new GameObject("SfxSource");
            sourceObject.transform.SetParent(transform, false);

            _source = sourceObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = volume;
        }

        public void PlayCursor() { Play(cursorClip); }
        public void PlayConfirm() { Play(confirmClip); }
        public void PlayFinal() { Play(finalClip); }
        public void PlayBack() { Play(backClip); }
        public void PlayMove(AudioClip clip) { Play(clip); }

        private void Play(AudioClip clip)
        {
            if (clip == null || _source == null) return;
            _source.PlayOneShot(clip);
        }
    }
}
