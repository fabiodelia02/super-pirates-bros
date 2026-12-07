using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>
    /// Mostra a schermo i messaggi della battaglia, uno alla volta e in coda.
    /// Va messo sul riquadro dei messaggi: il CanvasGroup di quel GameObject lo accende
    /// e lo spegne di colpo (nessuna dissolvenza), il testo si assegna in 'Message Text'.
    /// Il BattleRunner aspetta WaitUntilIdleAsync() prima del turno successivo, quindi
    /// l'ordine e' sempre: azione -> messaggio -> mossa del personaggio dopo.
    /// </summary>
    public class BattleMessageManager : MonoBehaviour
    {
        [Header("Battaglia")]
        [Tooltip("Il BattleRunner della scena. Se vuoto lo cerca da solo.")]
        [SerializeField] private BattleRunner runner;

        [Header("Tempi (secondi, indipendenti da Time.timeScale)")]
        [Tooltip("Tempo in cui il messaggio resta a schermo. La battaglia aspetta esattamente questo tempo.")]
        [SerializeField] private float visibleSeconds = 1.2f;

        [Header("Contenuto")]
        [Tooltip("Il Text in cui scrivere i messaggi. Vuoto: cerca un Text su questo GameObject o nei figli.")]
        [SerializeField] private Text messageText;
        [Tooltip("Messaggi in coda oltre questo numero vengono scartati.")]
        [SerializeField] private int maxQueuedMessages = 8;

        /// <summary>Vero mentre un messaggio e' in corso o in coda: il menu resta nascosto.</summary>
        public bool IsShowing { get; private set; }

        /// <summary>Scatta quando l'ultimo messaggio della coda e' stato mostrato: il menu puo' tornare.</summary>
        public event Action DisplayFinished;

        private Text _text;
        private CanvasGroup _group;
        private readonly Queue<string> _queue = new Queue<string>();
        private readonly List<TaskCompletionSource<bool>> _idleWaiters = new List<TaskCompletionSource<bool>>();
        private Coroutine _routine;

        /// <summary>
        /// Attende la fine reale della coda, non un tempo stimato.
        /// Il BattleRunner usa questo per far partire il turno successivo solo a riquadro spento.
        /// </summary>
        public Task WaitUntilIdleAsync()
        {
            if (!IsShowing) return Task.CompletedTask;

            TaskCompletionSource<bool> waiter = new TaskCompletionSource<bool>();
            _idleWaiters.Add(waiter);
            return waiter.Task;
        }

        private void Awake()
        {
            _text = messageText != null ? messageText : GetComponent<Text>();
            if (_text == null) _text = GetComponentInChildren<Text>(true);
            if (_text == null)
                Debug.LogError("[Messaggi] Nessun Text: assegna 'Message Text' nell'Inspector del componente.");

            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();

            if (runner == null) runner = FindRunner();
            if (runner == null) Debug.LogWarning("[Messaggi] Nessun BattleRunner in scena: i messaggi non arriveranno.");

            SetAlpha(0f);
            if (_text != null) _text.text = string.Empty;
        }

        private void OnEnable()
        {
            if (runner == null) return;
            runner.LogAdded += Enqueue;
        }

        private void OnDisable()
        {
            if (runner != null) runner.LogAdded -= Enqueue;

            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            _queue.Clear();
            bool wasShowing = IsShowing;
            IsShowing = false;
            CompleteIdleWaiters();
            SetAlpha(0f);
            if (_text != null) _text.text = string.Empty;

            if (wasShowing && DisplayFinished != null) DisplayFinished();
        }

        /// <summary>Accoda un messaggio: viene mostrato appena i precedenti sono finiti.</summary>
        public void Enqueue(string message)
        {
            if (_text == null || string.IsNullOrEmpty(message)) return;
            if (_queue.Count >= maxQueuedMessages) return;

            _queue.Enqueue(message);
            IsShowing = true;
            if (_routine == null) _routine = StartCoroutine(PlayQueue());
        }

        private IEnumerator PlayQueue()
        {
            while (_queue.Count > 0)
            {
                _text.text = _queue.Dequeue();
                SetAlpha(1f);

                if (visibleSeconds > 0f) yield return new WaitForSecondsRealtime(visibleSeconds);

                SetAlpha(0f);
            }

            _text.text = string.Empty;
            IsShowing = false;
            _routine = null;

            CompleteIdleWaiters();
            if (DisplayFinished != null) DisplayFinished();
        }

        private void CompleteIdleWaiters()
        {
            for (int i = 0; i < _idleWaiters.Count; i++)
                if (_idleWaiters[i] != null) _idleWaiters[i].TrySetResult(true);

            _idleWaiters.Clear();
        }

        private void SetAlpha(float alpha)
        {
            if (_group == null) return;
            _group.alpha = alpha;
        }

        private static BattleRunner FindRunner()
        {
            BattleRunner[] found = FindObjectsByType<BattleRunner>();
            if (found == null || found.Length == 0) return null;
            return found[0];
        }
    }
}
