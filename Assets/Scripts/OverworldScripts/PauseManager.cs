using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseManager : MonoBehaviour
{
    public static bool isPaused = false;

    public GameObject pauseWindow;
    public GameObject mainButtonsPanel;
    public GameObject inventoryPanel;

    public Image[] menuButtons;
    public Image[] slotBackgrounds;
    public Text[] slotTexts;

    int menuIndex = 0;
    bool isInInventory = false;

    int rows = 4;
    int cols = 3;
    string[,] itemNames = new string[4, 3];
    int[,] itemCounts = new int[4, 3];

    int currentRow = 0;
    int currentCol = 0;

    Color normalColor = new Color(0.2f, 0.2f, 0.2f, 1);
    Color selectedColor = new Color(0.85f, 0.65f, 0.1f, 1);

    void Start()
    {
        pauseWindow.SetActive(false);
        inventoryPanel.SetActive(false);

        AddItem("Pozione");
        AddItem("Pozione");
        AddItem("Spada");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (!isPaused)
            {
                OpenPause();
            }
            else if (isInInventory)
            {
                // chiude l'inventario e fa riapparire i 3 pulsanti al centro
                isInInventory = false;
                inventoryPanel.SetActive(false);
                mainButtonsPanel.SetActive(true);
                UpdateVisuals();
            }
            else
            {
                ResumeGame();
            }
        }

        if (!isPaused) return;

        if (!isInInventory)
        {
            HandlePauseMenu();
        }
        else
        {
            HandleInventoryMenu();
        }
    }

    void HandlePauseMenu()
    {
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
                // toglie i 3 pulsanti e mostra l'inventario al loro posto
                isInInventory = true;
                mainButtonsPanel.SetActive(false);
                inventoryPanel.SetActive(true);
                currentRow = 0;
                currentCol = 0;
                UpdateVisuals();
            }
            else if (menuIndex == 2)
            {
                Debug.Log("ritorno al menù principale");
                // Time.timeScale = 1;
                // isPaused = false;
                // SceneManager.LoadScene("MainMenu");
            }
        }
    }

    void HandleInventoryMenu()
    {
        if (Input.GetKeyDown(KeyCode.W))
        {
            currentRow--;
            if (currentRow < 0) currentRow = rows - 1;
            UpdateVisuals();
        }
        else if (Input.GetKeyDown(KeyCode.S))
        {
            currentRow++;
            if (currentRow >= rows) currentRow = 0;
            UpdateVisuals();
        }
        else if (Input.GetKeyDown(KeyCode.A))
        {
            currentCol--;
            if (currentCol < 0) currentCol = cols - 1;
            UpdateVisuals();
        }
        else if (Input.GetKeyDown(KeyCode.D))
        {
            currentCol++;
            if (currentCol >= cols) currentCol = 0;
            UpdateVisuals();
        }
    }

    public void AddItem(string newItem)
    {
        for (int c = 0; c < cols; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                if (itemNames[r, c] == newItem)
                {
                    itemCounts[r, c]++;
                    RefreshInventoryUI();
                    return;
                }
            }
        }

        for (int c = 0; c < cols; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                if (string.IsNullOrEmpty(itemNames[r, c]))
                {
                    itemNames[r, c] = newItem;
                    itemCounts[r, c] = 1;
                    RefreshInventoryUI();
                    return;
                }
            }
        }
    }

    void OpenPause()
    {
        isPaused = true;
        isInInventory = false;
        menuIndex = 0;
        Time.timeScale = 0;
        pauseWindow.SetActive(true);
        mainButtonsPanel.SetActive(true);
        inventoryPanel.SetActive(false);
        UpdateVisuals();
    }

    void ResumeGame()
    {
        isPaused = false;
        isInInventory = false;
        Time.timeScale = 1;
        pauseWindow.SetActive(false);
        mainButtonsPanel.SetActive(false);
        inventoryPanel.SetActive(false);
    }

    void UpdateVisuals()
    {
        for (int i = 0; i < menuButtons.Length; i++)
        {
            if (!isInInventory && i == menuIndex)
                menuButtons[i].color = selectedColor;
            else
                menuButtons[i].color = normalColor;
        }

        for (int c = 0; c < cols; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                int flatIndex = c * rows + r;
                if (isInInventory && r == currentRow && c == currentCol)
                    slotBackgrounds[flatIndex].color = selectedColor;
                else
                    slotBackgrounds[flatIndex].color = normalColor;
            }
        }
    }

    void RefreshInventoryUI()
    {
        for (int c = 0; c < cols; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                int flatIndex = c * rows + r;
                if (string.IsNullOrEmpty(itemNames[r, c]))
                {
                    slotTexts[flatIndex].text = "";
                }
                else
                {
                    slotTexts[flatIndex].text = itemNames[r, c] + " x" + itemCounts[r, c];
                }
            }
        }
    }
}
