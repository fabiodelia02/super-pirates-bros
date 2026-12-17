using System.Collections;
using UnityEngine;

/// <summary>Musica di sottofondo della worldmap: va in loop e sfuma quando si entra in una fight.</summary>
public class OverworldMusic : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;
    [Tooltip("Secondo sottofondo opzionale: va in loop insieme alla musica principale.")]
    [SerializeField] private AudioClip ambientMusic;
    [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.25f;

    public static OverworldMusic Instance { get; private set; }

    private AudioSource _source;
    private AudioSource _ambientSource;
    private Coroutine _fade;

    private void Awake()
    {
        Instance = this;

        _source = GetComponent<AudioSource>();
        if (_source == null) _source = gameObject.AddComponent<AudioSource>();

        _source.playOnAwake = false;
        _source.loop = true;
        _source.spatialBlend = 0f;
        _source.volume = volume;
        _source.clip = music;

        _ambientSource = gameObject.AddComponent<AudioSource>();
        _ambientSource.playOnAwake = false;
        _ambientSource.loop = true;
        _ambientSource.spatialBlend = 0f;
        _ambientSource.volume = ambientVolume;
        _ambientSource.clip = ambientMusic;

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
        if (music != null) _source.Play();
        if (ambientMusic != null) _ambientSource.Play();
    }

    /// <summary>Sfuma e ferma la musica in 'seconds' secondi.</summary>
    public void FadeOut(float seconds)
    {
        bool mainPlaying = _source != null && _source.isPlaying;
        bool ambientPlaying = _ambientSource != null && _ambientSource.isPlaying;
        if (!mainPlaying && !ambientPlaying) return;

        if (_fade != null) StopCoroutine(_fade);
        _fade = StartCoroutine(FadeRoutine(Mathf.Max(0f, seconds)));
    }

    private IEnumerator FadeRoutine(float seconds)
    {
        float startVolume = _source != null ? _source.volume : 0f;
        float startAmbientVolume = _ambientSource != null ? _ambientSource.volume : 0f;
        float elapsed = 0f;

        while (elapsed < seconds && ((_source != null && _source.isPlaying) || (_ambientSource != null && _ambientSource.isPlaying)))
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            if (_source != null) _source.volume = Mathf.Lerp(startVolume, 0f, t);
            if (_ambientSource != null) _ambientSource.volume = Mathf.Lerp(startAmbientVolume, 0f, t);
            yield return null;
        }

        StopAll();
        _fade = null;
    }

    private void StopAll()
    {
        if (_source != null)
        {
            _source.volume = 0f;
            _source.Stop();
        }

        if (_ambientSource != null)
        {
            _ambientSource.volume = 0f;
            _ambientSource.Stop();
        }
    }
}
