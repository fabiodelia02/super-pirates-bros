using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Combat
{
    /// <summary>
    /// Evidenzia chi ha il turno: il combattente attivo scivola leggermente verso il centro
    /// (party a destra, nemici a sinistra) e torna al suo posto quando il turno passa.
    /// </summary>
    public sealed class TurnSpotlight : MonoBehaviour
    {
        [SerializeField] private BattleRunner runner;

        [Tooltip("Spostamento in unita' di scena del combattente attivo verso il centro.")]
        [SerializeField] private float bodyShift = 0.5f;

        [Tooltip("Secondi per completare lo scorrimento.")]
        [SerializeField] private float slideSeconds = 0.2f;

        private sealed class BodyEntry
        {
            public Transform Body;
            public Vector3 BasePosition;
            public Vector3 TargetOffset;
        }

        private readonly List<BodyEntry> _bodies = new List<BodyEntry>();
        private Camera _camera;

        private void Awake()
        {
            if (runner == null) runner = GetComponent<BattleRunner>();
        }

        private void OnEnable()
        {
            if (runner == null) return;

            runner.TurnPresented += OnTurnPresented;
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.TurnPresented -= OnTurnPresented;
            }

            RestoreBodies();
        }

        private void OnTurnPresented(Combatant actor)
        {
            for (int i = 0; i < _bodies.Count; i++) _bodies[i].TargetOffset = Vector3.zero;
            if (actor == null || runner == null) return;

            GameObject body = runner.BodyOf(actor);
            if (body == null) return;

            BodyEntry entry = FindEntry(body.transform);
            if (entry == null)
            {
                entry = new BodyEntry { Body = body.transform, BasePosition = body.transform.position };
                _bodies.Add(entry);
            }

            float sign = actor.Team == Team.Player ? 1f : -1f;
            entry.TargetOffset = ScreenRight() * (bodyShift * sign);
        }

        private void Update()
        {
            if (_bodies.Count == 0) return;

            float speed = Mathf.Abs(bodyShift) / Mathf.Max(0.01f, slideSeconds);

            for (int i = 0; i < _bodies.Count; i++)
            {
                BodyEntry entry = _bodies[i];
                if (entry.Body == null) continue;

                Vector3 target = entry.BasePosition + entry.TargetOffset;
                entry.Body.position = Vector3.MoveTowards(entry.Body.position, target, speed * Time.deltaTime);
            }
        }

        private BodyEntry FindEntry(Transform body)
        {
            for (int i = 0; i < _bodies.Count; i++)
                if (_bodies[i].Body == body) return _bodies[i];
            return null;
        }

        private Vector3 ScreenRight()
        {
            if (_camera == null) _camera = Camera.main;
            return _camera != null ? _camera.transform.right : Vector3.right;
        }

        private void RestoreBodies()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                BodyEntry entry = _bodies[i];
                if (entry.Body != null) entry.Body.position = entry.BasePosition;
            }

            _bodies.Clear();
        }
    }
}
