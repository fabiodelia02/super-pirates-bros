using System.Collections;
using Rpg.Menu;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.EndScene
{
    /// <summary>Credits che scorrono dal basso verso l'alto nella scena finale.</summary>
    public sealed class EndSceneCredits : MonoBehaviour
    {
        [SerializeField] private Texture2D background;
        [SerializeField] private AudioClip victoryOst;
        [SerializeField] private float ostVolume = 1f;
        [SerializeField] private float ostEndBeforeTexts = 0.5f;
        [SerializeField] private float scrollSpeed = 90f;
        [SerializeField] private float startDelay = 0.5f;

        private RectTransform _canvasRect;
        private RectTransform _textRect;
        private RectTransform _backgroundRect;
        private GameObject _backgroundObject;
        private Sprite _backgroundSprite;
        private float _backgroundAspect = 1f;
        private Text _text;
        private float _textHeight;
        private float _canvasHeight;
        private bool _scrolling;
        private bool _textDone;
        private bool _exiting;
        private AudioSource _audioSource;

        public static readonly string CreditsText =
            "<size=96><b>Thank you for playing!</b></size>\n\n" +
            "<size=56><b>Game designer:</b></size>\n" +
            "<size=40>Stefano Bivona\n" +
            "Alex Ghibaudo</size>\n\n" +
            "<size=56><b>Developers:</b></size>\n" +
            "<size=40>Fabio D'Elia\n" +
            "Filippo Fornengo</size>\n\n" +
            "<size=56><b>Artists:</b></size>\n" +
            "<size=40>Alessandro Borio\n" +
            "Alessandra Di Paola</size>";

        private void Awake()
        {
            PlayerPrefs.SetInt("creditsUnlocked", 1);
            PlayerPrefs.Save();

            Build();
        }

        private void Start()
        {
            OptionsMenu.ApplySavedSettings();

            if (_textRect == null || _canvasRect == null) return;

            Canvas.ForceUpdateCanvases();
            if (_text != null && _text.preferredHeight > 0f)
                _textHeight = _text.preferredHeight;
            else
                _textHeight = _textRect.sizeDelta.y > 0f ? _textRect.sizeDelta.y : _textRect.rect.height;
            if (_textHeight <= 0f) _textHeight = 400f;

            _canvasHeight = _canvasRect.rect.height;
            if (_canvasHeight <= 0f) _canvasHeight = Screen.height;

            _textRect.anchoredPosition = new Vector2(0f, -_textHeight);

            if (victoryOst != null && victoryOst.length > 0f)
            {
                float distance = _canvasHeight + _textHeight;
                float audioDuration = victoryOst.length + Mathf.Max(0f, ostEndBeforeTexts);
                scrollSpeed = distance / audioDuration;
            }

            StartCoroutine(StartScrolling());
        }

        private IEnumerator StartScrolling()
        {
            if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

            if (victoryOst != null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.clip = victoryOst;
                _audioSource.loop = false;
                _audioSource.spatialBlend = 0f;
                _audioSource.playOnAwake = false;
                _audioSource.volume = Mathf.Clamp01(ostVolume);
                _audioSource.Play();
            }

            _scrolling = true;
        }

        private void Update()
        {
            if (_textRect == null) return;

            if (_scrolling)
            {
                Vector2 pos = _textRect.anchoredPosition;
                pos.y += scrollSpeed * Time.deltaTime;
                _textRect.anchoredPosition = pos;

                if (pos.y > _canvasHeight)
                {
                    _scrolling = false;
                    _textDone = true;
                }
            }

            TryLoadMenu();
        }

        private void LateUpdate()
        {
            if (_backgroundObject == null || !_backgroundObject.activeSelf || _canvasRect == null) return;

            float width = _canvasRect.rect.width;
            float height = _canvasRect.rect.height;
            if (width <= 0f || height <= 0f) return;

            if (width / height > _backgroundAspect)
                _backgroundRect.sizeDelta = new Vector2(width, width / _backgroundAspect);
            else
                _backgroundRect.sizeDelta = new Vector2(height * _backgroundAspect, height);
        }

        private void TryLoadMenu()
        {
            if (_exiting || !_textDone) return;
            if (_audioSource != null && _audioSource.isPlaying) return;

            _exiting = true;
            SceneManager.LoadScene("MainMen\u00f9");
        }

        private void OnDestroy()
        {
            if (_backgroundSprite != null) Destroy(_backgroundSprite);
        }

        private void Build()
        {
            GameObject canvasGo = new GameObject("CreditsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvasRect = (RectTransform)canvasGo.transform;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildBackground(canvasGo.transform);

            GameObject textGo = new GameObject("CreditsText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            _textRect = (RectTransform)textGo.transform;

            _textRect.anchorMin = new Vector2(0.5f, 0f);
            _textRect.anchorMax = new Vector2(0.5f, 0f);
            _textRect.pivot = new Vector2(0.5f, 0f);
            _textRect.sizeDelta = new Vector2(1200f, 1000f);

            _text = textGo.GetComponent<Text>();
            Text text = _text;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 40;
            text.supportRichText = true;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.35f;
            text.text = CreditsText;

            Canvas.ForceUpdateCanvases();
            _textHeight = text.preferredHeight;
            if (_textHeight > 0f)
                _textRect.sizeDelta = new Vector2(1200f, _textHeight);
        }

        private void BuildBackground(Transform parent)
        {
            GameObject backdropGo = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            backdropGo.transform.SetParent(parent, false);
            RectTransform backdropRect = (RectTransform)backdropGo.transform;
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;
            Image backdrop = backdropGo.GetComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, 1f);
            backdrop.raycastTarget = false;

            _backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _backgroundObject.transform.SetParent(parent, false);
            _backgroundRect = (RectTransform)_backgroundObject.transform;
            _backgroundRect.anchorMin = new Vector2(0.5f, 0.5f);
            _backgroundRect.anchorMax = new Vector2(0.5f, 0.5f);
            _backgroundRect.pivot = new Vector2(0.5f, 0.5f);
            _backgroundRect.anchoredPosition = Vector2.zero;
            _backgroundRect.sizeDelta = new Vector2(1920f, 1080f);

            Image image = _backgroundObject.GetComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = false;
            image.preserveAspect = false;

            if (background == null)
            {
                _backgroundObject.SetActive(false);
                return;
            }

            _backgroundSprite = Sprite.Create(background, new Rect(0f, 0f, background.width, background.height), new Vector2(0.5f, 0.5f), 100f);
            image.sprite = _backgroundSprite;
            _backgroundAspect = (float)background.width / Mathf.Max(1, background.height);
        }
    }
}
