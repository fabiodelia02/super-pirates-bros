using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Menu
{
    /// <summary>Pannello opzioni condiviso (risoluzione e volume generale) per menu principale e pausa.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class OptionsMenu : MonoBehaviour
    {
        public static OptionsMenu Instance { get; private set; }
        public static bool AnyOpen => Instance != null && Instance.IsOpen;

        public bool IsOpen { get; private set; }

        private const string VolumeKey = "settings.masterVolume";
        private const string ResolutionWidthKey = "settings.resolutionWidth";
        private const string ResolutionHeightKey = "settings.resolutionHeight";

        private static readonly Color NormalColor = new Color(0.2f, 0.2f, 0.2f, 1f);
        private static readonly Color SelectedColor = new Color(0.85f, 0.65f, 0.1f, 1f);
        private static readonly Color WindowColor = new Color(0.32f, 0.307f, 0.307f, 0.86f);

        private static readonly Vector2Int[] AvailableResolutions =
        {
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440),
            new Vector2Int(3840, 2160)
        };
        private static readonly Vector2Int DefaultResolution = new Vector2Int(1920, 1080);

        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();
        private readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();
        private readonly Image[] _rows = new Image[3];

        private Image[] _resolutionButtons;
        private GameObject _canvasRoot;
        private GameObject _optionsPanel;
        private GameObject _resolutionPanel;
        private Image _resolutionRow;
        private Image _volumeRow;
        private Image _backButton;
        private Text _resolutionValue;
        private Text _volumeValue;
        private Slider _volumeSlider;

        private int _rowIndex;
        private int _pickerIndex;
        private bool _pickerOpen;
        private bool _syncingSlider;
        private float _volume = 1f;
        private int _resolutionIndex;
        private Vector3 _lastMousePosition;

        public static OptionsMenu Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OptionsMenu");
            return go.AddComponent<OptionsMenu>();
        }

        /// <summary>Applica risoluzione e volume salvati (o i valori predefiniti).</summary>
        public static void ApplySavedSettings()
        {
            float volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            AudioListener.volume = volume;

            int width = PlayerPrefs.GetInt(ResolutionWidthKey, 0);
            int height = PlayerPrefs.GetInt(ResolutionHeightKey, 0);
            Vector2Int res = width > 0 && height > 0 ? new Vector2Int(width, height) : DefaultResolution;
            Screen.SetResolution(res.x, res.y, Screen.fullScreenMode);
        }

        private void Awake()
        {
            Instance = this;
            LoadSettings();
            Build();
            SyncUi();
            _canvasRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            if (IsOpen) return;

            _pickerOpen = false;
            _rowIndex = 0;
            _resolutionPanel.SetActive(false);
            _optionsPanel.SetActive(true);
            _canvasRoot.SetActive(true);
            IsOpen = true;

            ClearSelection();
            SyncUi();
            UpdateRowVisuals();
        }

        public void Close()
        {
            if (!IsOpen) return;

            IsOpen = false;
            _pickerOpen = false;
            _canvasRoot.SetActive(false);
            ClearSelection();
            PlayerPrefs.Save();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (_pickerOpen)
            {
                ApplyHover(_resolutionButtons, ref _pickerIndex, UpdatePickerVisuals);
                UpdatePickerInput();
            }
            else
            {
                ApplyHover(_rows, ref _rowIndex, UpdateRowVisuals);
                UpdateOptionsInput();
            }
        }

        private void UpdatePickerInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseResolutionPicker();
                return;
            }

            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                _pickerIndex = (_pickerIndex - 1 + _resolutionButtons.Length) % _resolutionButtons.Length;
                UpdatePickerVisuals();
            }
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                _pickerIndex = (_pickerIndex + 1) % _resolutionButtons.Length;
                UpdatePickerVisuals();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                SelectResolution(_pickerIndex);
        }

        private void UpdateOptionsInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                _rowIndex = (_rowIndex - 1 + _rows.Length) % _rows.Length;
                UpdateRowVisuals();
            }
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                _rowIndex = (_rowIndex + 1) % _rows.Length;
                UpdateRowVisuals();
            }

            float delta = 0f;
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) delta = -1f;
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) delta = 1f;

            if (delta != 0f && _rowIndex == 1)
                SetVolume(_volume + delta * 0.05f);

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (_rowIndex == 0) OpenResolutionPicker();
                else if (_rowIndex == 2) Close();
            }
        }

        /// <summary>Sposta la selezione sul bottone sotto il cursore quando il mouse si muove.</summary>
        private void ApplyHover(Image[] buttons, ref int index, System.Action updateVisuals)
        {
            Vector3 mousePosition = Input.mousePosition;
            if (mousePosition == _lastMousePosition) return;
            _lastMousePosition = mousePosition;

            GameObject hovered = RaycastUi();
            if (hovered == null) return;

            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i].gameObject == hovered)
                {
                    if (index != i)
                    {
                        index = i;
                        updateVisuals();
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

        private void OnResolutionRowClicked()
        {
            _rowIndex = 0;
            UpdateRowVisuals();
            OpenResolutionPicker();
        }

        private void OnVolumeRowClicked()
        {
            _rowIndex = 1;
            UpdateRowVisuals();
        }

        private void OpenResolutionPicker()
        {
            ClearSelection();
            _pickerOpen = true;
            _pickerIndex = Mathf.Clamp(_resolutionIndex, 0, _resolutions.Count - 1);
            _optionsPanel.SetActive(false);
            _resolutionPanel.SetActive(true);
            UpdatePickerVisuals();
        }

        private void CloseResolutionPicker()
        {
            ClearSelection();
            _pickerOpen = false;
            _resolutionPanel.SetActive(false);
            _optionsPanel.SetActive(true);
            UpdateRowVisuals();
        }

        private void SelectResolution(int index)
        {
            if (index < 0 || index >= _resolutions.Count) return;

            _resolutionIndex = index;
            Vector2Int res = _resolutions[index];

            Screen.SetResolution(res.x, res.y, Screen.fullScreenMode);
            PlayerPrefs.SetInt(ResolutionWidthKey, res.x);
            PlayerPrefs.SetInt(ResolutionHeightKey, res.y);
            PlayerPrefs.Save();

            if (_resolutionValue != null) _resolutionValue.text = res.x + " x " + res.y;
            CloseResolutionPicker();
        }

        private void OnVolumeSliderChanged(float value)
        {
            if (_syncingSlider) return;
            SetVolume(value);
        }

        private void SetVolume(float value)
        {
            _volume = Mathf.Clamp01(value);
            AudioListener.volume = _volume;
            PlayerPrefs.SetFloat(VolumeKey, _volume);

            if (_volumeSlider != null && !Mathf.Approximately(_volumeSlider.value, _volume))
            {
                _syncingSlider = true;
                _volumeSlider.value = _volume;
                _syncingSlider = false;
            }

            if (_volumeValue != null) _volumeValue.text = Mathf.RoundToInt(_volume * 100f) + "%";
        }

        private void LoadSettings()
        {
            _volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            AudioListener.volume = _volume;

            _resolutions.Clear();
            _resolutions.AddRange(AvailableResolutions);

            int width = PlayerPrefs.GetInt(ResolutionWidthKey, 0);
            int height = PlayerPrefs.GetInt(ResolutionHeightKey, 0);
            Vector2Int saved = new Vector2Int(width, height);
            if (width > 0 && height > 0 && !_resolutions.Contains(saved))
                _resolutions.Add(saved);

            _resolutionIndex = _resolutions.IndexOf(saved);
            if (_resolutionIndex < 0) _resolutionIndex = _resolutions.IndexOf(DefaultResolution);
        }

        private void SyncUi()
        {
            if (_volumeSlider != null)
            {
                _syncingSlider = true;
                _volumeSlider.value = _volume;
                _syncingSlider = false;
            }

            if (_resolutionValue != null && _resolutionIndex >= 0 && _resolutionIndex < _resolutions.Count)
            {
                Vector2Int res = _resolutions[_resolutionIndex];
                _resolutionValue.text = res.x + " x " + res.y;
            }

            if (_volumeValue != null)
                _volumeValue.text = Mathf.RoundToInt(_volume * 100f) + "%";
        }

        private void UpdateRowVisuals()
        {
            _resolutionRow.color = _rowIndex == 0 ? SelectedColor : NormalColor;
            _volumeRow.color = _rowIndex == 1 ? SelectedColor : NormalColor;
            _backButton.color = _rowIndex == 2 ? SelectedColor : NormalColor;
        }

        private void UpdatePickerVisuals()
        {
            for (int i = 0; i < _resolutionButtons.Length; i++)
                _resolutionButtons[i].color = i == _pickerIndex ? SelectedColor : NormalColor;
        }

        private static void ClearSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Build()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            _canvasRoot = CreateUiObject("OptionsCanvas", transform, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

            Canvas canvas = _canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;

            CanvasScaler scaler = _canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject dimmerGo = CreateUiObject("Dimmer", _canvasRoot.transform, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Stretch((RectTransform)dimmerGo.transform);
            Image dimmer = dimmerGo.GetComponent<Image>();
            dimmer.color = new Color(0f, 0f, 0f, 0.45f);
            dimmer.raycastTarget = true;

            BuildOptionsPanel(_canvasRoot.transform);
            BuildResolutionPanel(_canvasRoot.transform);
        }

        private void BuildOptionsPanel(Transform parent)
        {
            GameObject panelGo = CreateUiObject("OptionsPanel", parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform panelRect = (RectTransform)panelGo.transform;
            SetCentered(panelRect, 0f, new Vector2(760f, 520f));
            Image window = panelGo.GetComponent<Image>();
            window.color = WindowColor;
            window.raycastTarget = true;
            _optionsPanel = panelGo;

            Text title = CreateText(panelRect, "Title", "OPTIONS", 34, TextAnchor.MiddleCenter);
            RectTransform titleRect = (RectTransform)title.transform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -28f);
            titleRect.sizeDelta = new Vector2(-48f, 44f);
            title.fontStyle = FontStyle.Bold;

            _resolutionRow = CreateRow(panelRect, "ResolutionRow", 120f, new Vector2(680f, 68f), "RESOLUTION", 68f, out _resolutionValue, OnResolutionRowClicked);
            _volumeRow = CreateRow(panelRect, "VolumeRow", 10f, new Vector2(680f, 92f), "MASTER VOLUME", 44f, out _volumeValue, OnVolumeRowClicked);
            _volumeSlider = CreateSlider(_volumeRow.transform);

            _backButton = CreateButton(panelRect, "BackButton", "BACK", -170f, new Vector2(420f, 72f), 28, Close);
            _rows[0] = _resolutionRow;
            _rows[1] = _volumeRow;
            _rows[2] = _backButton;
        }

        private void BuildResolutionPanel(Transform parent)
        {
            float panelHeight = _resolutions.Count * 64f + 88f;
            GameObject panelGo = CreateUiObject("ResolutionPanel", parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform panelRect = (RectTransform)panelGo.transform;
            SetCentered(panelRect, 0f, new Vector2(560f, panelHeight));
            Image window = panelGo.GetComponent<Image>();
            window.color = WindowColor;
            window.raycastTarget = true;
            _resolutionPanel = panelGo;

            Text title = CreateText(panelRect, "Title", "RESOLUTION", 30, TextAnchor.MiddleCenter);
            RectTransform titleRect = (RectTransform)title.transform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -20f);
            titleRect.sizeDelta = new Vector2(-48f, 44f);
            title.fontStyle = FontStyle.Bold;

            _resolutionButtons = new Image[_resolutions.Count];
            float firstY = panelHeight / 2f - 101f;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                int index = i;
                Vector2Int res = _resolutions[i];
                string label = res.x + " x " + res.y;
                if (res == DefaultResolution) label += "  (RECOMMENDED)";
                _resolutionButtons[i] = CreateButton(panelRect, "Resolution_" + res.x + "x" + res.y, label, firstY - i * 64f, new Vector2(480f, 54f), 22, () => SelectResolution(index));
            }

            panelGo.SetActive(false);
        }

        private Image CreateRow(Transform parent, string name, float y, Vector2 size, string label, float labelHeight, out Text valueText, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUiObject(name, parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            RectTransform rect = (RectTransform)go.transform;
            SetCentered(rect, y, size);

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

            Text labelText = CreateRowText(rect, label, labelHeight, TextAnchor.MiddleLeft);
            labelText.name = "Label";
            valueText = CreateRowText(rect, string.Empty, labelHeight, TextAnchor.MiddleRight);
            valueText.name = "Value";
            return image;
        }

        private Text CreateRowText(RectTransform row, string content, float height, TextAnchor alignment)
        {
            GameObject go = CreateUiObject("Text", row, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(-48f, height);

            Text text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private Slider CreateSlider(Transform parent)
        {
            GameObject sliderGo = CreateUiObject("VolumeSlider", parent, typeof(RectTransform), typeof(Slider));
            RectTransform rect = (RectTransform)sliderGo.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(24f, 10f);
            rect.offsetMax = new Vector2(-24f, 42f);

            GameObject trackGo = CreateUiObject("Background", rect, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform trackRect = (RectTransform)trackGo.transform;
            trackRect.anchorMin = new Vector2(0f, 0.3f);
            trackRect.anchorMax = new Vector2(1f, 0.7f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;
            Image trackImage = trackGo.GetComponent<Image>();
            trackImage.color = new Color(0.14f, 0.14f, 0.14f, 1f);

            GameObject fillAreaGo = CreateUiObject("Fill Area", rect, typeof(RectTransform));
            RectTransform fillAreaRect = (RectTransform)fillAreaGo.transform;
            fillAreaRect.anchorMin = new Vector2(0f, 0.3f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.7f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;

            GameObject fillGo = CreateUiObject("Fill", fillAreaRect, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform fillRect = (RectTransform)fillGo.transform;
            Stretch(fillRect);
            Image fillImage = fillGo.GetComponent<Image>();
            fillImage.color = SelectedColor;
            fillImage.raycastTarget = false;

            GameObject handleAreaGo = CreateUiObject("Handle Slide Area", rect, typeof(RectTransform));
            RectTransform handleAreaRect = (RectTransform)handleAreaGo.transform;
            Stretch(handleAreaRect, 10f, 0f, 10f, 0f);

            GameObject handleGo = CreateUiObject("Handle", handleAreaRect, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform handleRect = (RectTransform)handleGo.transform;
            handleRect.anchorMin = new Vector2(0.5f, 0f);
            handleRect.anchorMax = new Vector2(0.5f, 1f);
            handleRect.sizeDelta = new Vector2(20f, 0f);
            Image handleImage = handleGo.GetComponent<Image>();
            handleImage.color = Color.white;

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.onValueChanged.AddListener(OnVolumeSliderChanged);
            return slider;
        }

        private Image CreateButton(Transform parent, string name, string label, float y, Vector2 size, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUiObject(name, parent, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            RectTransform rect = (RectTransform)go.transform;
            SetCentered(rect, y, size);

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

            CreateText(rect, "Text", label, fontSize, TextAnchor.MiddleCenter);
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
