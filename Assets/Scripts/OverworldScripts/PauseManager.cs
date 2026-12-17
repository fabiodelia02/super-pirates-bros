using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class PauseManager : MonoBehaviour
{
    public static bool isPaused = false;
    public static float sceneLoadDelay = 0.3f;

    /// <summary>Vero nel frame in cui il menu di pausa apre, chiude o e' aperto: gli altri menu ignorano l'input.</summary>
    public static bool BlockInputThisFrame { get; private set; }

    public GameObject pauseWindow;
    public Image[] menuButtons;
    public float delayBeforeSceneLoad = 0.3f;

    const string MainMenuSceneName = "MainMenù";

    Image[] _buttons;
    int menuIndex = 0;
    Vector3 _lastMousePosition;
    readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();

    Color normalColor = new Color(0.2f, 0.2f, 0.2f, 1);
    Color selectedColor = new Color(0.85f, 0.65f, 0.1f, 1);

    void Start()
    {
        isPaused = false;
        Time.timeScale = 1;
        AudioListener.pause = false;
        pauseWindow.SetActive(false);
        sceneLoadDelay = delayBeforeSceneLoad; // passa il valore impostato nell'Inspector

        SetupPauseMenu();
    }

    void SetupPauseMenu()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(transform, false);
        }

        Canvas canvas = pauseWindow.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null)
            canvas.gameObject.AddComponent<GraphicRaycaster>();

        Transform resumeTf = FindChildRecursive(pauseWindow.transform, "Resume_button");
        Transform exitTf = FindChildRecursive(pauseWindow.transform, "Exit_button");

        if (resumeTf == null && menuButtons != null && menuButtons.Length > 0 && menuButtons[0] != null)
            resumeTf = menuButtons[0].transform;
        if (exitTf == null && menuButtons != null && menuButtons.Length > 1 && menuButtons[1] != null)
            exitTf = menuButtons[1].transform;

        if (resumeTf == null || exitTf == null)
        {
            Debug.LogWarning("[Pause] Bottoni di pausa non trovati nella scena.");
            _buttons = menuButtons;
            return;
        }

        // Il bottone Exit diventa Return to menu.
        exitTf.name = "ReturnToMenu_button";
        SetButtonLabel(exitTf, "RETURN TO MENU");

        Transform optionsTf = Instantiate(resumeTf.gameObject, exitTf.parent).transform;
        optionsTf.name = "Options_button";
        SetButtonLabel(optionsTf, "OPTIONS");

        PositionButton(resumeTf, 80f);
        PositionButton(optionsTf, 0f);
        PositionButton(exitTf, -80f);

        Button resumeButton = PrepareButton(resumeTf);
        Button optionsButton = PrepareButton(optionsTf);
        Button returnButton = PrepareButton(exitTf);

        resumeButton.onClick.AddListener(() => { ClearSelection(); ResumeGame(); });
        optionsButton.onClick.AddListener(() => { ClearSelection(); OpenOptions(); });
        returnButton.onClick.AddListener(() => { ClearSelection(); ReturnToMenu(); });

        _buttons = new Image[]
        {
            resumeTf.GetComponent<Image>(),
            optionsTf.GetComponent<Image>(),
            exitTf.GetComponent<Image>()
        };
        menuButtons = _buttons;
    }

    void Update()
    {
        if (Rpg.Combat.DefeatMenu.IsOpen || Rpg.Menu.OptionsMenu.AnyOpen)
        {
            BlockInputThisFrame = true;
            return;
        }

        BlockInputThisFrame = isPaused;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            BlockInputThisFrame = true;
            if (!isPaused)
            {
                OpenPause();
            }
            else
            {
                ResumeGame();
            }
            return;
        }

        if (!isPaused) return;
        if (_buttons == null || _buttons.Length == 0) return;

        UpdateHover();

        if (Input.GetKeyDown(KeyCode.W))
        {
            menuIndex--;
            if (menuIndex < 0) menuIndex = _buttons.Length - 1;
            UpdateVisuals();
        }
        else if (Input.GetKeyDown(KeyCode.S))
        {
            menuIndex++;
            if (menuIndex >= _buttons.Length) menuIndex = 0;
            UpdateVisuals();
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (menuIndex == 0) ResumeGame();
            else if (menuIndex == 1) OpenOptions();
            else ReturnToMenu();
        }
    }

    /// <summary>Sposta la selezione sul bottone sotto il cursore quando il mouse si muove.</summary>
    void UpdateHover()
    {
        Vector3 mousePosition = Input.mousePosition;
        if (mousePosition == _lastMousePosition) return;
        _lastMousePosition = mousePosition;

        if (EventSystem.current == null) return;

        _raycastResults.Clear();
        PointerEventData data = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
        EventSystem.current.RaycastAll(data, _raycastResults);
        if (_raycastResults.Count == 0) return;

        GameObject hovered = _raycastResults[0].gameObject;
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i] != null && _buttons[i].gameObject == hovered)
            {
                if (menuIndex != i)
                {
                    menuIndex = i;
                    UpdateVisuals();
                }
                return;
            }
        }
    }

    void OpenPause()
    {
        isPaused = true;
        menuIndex = 0;
        Time.timeScale = 0;
        AudioListener.pause = true;
        pauseWindow.SetActive(true);
        UpdateVisuals();
    }

    void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1;
        AudioListener.pause = false;
        pauseWindow.SetActive(false);
    }

    void OpenOptions()
    {
        ClearSelection();
        Rpg.Menu.OptionsMenu.Ensure().Open();
    }

    void ReturnToMenu()
    {
        Debug.Log("[Pause] Ritorno al menù principale.");
        isPaused = false;
        Time.timeScale = 1;
        AudioListener.pause = false;
        pauseWindow.SetActive(false);
        PlayerPrefs.Save();
        SceneManager.LoadScene(MainMenuSceneName);
    }

    void UpdateVisuals()
    {
        if (_buttons == null) return;

        for (int i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i] == null) continue;
            _buttons[i].color = i == menuIndex ? selectedColor : normalColor;
        }
    }

    static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    static Button PrepareButton(Transform buttonTf)
    {
        foreach (Text text in buttonTf.GetComponentsInChildren<Text>(true))
            text.raycastTarget = false;

        Image image = buttonTf.GetComponent<Image>();
        Button button = buttonTf.GetComponent<Button>();
        if (button == null) button = buttonTf.gameObject.AddComponent<Button>();

        button.onClick.RemoveAllListeners();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    static void PositionButton(Transform buttonTf, float y)
    {
        RectTransform rect = (RectTransform)buttonTf;
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(280f, 60f);
    }

    static void SetButtonLabel(Transform buttonTf, string label)
    {
        Text text = buttonTf.GetComponentInChildren<Text>(true);
        if (text != null) text.text = label;
    }

    static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursive(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
