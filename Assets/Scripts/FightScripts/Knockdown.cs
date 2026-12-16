using System.Collections;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Fa cadere all'indietro il personaggio sconfitto, dopo lo shake del colpo subito.</summary>
    public sealed class Knockdown : MonoBehaviour
    {
        [SerializeField] private float fallPitch = -90f;
        [SerializeField] private float fallSeconds = 0.35f;

        private Quaternion _baseRotation;
        private Combatant _combatant;
        private HitShake _shake;
        private bool _falling;
        private bool _down;
        private bool _waitingForBar;
        private bool _barDepleted;

        /// <summary>True se il personaggio e' legato a un combattente della battaglia.</summary>
        public bool IsBound { get { return _combatant != null; } }

        /// <summary>True quando la caduta e' finita e il personaggio e' a terra.</summary>
        public bool IsDown { get { return _down; } }

        private void Awake()
        {
            _baseRotation = transform.localRotation;
        }

        public void Bind(Combatant combatant)
        {
            if (combatant == null || _combatant == combatant) return;

            if (_combatant != null) _combatant.Defeated -= OnDefeated;

            _combatant = combatant;
            _combatant.Defeated += OnDefeated;
        }

        private void OnDisable()
        {
            if (_combatant != null) _combatant.Defeated -= OnDefeated;
            BattleHealthBars.BarDepleted -= OnBarDepleted;
            _waitingForBar = false;
        }

        private void OnDefeated(Combatant combatant)
        {
            // Con una barra in scena la caduta parte solo quando la barra e' vuota.
            if (BattleHealthBars.Tracks(combatant))
            {
                _waitingForBar = true;
                _barDepleted = false;
                BattleHealthBars.BarDepleted += OnBarDepleted;
            }

            StartFall();
        }

        private void OnBarDepleted(Combatant combatant)
        {
            if (!_waitingForBar || combatant != _combatant) return;

            BattleHealthBars.BarDepleted -= OnBarDepleted;
            _waitingForBar = false;
            _barDepleted = true;
        }

        /// <summary>Avvia la caduta se non e' gia' partita o finita. Chiamabile piu' volte senza effetti.</summary>
        public void StartFall()
        {
            if (_falling || _down || !isActiveAndEnabled) return;
            StartCoroutine(FallRoutine());
        }

        private IEnumerator FallRoutine()
        {
            _falling = true;

            // Defeated scatta prima dello shake (stessa azione): aspetto un frame per vederlo partire.
            yield return null;

            if (_shake == null) _shake = GetComponent<HitShake>();
            while (_shake != null && _shake.IsShaking) yield return null;

            while (_waitingForBar && !_barDepleted) yield return null;

            CharacterAnimator animator = GetComponent<CharacterAnimator>();
            if (animator != null) animator.StopAnimation();

            float elapsed = 0f;
            float total = Mathf.Max(0.01f, fallSeconds);

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                float u = Mathf.Clamp01(elapsed / total);
                float angle = fallPitch * u * u;  // parte piano e accelera, come una caduta

                transform.localRotation = _baseRotation * Quaternion.Euler(angle, 0f, 0f);
                yield return null;
            }

            transform.localRotation = _baseRotation * Quaternion.Euler(fallPitch, 0f, 0f);

            _falling = false;
            _down = true;
        }
    }
}
