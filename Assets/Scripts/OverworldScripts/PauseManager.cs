using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseManager : MonoBehaviour
{
    public static bool isPaused = false;
    public static float sceneLoadDelay = 0.3f;

    public GameObject pauseWindow;
    public Image[] menuButtons;
    public float delayBeforeSceneLoad = 0.3f; 

    int menuIndex = 0;

    Color normalColor = new Color(0.2f, 0.2f, 0.2f, 1);
    Color selectedColor = new Color(0.85f, 0.65f, 0.1f, 1);

    void Start()
    {
        isPaused = false;
        Time.timeScale = 1;
        pauseWindow.SetActive(false);
        sceneLoadDelay = delayBeforeSceneLoad; // passa il valore impostato nell'Inspector
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (!isPaused)
            {
                OpenPause();
            }
            else
            {
                ResumeGame();
            }
        }

        if (!isPaused) return;

        if (Input.GetKeyDown(KeyCode.W))
        {
            menuIndex--;
            if (menuIndex < 0) menuIndex = menuButtons.Length - 1;
            UpdateVisuals();
        }
        else if (Input.GetKeyDown(KeyCode.S))
        {
            menuIndex++;
            if (menuIndex >= menuButtons.Length) menuIndex = 0;
            UpdateVisuals();
        }

        if (Input.GetKeyDown(KeyCode.Return))
        {
            if (menuIndex == 0)
            {
                ResumeGame();
            }
            else if (menuIndex == 1)
            {
                Debug.Log("ritorno al menù principale");
                // Time.timeScale = 1;
                // isPaused = false;
                // SceneManager.LoadScene("MainMenu");
            }
        }
    }

    void OpenPause()
    {
        isPaused = true;
        menuIndex = 0;
        Time.timeScale = 0;
        pauseWindow.SetActive(true);
        UpdateVisuals();
    }

    void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1;
        pauseWindow.SetActive(false);
    }

    void UpdateVisuals()
    {
        for (int i = 0; i < menuButtons.Length; i++)
        {
            if (i == menuIndex)
                menuButtons[i].color = selectedColor;
            else
                menuButtons[i].color = normalColor;
        }
    }
}
