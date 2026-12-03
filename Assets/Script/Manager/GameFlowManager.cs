using System;
using System.Collections;
using SpartaPlanet.Combat;
using SpartaPlanet.World;
using UnityEngine;

public enum GameFlowState
{
    Title, Loading, Playing, Travelling, Defeat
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
    public bool IsPlaying => State == GameFlowState.Playing;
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
        if (State != GameFlowState.Title && State != GameFlowState.Defeat)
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
        saves.SaveNow();
        construction.Cancel();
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
        Time.timeScale = IsPlaying ? 1f : 0f;
        Changed?.Invoke();
    }
}
