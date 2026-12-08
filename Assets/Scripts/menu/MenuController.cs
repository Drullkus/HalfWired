using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <remarks>Written by Claude Code; conversation transcript: <c>llm/transcripts/transcript_2026-11-03_09-17_947466ec-4ff3-4e0f-ba6e-e16d37978d59.md</c>.</remarks>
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

    [SerializeField] private Button resumeButton;
    [SerializeField] private float resumeDelayAfterLockLoss = 1f;

    // Stays false until the browser grants the lock after Start or Resume.
    private bool lockAcquired;
    private float resumeEnableTime;

    private void Start() => EnterMainMenu();

    private void Update()
    {
        if (GameMaster.Instance.MenuOpen)
        {
            if (!resumeButton.interactable && Time.unscaledTime >= resumeEnableTime) resumeButton.interactable = true;
            return;
        }

        if (CursorLock.IsLocked) lockAcquired = true;
        else if (lockAcquired)
        {
            OpenPauseAfterLockLoss();
            return;
        }

        if (Keyboard.current == null || Keyboard.current.escapeKey.wasPressedThisFrame) OpenPause();
    }

    private void OpenPauseAfterLockLoss()
    {
        OpenPause();
        resumeButton.interactable = false;
        resumeEnableTime = Time.unscaledTime + resumeDelayAfterLockLoss;
    }

    private void SetGameRunning(bool running)
    {
        GameMaster.Instance.MenuOpen = !running;
        Time.timeScale = running ? 1f : 0f;
        
        if (running) CursorLock.Capture();
        else CursorLock.Release();

        player.SetInputEnabled(running);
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
        lockAcquired = false;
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
