using System;
using System.Collections;
using SpartaPlanet.Combat;
using SpartaPlanet.World;
using UnityEngine;

public enum GameFlowState
{
    Title, Loading, Playing, Travelling, Defeat, TravelConfirmation, RestartConfirmation, ExitConfirmation
}

/// <summary>Owns session entry and screen transitions. SaveManager alone owns persistent data.</summary>
[DefaultExecutionOrder(-250), DisallowMultipleComponent]
public sealed class GameFlowManager : MonoBehaviour
{
    public static GameFlowManager Instance
    {
        get; private set;
    }
    [SerializeField] private SaveManager saves;
    [SerializeField] private StageManager stages;
    [SerializeField] private DefenseBase station;
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField, Min(0f)] private float travelSeconds = 3f;
    public GameFlowState State { get; private set; } = GameFlowState.Title;
    private GameFlowState returnState;
    private bool overlayPaused;
    private float playbackSpeed = 1f;
    public bool IsPlaying => State == GameFlowState.Playing && !overlayPaused;
    public float PlaybackSpeed => playbackSpeed;
    public bool RestartFromTitle => returnState == GameFlowState.Title;
    public int TravelReward
    {
        get; private set;
    }
    public bool IsBypassed
    {
        get; private set;
    }
    public bool CanContinue => saves && saves.HasSavedProgress;
    public string Message { get; private set; } = "";
    public event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    private void Awake()
    {
        Instance = this;
#if UNITY_EDITOR
        IsBypassed = UnityEditor.SessionState.GetBool("SpartaPlanet.Research.Test", false)
            && !UnityEditor.SessionState.GetBool("SpartaPlanet.GameplayPolish.FlowTest", false);
#endif
        State = IsBypassed ? GameFlowState.Playing : GameFlowState.Title;
        Time.timeScale = IsBypassed ? 1f : 0f;
    }

    private void OnEnable()
    {
        if (station)
            station.Destroyed += ShowDefeat;
    }

    private void OnDisable()
    {
        if (station)
            station.Destroyed -= ShowDefeat;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
        }
    }

    public void ContinueGame()
    {
        if (State != GameFlowState.Title || !CanContinue)
            return;
        SetState(GameFlowState.Loading);
        saves.StartSession();
        StartCoroutine(WaitForSession());
    }

    public void NewGame()
    {
        if (State != GameFlowState.Title && State != GameFlowState.Defeat && State != GameFlowState.RestartConfirmation)
            return;
        var previous = State;
        SetState(GameFlowState.Loading);
        if (!saves.ResetAllProgress())
        {
            Message = saves.LastError;
            SetState(previous);
            return;
        }
        StartCoroutine(WaitForSession());
    }

    public void RequestRestart()
    {
        if (State != GameFlowState.Title && !IsPlaying)
            return;
        if (State == GameFlowState.Title && !saves.HasProgressData)
        {
            NewGame();
            return;
        }
        returnState = State;
        construction.Cancel();
        SetState(GameFlowState.RestartConfirmation);
    }

    public void CancelRestart()
    {
        if (State == GameFlowState.RestartConfirmation)
            SetState(returnState);
    }

    public void CycleSpeed()
    {
        playbackSpeed = playbackSpeed < 1.5f ? 1.5f : playbackSpeed < 2f ? 2f : 1f;
        ApplyTimeScale();
        Changed?.Invoke();
    }

    public void SetOverlayPaused(bool paused)
    {
        overlayPaused = paused;
        ApplyTimeScale();
    }

    private void ApplyTimeScale() => Time.timeScale = IsPlaying ? playbackSpeed : 0f;

    public void RequestExit()
    {
        if (!IsPlaying)
            return;
        construction.Cancel();
        SetState(GameFlowState.ExitConfirmation);
    }

    public void CancelExit()
    {
        if (State == GameFlowState.ExitConfirmation)
            SetState(GameFlowState.Playing);
    }

    public void ConfirmExit()
    {
        if (State != GameFlowState.ExitConfirmation)
            return;
        if (!saves.SaveNow())
        {
            Message = saves.LastError;
            Changed?.Invoke();
            return;
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private IEnumerator WaitForSession()
    {
        while (!stages.Ready && saves.IsRestoring)
            yield return null;
        if (!stages.Ready)
        {
            Message = saves.LastError;
            SetState(GameFlowState.Title);
            yield break;
        }
        SetState(station.IsDestroyed ? GameFlowState.Defeat : GameFlowState.Playing);
    }

    public void Travel()
    {
        if (!IsPlaying || !stages.Ready || station.IsDestroyed)
            return;
        construction.Cancel();
        TravelReward = stages.MutationReward;
        SetState(GameFlowState.TravelConfirmation);
    }

    public void DeferTravel()
    {
        if (State == GameFlowState.TravelConfirmation)
            SetState(GameFlowState.Playing);
    }

    public void ConfirmTravel()
    {
        if (State != GameFlowState.TravelConfirmation)
            return;
        saves.SaveNow();
        SetState(GameFlowState.Travelling);
        StartCoroutine(TravelRoutine());
    }

    private IEnumerator TravelRoutine()
    {
        yield return new WaitForSecondsRealtime(travelSeconds);
        stages.CommitNextPlanet();
        while (stages.IsTransitioning)
            yield return null;
        Message = stages.LastError;
        SetState(GameFlowState.Playing);
    }

    private void ShowDefeat()
    {
        if (IsBypassed || !IsPlaying)
            return;
        construction.Cancel();
        saves.SaveNow();
        SetState(GameFlowState.Defeat);
    }

    private void SetState(GameFlowState next)
    {
        State = next;
        ApplyTimeScale();
        Changed?.Invoke();
    }
}
