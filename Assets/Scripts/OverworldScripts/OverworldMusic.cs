using System.Collections;
using UnityEngine;

/// <summary>Musica di sottofondo della worldmap: va in loop e sfuma quando si entra in una fight.</summary>
public class OverworldMusic : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

    public static OverworldMusic Instance { get; private set; }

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
            Debug.LogWarning("[Overworld] 'Music' vuoto su OverworldMusic: nessuna musica di sottofondo.");
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (music == null) return;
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
}
