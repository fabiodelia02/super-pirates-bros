using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>
    /// Pannello nero a schermo intero per le transizioni della fight: all'ingresso scorre via
    /// a sinistra, all'uscita entra da destra fino a coprire lo schermo.
    /// </summary>
    public sealed class BattleIntro : MonoBehaviour
    {
        [SerializeField] private float holdSeconds = 0.1f;
        [SerializeField] private float slideSeconds = 0.45f;

        public static BattleIntro Instance { get; private set; }

        /// <summary>Scatta quando il pannello d'ingresso ha finito di uscire.</summary>
        public static event Action Finished;

        public bool IsFinished { get; private set; }

        /// <summary>True finche' c'e' un'intro e il pannello non e' ancora uscito.</summary>
        public static bool Blocking
        {
            get { return Instance != null && !Instance.IsFinished; }
        }

        private RectTransform _panel;
        private GameObject _canvasObject;

        private void Awake()
        {
            Instance = this;
            BuildPanel(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            StartCoroutine(Play());
        }

        /// <summary>Entra da destra fino a coprire lo schermo. Da aspettare prima di cambiare scena.</summary>
        public IEnumerator SlideIn()
        {
            if (_canvasObject != null) Destroy(_canvasObject);
            BuildPanel(true);
            yield return Slide(Vector2.zero);
        }

        private IEnumerator Play()
        {
            float elapsed = 0f;
            while (elapsed < holdSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            yield return Slide(new Vector2(-_panel.sizeDelta.x, 0f));

            IsFinished = true;

            if (Finished != null) Finished();
            Destroy(_canvasObject);
        }

        private IEnumerator Slide(Vector2 target)
        {
            Vector2 start = _panel.anchoredPosition;
            float elapsed = 0f;

            while (elapsed < slideSeconds)
            {
                elapsed += Time.deltaTime;
                _panel.anchoredPosition = Vector2.Lerp(start, target, Mathf.Clamp01(elapsed / slideSeconds));
                yield return null;
            }

            _panel.anchoredPosition = target;
        }

        private void BuildPanel(bool offScreenRight)
        {
            _canvasObject = new GameObject("BattleIntroCanvas", typeof(Canvas));
            _canvasObject.layer = gameObject.layer;

            Canvas canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            GameObject panelObject = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObject.layer = gameObject.layer;

            _panel = (RectTransform)panelObject.transform;
            _panel.SetParent(_canvasObject.transform, false);
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(Screen.width + 4f, Screen.height + 4f);
            _panel.anchoredPosition = offScreenRight ? new Vector2(_panel.sizeDelta.x, 0f) : Vector2.zero;

            Image image = panelObject.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
        }
    }
}
