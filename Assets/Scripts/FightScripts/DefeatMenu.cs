using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Combat
{
    /// <summary>Menu di sconfitta: Retry ricarica la fight, Return to menu apre il menu principale. La musica continua.</summary>
    public sealed class DefeatMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        [SerializeField] private string mainMenuSceneName = "MainMenù";

        private static readonly Color NormalColor = new Color(0.2f, 0.2f, 0.2f, 1f);
        private static readonly Color SelectedColor = new Color(0.85f, 0.65f, 0.1f, 1f);

        private readonly Image[] _buttons = new Image[2];
        private GameObject _canvas;
        private int _index;

        private void Awake()
        {
            IsOpen = false;
            Build();
            SetVisible(false);
        }

        public void Show()
        {
            if (IsOpen) return;

            IsOpen = true;
            _index = 0;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SetVisible(true);
            UpdateVisuals();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Input.GetKeyDown(KeyCode.W))
            {
                _index--;
                if (_index < 0) _index = _buttons.Length - 1;
                UpdateVisuals();
            }
            else if (Input.GetKeyDown(KeyCode.S))
            {
                _index++;
                if (_index >= _buttons.Length) _index = 0;
                UpdateVisuals();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                Confirm();
        }

        private void Confirm()
        {
            if (_index == 0) Retry();
            else ReturnToMenu();
        }

        private void Retry()
        {
            Close();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void ReturnToMenu()
        {
            Close();
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void Close()
        {
            IsOpen = false;
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (_canvas != null) _canvas.SetActive(visible);
        }

        private void UpdateVisuals()
        {
            for (int i = 0; i < _buttons.Length; i++)
                _buttons[i].color = i == _index ? SelectedColor : NormalColor;
        }

        private void Build()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            _canvas = new GameObject("DefeatCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas.layer = 5;
            _canvas.transform.SetParent(transform, false);

            Canvas canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            GameObject window = new GameObject("DefeatWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            window.layer = 5;
            RectTransform windowRect = (RectTransform)window.transform;
            windowRect.SetParent(_canvas.transform, false);
            windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            windowRect.pivot = new Vector2(0.5f, 0.5f);
            windowRect.sizeDelta = new Vector2(380f, 260f);
            windowRect.anchoredPosition = Vector2.zero;

            Image windowImage = window.GetComponent<Image>();
            windowImage.color = new Color(0.32f, 0.307f, 0.307f, 0.86f);
            windowImage.raycastTarget = true;

            CreateButton(windowRect, 0, "RETRY", 40f, Retry);
            CreateButton(windowRect, 1, "RETURN TO MENU", -40f, ReturnToMenu);
        }

        private void CreateButton(RectTransform parent, int index, string label, float y, UnityEngine.Events.UnityAction onClick)
        {
            GameObject buttonGo = new GameObject(label + "_button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonGo.layer = 5;
            RectTransform rect = (RectTransform)buttonGo.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(280f, 60f);
            rect.anchoredPosition = new Vector2(0f, y);

            Image image = buttonGo.GetComponent<Image>();
            image.color = NormalColor;
            _buttons[index] = image;

            Button button = buttonGo.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textGo.layer = 5;
            RectTransform textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 20;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
        }
    }
}
