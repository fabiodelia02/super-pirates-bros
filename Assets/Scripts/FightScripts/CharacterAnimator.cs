using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Rpg.Combat
{
    /// <summary>
    /// Animazioni del personaggio: idle e una clip per ogni mossa.
    /// Le clip si assegnano nell'Inspector; finche' sono vuote resta l'Animator originale.
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        [Header("Animazioni")]
        [Tooltip("Animator del modello (figlio del personaggio).")]
        [SerializeField] private Animator animator;

        [Tooltip("Animazione in loop mostrata quando il personaggio non agisce.")]
        [SerializeField] private AnimationClip idleClip;

        [Tooltip("Animazione della mossa in prima posizione nel menu.")]
        [SerializeField] private AnimationClip move1Clip;

        [Tooltip("Animazione della mossa in seconda posizione nel menu.")]
        [SerializeField] private AnimationClip move2Clip;

        [Tooltip("Animazione della mossa in terza posizione nel menu.")]
        [SerializeField] private AnimationClip move3Clip;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _current;
        private AnimationClip _clip;
        private float _elapsed;
        private bool _graphReady;
        private bool _playingMove;
        private bool _started;
        private bool _stopped;

        private bool HasAnyClip
        {
            get { return idleClip != null || move1Clip != null || move2Clip != null || move3Clip != null; }
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            _stopped = false;
            if (animator != null) animator.enabled = true;

            if (!HasAnyClip) return;

            if (animator == null)
            {
                Debug.LogWarning("[Animazione] " + name + ": assegna un Animator al personaggio.");
                return;
            }

            BuildGraph();
            if (_started) PlayIdle();
        }

        private void Start()
        {
            _started = true;
            if (!_graphReady) return;

            if (BattleIntro.Blocking)
            {
                BattleIntro.Finished += OnIntroFinished;
                return;
            }

            PlayIdle();
        }

        private void OnIntroFinished()
        {
            BattleIntro.Finished -= OnIntroFinished;
            PlayIdle();
        }

        private void OnDisable()
        {
            BattleIntro.Finished -= OnIntroFinished;

            if (!_graphReady) return;

            _graph.Destroy();
            _graphReady = false;
            _current = default;
            _clip = null;
        }

        private void Update()
        {
            if (!_graphReady || _clip == null) return;

            _elapsed += Time.deltaTime;

            if (_playingMove)
            {
                if (_elapsed >= _clip.length)
                {
                    PlayIdle();
                    return;
                }

                _current.SetTime(_elapsed);
                return;
            }

            if (_clip.length > 0f) _current.SetTime(_elapsed % _clip.length);
        }

        /// <summary>Torna all'animazione in loop.</summary>
        public void PlayIdle()
        {
            if (!_graphReady || _stopped) return;

            _playingMove = false;
            Play(idleClip);
        }

        /// <summary>0 = prima mossa, 1 = seconda, 2 = terza. Fuori intervallo: idle.</summary>
        public void PlayMove(int moveIndex)
        {
            if (!_graphReady || _stopped) return;

            AnimationClip clip = MoveClip(moveIndex);
            if (clip == null)
            {
                PlayIdle();
                return;
            }

            _playingMove = true;
            Play(clip);
        }

        /// <summary>Ferma l'animazione e la blocca sull'ultima posa (usato quando il personaggio cade KO).</summary>
        public void StopAnimation()
        {
            _stopped = true;
            _playingMove = false;
            _clip = null;

            // Senza clip del CharacterAnimator l'idle arriva dall'Animator originale: lo spengo.
            if (!_graphReady && animator != null) animator.enabled = false;
        }

        private AnimationClip MoveClip(int index)
        {
            if (index == 0) return move1Clip;
            if (index == 1) return move2Clip;
            if (index == 2) return move3Clip;
            return null;
        }

        private void BuildGraph()
        {
            _graph = PlayableGraph.Create("CharacterAnimator");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "Animation", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 1);
            output.SetSourcePlayable(_mixer);
            _graph.Play();
            _graphReady = true;
        }

        /// <summary>Suona una clip dall'inizio; il tempo e' gestito da Update per loop e fine mossa.</summary>
        private void Play(AnimationClip clip)
        {
            _clip = clip;
            _elapsed = 0f;

            if (clip == null)
            {
                StopCurrent();
                return;
            }

            if (_current.IsValid())
            {
                _mixer.DisconnectInput(0);
                _current.Destroy();
            }

            _current = AnimationClipPlayable.Create(_graph, clip);
            _current.Pause();
            _current.SetTime(0);
            _mixer.ConnectInput(0, _current, 0, 1f);
        }

        private void StopCurrent()
        {
            if (!_current.IsValid()) return;

            _mixer.DisconnectInput(0);
            _current.Destroy();
            _current = default;
        }
    }
}
