using System.Collections.Generic;
using Rpg.EndScene;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Menu
{
    /// <summary>Menu principale: immagine di sfondo personalizzabile, Avvia / Opzioni / Esci.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Tooltip("Immagine di sfondo PNG/JPG: viene adattata per coprire tutto lo schermo.")]
        [SerializeField] private Texture2D background;
        [Tooltip("Musica del menu: viene eseguita in loop nella scena.")]
        [SerializeField] private AudioClip music;
        [SerializeField] private string firstSceneName = "WorldMap";

        private static readonly Color NormalColor = new Color(0.2f, 0.2f, 0.2f, 1f);
        private static readonly Color SelectedColor = new Color(0.85f, 0.65f, 0.1f, 1f);
        private static readonly Color WindowColor = new Color(0.32f, 0.307f, 0.307f, 0.86f);
        private static readonly Color FallbackBackgroundColor = new Color(0.11f, 0.19f, 0.32f, 1f);

        private const string OverworldControls =
            "Left click on a level: move the ship\n" +
            "Enter: start the fight\n" +
            "Esc: pause \n\n";
            
            
        private const string FightControls =
            "W / S or Up / Down: choose action, move, target\n" +
            "Enter: confirm\n" +
            "Backspace: go back\n" +
            "Esc: pause\n\n";

        private readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();
        private readonly Image[] _mainButtons = new Image[5];

        private RectTransform _canvasRect;
        private RectTransform _backgroundRect;
        private GameObject _backgroundObject;
        private Sprite _backgroundSprite;
        private float _backgroundAspect = 1f;
        private GameObject _menuPanel;
        private GameObject _controlsPanel;
        private GameObject _creditsPanel;
        private AudioSource _musicSource;
        private bool _creditsUnlocked;
        private bool _creditsOpen;

        private int _mainIndex;
        private bool _controlsOpen;
        private Vector3 _lastMousePosition;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _creditsUnlocked = PlayerPrefs.GetInt("creditsUnlocked", 0) == 1;

            Build();
            UpdateMainVisuals();
        }

        private void Start()
        {
            OptionsMenu.ApplySavedSettings();

            if (music != null)
            {
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.clip = music;
                _musicSource.loop = true;
                _musicSource.playOnAwake = false;
                _musicSource.spatialBlend = 0f;
                _musicSource.Play();
            }

            if (background == null)
                Debug.LogWarning("[Menu] 'Background' vuoto su MainMenu: trascina un PNG/JPG nello slot per mostrare lo sfondo.");

            Debug.Log("[Menu] Menu principale pronto.");
        }

        private void OnDestroy()
        {
            if (_backgroundSprite != null) Destroy(_backgroundSprite);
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

        private void Update()
        {
            if (OptionsMenu.AnyOpen) return;

            if (_controlsOpen)
            {
                UpdateControlsInput();
                return;
            }

            if (_creditsOpen)
            {
                UpdateCreditsInput();
                return;
            }

            ApplyHover();
            UpdateMainInput();
        }

        private void UpdateControlsInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space))
            {
                CloseControls();
            }
        }

        private void UpdateCreditsInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space))
            {
                CloseCredits();
            }
        }

        private void UpdateMainInput()
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                _mainIndex = NextActiveMainIndex(_mainIndex, -1);
                UpdateMainVisuals();
            }
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                _mainIndex = NextActiveMainIndex(_mainIndex, 1);
                UpdateMainVisuals();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                if (_mainIndex == 0) StartGame();
                else if (_mainIndex == 1) OpenOptions();
                else if (_mainIndex == 2) OpenControls();
                else if (_mainIndex == 3 && _creditsUnlocked) OpenCredits();
                else QuitGame();
            }
        }

        /// <summary>Sposta la selezione sul bottone sotto il cursore quando il mouse si muove.</summary>
        private void ApplyHover()
        {
            Vector3 mousePosition = Input.mousePosition;
            if (mousePosition == _lastMousePosition) return;
            _lastMousePosition = mousePosition;

            GameObject hovered = RaycastUi();
            if (hovered == null) return;

            for (int i = 0; i < _mainButtons.Length; i++)
            {
                if (_mainButtons[i] != null && _mainButtons[i].gameObject == hovered)
                {
                    if (_mainIndex != i)
                    {
                        _mainIndex = i;
                        UpdateMainVisuals();
                    }
                    return;
                }
            }
        }

        private GameObject RaycastUi()
        {
            if (EventSystem.current == null) return null;

            _raycastResults.Clear();
            PointerEventData data = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
            EventSystem.current.RaycastAll(data, _raycastResults);
            return _raycastResults.Count > 0 ? _raycastResults[0].gameObject : null;
        }

        private void StartGame()
        {
            ClearSelection();
            Player.ResetProgress();
            Rpg.Combat.CharacterProgression.ResetAll();
            PlayerPrefs.Save();

            if (string.IsNullOrEmpty(firstSceneName))
            {
                Debug.LogWarning("[Menu] firstSceneName vuoto su MainMenu.");
                return;
            }

            SceneManager.LoadScene(firstSceneName);
        }

        private void QuitGame()
        {
            ClearSelection();
            PlayerPrefs.Save();
            Debug.Log("[Menu] Uscita dal gioco.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OpenOptions()
        {
            ClearSelection();
            OptionsMenu.Ensure().Open();
        }

        private void OpenControls()
        {
            ClearSelection();
            _controlsOpen = true;
            _controlsPanel.SetActive(true);
        }

        private void CloseControls()
        {
            ClearSelection();
            _controlsOpen = false;
            _controlsPanel.SetActive(false);
        }

        private void OpenCredits()
        {
            ClearSelection();
            _creditsOpen = true;
            if (_menuPanel != null) _menuPanel.SetActive(false);
            if (_creditsPanel != null) _creditsPanel.SetActive(true);
        }

        private void CloseCredits()
        {
            ClearSelection();
            _creditsOpen = false;
            if (_creditsPanel != null) _creditsPanel.SetActive(false);
            if (_menuPanel != null) _menuPanel.SetActive(true);
        }

        private static void ClearSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private int NextActiveMainIndex(int from, int direction)
        {
            int count = _mainButtons.Length;
            int i = from;
            for (int step = 0; step < count; step++)
            {
                i = (i + direction + count) % count;
                if (_mainButtons[i] != null && _mainButtons[i].gameObject.activeInHierarchy)
                    return i;
            }
            return from;
        }

        private void UpdateMainVisuals()
        {
            for (int i = 0; i < _mainButtons.Length; i++)
            {
                if (_mainButtons[i] == null) continue;
                _mainButtons[i].color = i == _mainIndex ? SelectedColor : NormalColor;
            }
        }

        private void Build()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            GameObject canvasGo = CreateUiObject("MainMenuCanvas", transform, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasRect = (RectTransform)canvasGo.transform;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildBackground(canvasGo.transform);
            BuildMenuPanel(canvasGo.transform);
            BuildControlsPanel(canvasGo.transform);
            BuildCreditsPanel(canvasGo.transform);
        }

        private void BuildCreditsPanel(Transform parent)
        {
            _creditsPanel = CreateUiObject("CreditsPanel", parent, typeof(RectTransform));
            RectTransform rootRect = (RectTransform)_creditsPanel.transform;
            Stretch(rootRect);
            _creditsPanel.SetActive(false);

            Text body = CreateText(rootRect, "CreditsText", EndSceneCredits.CreditsText, 34, TextAnchor.MiddleCenter);
            RectTransform bodyRect = (RectTransform)body.transform;
            Stretch(bodyRect);
            bodyRect.offsetMin = new Vector2(80f, 80f);
            bodyRect.offsetMax = new Vector2(-80f, -80f);
            body.supportRichText = true;
            body.lineSpacing = 1.3f;
            body.raycastTarget = false;

            Text hint = CreateText(rootRect, "Hint", "Press Backspace to return", 20, TextAnchor.LowerCenter);
            RectTransform hintRect = (RectTransform)hint.transform;
            hintRect.anchorMin = new Vector2(0.5f, 0f);
            hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 24f);
            hintRect.sizeDelta = new Vector2(600f, 30f);
            hint.color = new Color(1f, 1f, 1f, 0.6f);
        }

        private void BuildBackground(Transform parent)
        {
            GameObject backdropGo = CreateUiObject("Backdrop", parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Stretch((RectTransform)backdropGo.transform);
            Image backdrop = backdropGo.GetComponent<Image>();
            backdrop.color = FallbackBackgroundColor;
            backdrop.raycastTarget = false;

            _backgroundObject = CreateUiObject("Background", parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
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

        private void BuildMenuPanel(Transform parent)
        {
            _menuPanel = CreateUiObject("MenuPanel", parent, typeof(RectTransform));
            RectTransform panelRect = (RectTransform)_menuPanel.transform;
            SetCentered(panelRect, 0f, new Vector2(480f, 400f));

            _mainButtons[0] = CreateButton(panelRect, "StartButton", "START GAME", 144f, StartGame);
            _mainButtons[1] = CreateButton(panelRect, "OptionsButton", "OPTIONS", 48f, OpenOptions);
            _mainButtons[2] = CreateButton(panelRect, "ControlsButton", "CONTROLS", -48f, OpenControls);
            if (_creditsUnlocked)
            {
                _mainButtons[3] = CreateButton(panelRect, "CreditsButton", "CREDITS", -144f, OpenCredits);
                _mainButtons[4] = CreateButton(panelRect, "QuitButton", "QUIT", -240f, QuitGame);
            }
            else
            {
                _mainButtons[3] = CreateButton(panelRect, "QuitButton", "QUIT", -144f, QuitGame);
            }
        }

        private void BuildControlsPanel(Transform parent)
        {
            _controlsPanel = CreateUiObject("ControlsOverlay", parent, typeof(RectTransform));
            RectTransform rootRect = (RectTransform)_controlsPanel.transform;
            Stretch(rootRect);

            GameObject dimmerGo = CreateUiObject("Dimmer", rootRect, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Stretch((RectTransform)dimmerGo.transform);
            Image dimmer = dimmerGo.GetComponent<Image>();
            dimmer.color = new Color(0f, 0f, 0f, 0.45f);
            dimmer.raycastTarget = true;

            GameObject windowGo = CreateUiObject("ControlsWindow", rootRect, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform windowRect = (RectTransform)windowGo.transform;
            SetCentered(windowRect, 0f, new Vector2(1240f, 760f));
            Image window = windowGo.GetComponent<Image>();
            window.color = WindowColor;
            window.raycastTarget = true;

            Text title = CreateText(windowRect, "Title", "CONTROLS", 40, TextAnchor.MiddleCenter);
            RectTransform titleRect = (RectTransform)title.transform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -28f);
            titleRect.sizeDelta = new Vector2(900f, 52f);
            title.fontStyle = FontStyle.Bold;

            CreateControlsColumn(windowRect, "OVERWORLD", OverworldControls, -310f);
            CreateControlsColumn(windowRect, "FIGHT", FightControls, 310f);

            Image backButton = CreateButton(windowRect, "BackButton", "BACK", -320f, CloseControls);
            ((RectTransform)backButton.transform).sizeDelta = new Vector2(360f, 72f);
            backButton.color = SelectedColor;

            _controlsPanel.SetActive(false);
        }

        private void CreateControlsColumn(RectTransform parent, string header, string lines, float x)
        {
            Text headerText = CreateText(parent, header + "Header", header, 30, TextAnchor.MiddleCenter);
            SetCentered((RectTransform)headerText.transform, 250f, new Vector2(520f, 46f));
            ((RectTransform)headerText.transform).anchoredPosition = new Vector2(x, 250f);
            headerText.fontStyle = FontStyle.Bold;
            headerText.color = SelectedColor;

            Text body = CreateText(parent, header + "Body", lines, 25, TextAnchor.UpperLeft);
            SetCentered((RectTransform)body.transform, 10f, new Vector2(520f, 420f));
            ((RectTransform)body.transform).anchoredPosition = new Vector2(x, 10f);
            body.lineSpacing = 1.4f;
        }

        private Image CreateButton(Transform parent, string name, string label, float y, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUiObject(name, parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            RectTransform rect = (RectTransform)go.transform;
            SetCentered(rect, y, new Vector2(420f, 72f));

            Image image = go.GetComponent<Image>();
            image.color = NormalColor;

            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                ClearSelection();
                onClick();
            });

            CreateText(rect, "Text", label, 28, TextAnchor.MiddleCenter);
            return image;
        }

        private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor alignment)
        {
            GameObject go = CreateUiObject(name, parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            Stretch((RectTransform)go.transform);

            Text text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static GameObject CreateUiObject(string name, Transform parent, params System.Type[] components)
        {
            GameObject go = new GameObject(name, components);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetCentered(RectTransform rect, float y, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
