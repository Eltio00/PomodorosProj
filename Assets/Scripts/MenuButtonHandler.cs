using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuButtonHandler : MonoBehaviour
{
    [SerializeField] private SavingManager savingManager;
    [SerializeField] private PoikiManager poikiManager;
    [SerializeField] private TimerScript pomodoroTimer;
    [SerializeField] private SessionHandler sessionHandler;
    [SerializeField] private ToDosScript toDosHandler;
    [SerializeField] private SceneHandler sceneHandler;
    
    [SerializeField] private GameObject menuButton;
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject creditsPanel;

    [SerializeField] private GameObject loadPopup;
    [SerializeField] private TMP_InputField saveNameInput; // optional

    private static string pendingLoadId;

    void Start()
    {
        
        if (!string.IsNullOrEmpty(pendingLoadId))
        {
            Data data = savingManager.Load(pendingLoadId);
            pendingLoadId = null;
            if (data != null) StartCoroutine(ApplyWhenReady(data));
        }
        loadPopup.SetActive(false);
    }

    public void SaveSession()
    {
        Data data = new Data
        {
            saveName = saveNameInput != null ? saveNameInput.text : null,
            sceneName = SceneManager.GetActiveScene().name,
            time = pomodoroTimer.GetCurrentTime(),
            pause = pomodoroTimer.GetPauseTimer(),
            studyDuration = pomodoroTimer.GetStudyDuration(),
            pauseDuration = pomodoroTimer.GetPauseDuration(),
            isStudyPhase = pomodoroTimer.IsStudyPhase(),
            pomodoros = SessionHandler.GetPomodorosCounter(),
            toDos = toDosHandler.GetCurrentToDos(),
            poikiConversation = poikiManager.GetConversationHistory()
        };

        string id = savingManager.Save(data);
        Debug.Log(id != null ? $"Session saved ({id})." : "Save failed.");
    }

    public void LoadSession(string saveId)
    {
        Data data = savingManager.Load(saveId);
        if (data == null) return;

        if (data.sceneName != SceneManager.GetActiveScene().name)
        {
            pendingLoadId = saveId;
            SceneManager.LoadScene(data.sceneName);
            return;
        }

        StartCoroutine(ApplyWhenReady(data));
    }

    private IEnumerator ApplyWhenReady(Data data)
    {
        yield return new WaitUntil(() => poikiManager.IsModelReady);

        toDosHandler.LoadToDos(data.toDos);
        pomodoroTimer.RestoreState(data.studyDuration, data.pauseDuration,
                                   data.time, data.pause, data.isStudyPhase);
        sessionHandler.SetPomodorosCounter(data.pomodoros);
        poikiManager.RestoreConversationHistory(data.poikiConversation);

        Debug.Log($"Session '{data.saveName}' restored.");
    }
    
    public void OpenLoadDialog()
    {
        loadPopup.SetActive(true);
    }
    public void CloseLoadDialog()
    {
        loadPopup.SetActive(false);
    }

    /*private void RestoreSessionData()
    {
        List<ToDos> savedToDos = savingManager.GetToDos();
        float savedTime = savingManager.GetTime();
        float savedPause = savingManager.GetPause();
        int savedPomodoros = savingManager.GetPomodoros();
        List<ChatMessageData> savedConversation = savingManager.GetPoikiConversation();

        if (savedToDos != null)
            toDosHandler.LoadToDos(savedToDos);

        if (savedTime >= 0)
            pomodoroTimer.SetCurrentTime(savedTime);
        else
            pomodoroTimer.SetCurrentTime(5f);

        if (savedPause >= 0)
            pomodoroTimer.SetPauseTime(savedPause);
        else
            pomodoroTimer.SetPauseTime(5f);
        
        
        if (savedPomodoros >= 0)
            sessionHandler.SetPomodorosCounter(savedPomodoros);

        poikiManager.RestoreConversationHistory(savedConversation);

        Debug.Log("Session restored successfully.");
    }*/

    public void OpenMenu()
    {
        menuButton.SetActive(false);
        menuPanel.SetActive(true);
    }

    public void CloseMenu()
    {
        menuPanel.SetActive(false);
        menuButton.SetActive(true);
    }

    public void OpenCredits()
    {
        creditsPanel.SetActive(true);   
    }
    public void CloseCredits()
    {
        creditsPanel.SetActive(false);
    }
}