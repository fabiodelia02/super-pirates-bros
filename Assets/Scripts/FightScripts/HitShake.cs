using System.Collections;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>Inclinazione all'indietro a cerchio del personaggio quando viene colpito di fronte.</summary>
    public sealed class HitShake : MonoBehaviour
    {
        [SerializeField] private float tilt = 18f;
        [SerializeField] private float duration = 0.55f;
        [SerializeField] private float turns = 1f;
        [SerializeField] private float rollRatio = 0.7f;

        private Quaternion _baseRotation;
        private Coroutine _routine;

        /// <summary>True mentre lo shake e' in corso.</summary>
        public bool IsShaking { get { return _routine != null; } }

        private void Awake()
        {
            _baseRotation = transform.localRotation;
        }

        public void Shake()
        {
            if (!isActiveAndEnabled) return;

            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            float elapsed = 0f;
            float total = Mathf.Max(0.01f, duration);

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;

                float u = Mathf.Clamp01(elapsed / total);
                float envelope = Mathf.Sin(u * Mathf.PI);  // parte e finisce morbidi
                float phase = u * Mathf.PI * 2f * turns;

                // Il personaggio disegna un piccolo cerchio: indietro, lato, avanti, altro lato.
                float pitch = -tilt * envelope * (0.7f + 0.3f * Mathf.Cos(phase));  // avanti e' +Z: negativo = indietro
                float roll = tilt * rollRatio * envelope * Mathf.Sin(phase);

                transform.localRotation = _baseRotation * Quaternion.Euler(pitch, 0f, roll);
                yield return null;
            }

            transform.localRotation = _baseRotation;
            _routine = null;
        }

        private void OnDisable()
        {
            if (_routine == null) return;

            StopCoroutine(_routine);
            _routine = null;
            transform.localRotation = _baseRotation;
        }
    }
}
