using System.Collections;
using TMPro;
using UnityEngine;

public class TimerScript : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI pauseTimerText;
    [SerializeField] private TextMeshProUGUI studyTmerText;

    [SerializeField] private float initialTimer = 0;
    [SerializeField] private GameObject[] arrows;
    [SerializeField] private GameObject timerButtons;
    [SerializeField] private float pauseTimer = 0f;
    [SerializeField] private GameObject pomodorosHandler;
    [SerializeField] private float transitionDelay = 1.5f;
    [SerializeField] private GameObject stopTimerDring;

    // Assign "PopupNewSession" from the Inspector. GameObject.Find can't see inactive
    // objects, and Start order between TimerScript and SessionHandler isn't guaranteed.
    [SerializeField] private GameObject popup;

    private float startInitTimer = 0f;
    private float startPauseTimer = 0f;

    private bool runningTimer = false;
    private bool state = true; // true --> work; false --> pause
    private bool isTransitioning = false;
    private static bool isPomoFinished = false;

    private AudioSource alarmSource;
    [SerializeField] private AudioClip timerEndClip;
    [SerializeField] private SessionHandler _sessionHandler;
    private bool alarmPlayed = false;

    // Last whole second shown on each label (-1 = force refresh).
    private int lastTimerSec = -1;
    private int lastStudySec = -1;
    private int lastPauseSec = -1;

    void Start()
    {
        startInitTimer = initialTimer;
        startPauseTimer = pauseTimer;
        alarmSource = this.GetComponent<AudioSource>();

        if (popup == null)
            Debug.LogError("[TimerScript] 'popup' is not assigned in the Inspector: the timer will not run.");
    }

    void Update()
    {
        if (popup == null)
            return;

        if (popup.activeSelf)
        {
            SetTimeLabel(studyTmerText, initialTimer, ref lastStudySec);
            SetTimeLabel(pauseTimerText, pauseTimer, ref lastPauseSec);
            return;
        }

        bool wasState = state;

        float currentTimer = wasState ? initialTimer : pauseTimer;
        currentTimer = ExpireTimer(currentTimer);

        if (wasState)
            initialTimer = currentTimer;
        else
            pauseTimer = currentTimer;

        SetTimeLabel(timerText, currentTimer, ref lastTimerSec);
    }

    // Rewrites the label only when the whole second changes (once per second,
    // instead of a string.Format allocation on every frame).
    private static void SetTimeLabel(TMP_Text label, float time, ref int lastSec)
    {
        int totalSeconds = Mathf.FloorToInt(time);
        if (totalSeconds == lastSec)
            return;

        lastSec = totalSeconds;
        label.text = string.Format("{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
    }

    private float ExpireTimer(float time)
    {
        if (runningTimer)
        {
            if (time > 0)
            {
                time -= Time.deltaTime;
                if (time < 0) time = 0;
            }
            else
            {
                if (state)
                {
                    pauseTimer = startPauseTimer;
                    state = false;
                }
                else
                {
                    initialTimer = startInitTimer;
                    state = true;
                }

                runningTimer = false;
                if (!alarmPlayed)
                    PlayAlarmLoop();
            }
        }
        return time;
    }

    private void PlayAlarmLoop()
    {
        if (!alarmSource.isPlaying && !alarmPlayed)
        {
            _sessionHandler.DeactivateHandlingButtons();
            stopTimerDring.SetActive(true);
            alarmSource.clip = timerEndClip;
            alarmSource.loop = true;
            alarmSource.Play();
            alarmPlayed = true;
        }
    }

    public void StratTimer()
    {
        runningTimer = true;
        arrows[0].gameObject.SetActive(false);
        arrows[1].gameObject.SetActive(false);
        pomodorosHandler.SetActive(false);
    }

    public void StopTimerSound()
    {
        if (alarmSource.isPlaying)
        {
            alarmPlayed = false;
            _sessionHandler.ActivateHandlingButtons();
            stopTimerDring.SetActive(false);
            alarmSource.clip = null;
            alarmSource.Stop();
            alarmSource.loop = false;
        }
    }

    public void PauseTimer()
    {
        runningTimer = false;
        arrows[0].gameObject.SetActive(true);
        arrows[1].gameObject.SetActive(true);
        pomodorosHandler.SetActive(true);
    }

    public void StopTimer()
    {
        initialTimer = startInitTimer;
        pauseTimer = startPauseTimer;
        runningTimer = false;
        state = true;
        isTransitioning = false;
        StopAllCoroutines();
        arrows[0].gameObject.SetActive(true);
        arrows[1].gameObject.SetActive(true);
    }

    public void ChooseTimer()
    {
        if (runningTimer)
            return;

        arrows[0].gameObject.SetActive(!arrows[0].gameObject.activeSelf);
        arrows[1].gameObject.SetActive(!arrows[1].gameObject.activeSelf);
    }

    public void DecreseTime(float time)
    {
        initialTimer -= time;
        if (initialTimer < 0) initialTimer = 0;
    }

    public void IncreseTimer(float time)
    {
        initialTimer += time;
    }

    public void DecreseStudyTime(float time)
    {
        initialTimer -= time;
        if (initialTimer < 0) initialTimer = 0;
    }

    public void IncreseStudyTimer(float time)
    {
        initialTimer += time;
    }

    public void DecresePauseTime(float time)
    {
        pauseTimer -= time;
        if (pauseTimer < 0) pauseTimer = 0;
    }

    public void IncresePauseTimer(float time)
    {
        pauseTimer += time;
    }

    public static bool IsPomoFinished() { return isPomoFinished; }
    public static void SetIsPomoFinished(bool finished) { isPomoFinished = finished; }
    public float GetCurrentTime() { return initialTimer; }
    public void SetCurrentTime(float time) { initialTimer = time; }
    public void SetPauseTime(float time) { pauseTimer = time; }

    public void Apply()
    {
        _sessionHandler.ActivateHandlingButtons();
        startInitTimer = initialTimer;
        startPauseTimer = pauseTimer;
        popup.SetActive(false);
    }

    public void Cancel()
    {
        popup.SetActive(false);
        _sessionHandler.QuitPopup();
    }

    public float GetPauseTimer() { return pauseTimer; }
    public float GetStudyDuration() { return startInitTimer; }
    public float GetPauseDuration() { return startPauseTimer; }
    public bool IsStudyPhase() { return state; }

    public void RestoreState(float studyDuration, float pauseDuration,
        float remainingStudy, float remainingPause, bool isStudyPhase)
    {
        startInitTimer = studyDuration;
        startPauseTimer = pauseDuration;
        initialTimer = remainingStudy;
        pauseTimer = remainingPause;
        state = isStudyPhase;
        runningTimer = false; // loaded in pause, the user presses start to resume
    }
}