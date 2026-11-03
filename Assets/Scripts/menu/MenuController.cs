using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class MenuController : MonoBehaviour
{
    [SerializeField] private FirstPersonController player;
    
    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject options;
    [SerializeField] private GameObject credits;
    [SerializeField] private GameObject gameOver;
    [SerializeField] private GameObject leaderBoard;
    [SerializeField] private GameObject pause;
    
    [SerializeField] private HudController hudController;
    [SerializeField] private GameObject highScoreField;

    [SerializeField] private TMP_Text leaderBoardText;
    
    private void Start() => EnterMainMenu();

    private void Update()
    {
        if (GameMaster.Instance.MenuOpen) return;

        if (Keyboard.current == null || Keyboard.current.escapeKey.wasPressedThisFrame) OpenPause();
    }

    private void SetGameRunning(bool running)
    {
        GameMaster.Instance.MenuOpen = !running;
        Time.timeScale = running ? 1f : 0f;
        
        if (running) FirstPersonController.CaptureCursor();
        else FirstPersonController.ReleaseCursor();
    }

    private void HideAll()
    {
        mainMenu.SetActive(false);
        options.SetActive(false);
        credits.SetActive(false);
        gameOver.SetActive(false);
        leaderBoard.SetActive(false);
        pause.SetActive(false);
    }

    private void ShowMenu(GameObject menu)
    {
        HideAll();
        menu.SetActive(true);
        SetGameRunning(false);
    }

    public void EnterGame()
    {
        HideAll();
        SetGameRunning(true);
    }

    public void ExitGame()
    {
        HideAll();
        Debug.Log("Exit Game");
    }

    public void EnterMainMenu()
    {
        ShowMenu(mainMenu);
        hudController.Reset();
    }

    public void EnterOptions() => ShowMenu(options);

    public void EnterCredits() => ShowMenu(credits);

    public void EnterGameOver()
    {
        highScoreField.SetActive(GameMaster.Instance.IsNewHighScore(hudController.hits));
        ShowMenu(gameOver);
    }

    public void EnterLeaderBoard()
    {;
        leaderBoardText.text = GameMaster.Instance.GetScoresString();
        ShowMenu(leaderBoard);
    }

    public void OpenPause() => ShowMenu(pause);

    public void ClosePause() => EnterGame();

    public void QuitGame()
    {
        player.ResetRun();
        EnterMainMenu();
    }

}
