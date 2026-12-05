using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Manages the flow between the Main Menu, Game, and Pause Menu.
///
/// Setup:
/// 1. Create TWO separate Canvas Panels in your scene (or two scenes):
///    - "MainMenuPanel": Contains Start, Options, Quit buttons.
///    - "PauseMenuPanel": Contains Resume, Restart, Main Menu, Quit buttons.
/// 2. Add this script to an empty GameObject named "GameManager".
/// 3. Drag the Panels and Buttons into the slots below.
/// 4. Set "GameSceneName" to your actual game level name.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Panels")]
    [Tooltip("The Main Menu panel (visible at start).")]
    public GameObject mainMenuPanel;

    [Tooltip("The Pause Menu panel (visible when paused).")]
    public GameObject pauseMenuPanel;

    [Header("Buttons (Main Menu)")]
    public Button btnStartGame;
    public Button btnQuitApp;

    [Header("Buttons (Pause Menu)")]
    public Button btnResume;
    public Button btnRestart;
    public Button btnToMainMenu;

    [Header("Settings")]
    public string gameSceneName = "Level1"; // Change this to your scene name
    public KeyCode pauseKey = KeyCode.Escape;

    private void Awake()
    {
        // Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        //DontDestroyOnLoad(gameObject); // Persist across scene loads
    }

    private void Start()
    {
        // Hook up buttons if not assigned in Inspector
        if (btnStartGame != null) btnStartGame.onClick.AddListener(LoadGameScene);
        if (btnQuitApp != null) btnQuitApp.onClick.AddListener(QuitApplication);
        if (btnResume != null) btnResume.onClick.AddListener(ResumeGame);
        if (btnRestart != null) btnRestart.onClick.AddListener(RestartGame);
        if (btnToMainMenu != null) btnToMainMenu.onClick.AddListener(GoToMainMenu);

        // Initial State: Show Main Menu, Hide Pause Menu
        // Assumes we are starting in the MainMenu scene or a scene with the menu visible.
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        // Only check for pause if we are NOT already showing the main menu
        // (Assuming Main Menu is only shown at start or via explicit button)
        if (mainMenuPanel.activeSelf) return;

        if (Input.GetKeyDown(pauseKey))
        {
            TogglePause();
        }
    }

    // ================= MAIN MENU ACTIONS =================

    /// <summary>Loads the actual game scene.</summary>
    public void LoadGameScene()
    {
        SceneManager.LoadScene(gameSceneName);
        // Ensure time is running
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>Quits the application.</summary>
    public void QuitApplication()
    {
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #else
        Application.Quit();
        #endif
    }

    // ================= PAUSE MENU ACTIONS =================

    /// <summary>Toggles the pause state.</summary>
    public void TogglePause()
    {
        bool isPaused = pauseMenuPanel.activeSelf;

        if (isPaused)
        {
            ResumeGame();
        }
        else
        {
            PauseGame();
        }
    }

    /// <summary>Hides pause menu, resumes game.</summary>
    public void ResumeGame()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>Shows pause menu, freezes game.</summary>
    public void PauseGame()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
        Time.timeScale = 0f; // Freeze physics/logic
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Auto-focus first button for keyboard nav
        if (btnResume != null)
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(btnResume.gameObject);
    }

    /// <summary>Restarts the current scene.</summary>
    public void RestartGame()
    {
        Time.timeScale = 1f; // Unfreeze before reload
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>Returns to the Main Menu (Reloads the menu scene).</summary>
    public void GoToMainMenu()
    {
        // Assuming the Main Menu is in a scene named "MainMenu"
        // Or simply reload the first scene (index 0) if that's your menu
        int menuSceneIndex = 0;

        // Optional: Find the scene named "MainMenu" dynamically
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (path.Contains("MainMenu"))
            {
                menuSceneIndex = i;
                break;
            }
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneIndex);
    }
}
