using System;
using UnityEngine;

/// <summary>Animator adapter shared by monsters and structures. Clips own every sprite frame.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Animator))]
public sealed class CSpriteAnimation : MonoBehaviour
{
    public enum Motion
    {
        Idle, Move, Attack, Death
    }

    [Header("Animator references")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private AnimationClip attackClip;
    [SerializeField] private AnimationClip deathClip;
    [Header("Facing and combat synchronization")]
    [SerializeField] private bool artworkFacesLeft;
    [SerializeField, Range(0.1f, 0.9f)] private float attackImpactFraction = 0.5f;
    [SerializeField, Min(0f)] private float corpseHoldSeconds = 0.25f;

    private static readonly int IdleState = Animator.StringToHash("Idle");
    private static readonly int MoveState = Animator.StringToHash("Move");
    private static readonly int AttackState = Animator.StringToHash("Attack");
    private static readonly int DeathState = Animator.StringToHash("Death");
    private static readonly int MovingParameter = Animator.StringToHash("Moving");
    private static readonly int AliveParameter = Animator.StringToHash("Alive");
    private static readonly int AttackParameter = Animator.StringToHash("Attack");
    private static readonly int DeathParameter = Animator.StringToHash("Death");
    private static readonly int AttackSpeedParameter = Animator.StringToHash("AttackSpeed");

    private Motion currentMotion;
    private float corpseElapsed;
    private Action onFinished;
    public Motion CurrentMotion => currentMotion;
    public SpriteRenderer Renderer => spriteRenderer;
    public Animator Animator => animator;
    public bool HasDeath => isActiveAndEnabled && Ready && deathClip;
    public float DeathDuration => (deathClip ? deathClip.length : 0f) + corpseHoldSeconds;
    private bool Ready => animator && animator.runtimeAnimatorController && spriteRenderer;

    private void Awake()
    {
        if (!animator)
            animator = GetComponent<Animator>();
    }

    private void OnEnable()
    {
        if (!animator)
            animator = GetComponent<Animator>();
        if (animator)
            animator.enabled = true;
        ResetPlayback();
    }

    private void OnDisable()
    {
        ResetPlayback();
        if (animator)
            animator.enabled = false;
    }

    public void ResetPlayback()
    {
        onFinished = null;
        corpseElapsed = 0f;
        currentMotion = Motion.Idle;
        if (spriteRenderer)
            spriteRenderer.flipX = false;
        if (!Ready || !gameObject.activeInHierarchy || !animator.enabled)
            return;
        animator.ResetTrigger(AttackParameter);
        animator.ResetTrigger(DeathParameter);
        animator.SetBool(AliveParameter, true);
        animator.SetBool(MovingParameter, false);
        animator.SetFloat(AttackSpeedParameter, 1f);
        animator.Play(IdleState, 0, 0f);
        animator.Update(0f);
    }

    public void SetLocomotion(Vector2 direction, bool moving)
    {
        if (currentMotion == Motion.Death || !Ready)
            return;
        SetFacing(direction);
        Motion next = moving ? Motion.Move : Motion.Idle;
        if (currentMotion == next)
            return;
        bool interruptingAttack = currentMotion == Motion.Attack;
        currentMotion = next;
        animator.SetBool(MovingParameter, moving);
        if (interruptingAttack)
            animator.Play(moving ? MoveState : IdleState, 0, 0f);
        animator.Update(0f);
    }

    /// <summary>Align the clip impact pose with the existing monster damage timer.</summary>
    public void PrepareAttack(Vector2 direction, float timeUntilImpact, float interval)
    {
        if (currentMotion == Motion.Death || !Ready)
            return;
        SetFacing(direction);
        if (currentMotion == Motion.Attack)
            return;
        SetLocomotion(direction, false);
        if (!attackClip)
            return;
        float duration = Mathf.Min(attackClip.length, Mathf.Max(0.01f, interval * 0.9f));
        float lead = duration * attackImpactFraction;
        if (timeUntilImpact > lead)
            return;
        StartAction(duration, Mathf.Max(0f, lead - timeUntilImpact) / duration);
    }

    /// <summary>React to an action that already happened; animation never applies gameplay damage.</summary>
    public void PlayAction(float duration)
    {
        if (!isActiveAndEnabled || !Ready || !attackClip || currentMotion == Motion.Death)
            return;
        StartAction(Mathf.Max(0.01f, duration), 0f);
    }

    private void StartAction(float duration, float normalizedStart)
    {
        currentMotion = Motion.Attack;
        animator.SetBool(MovingParameter, false);
        animator.SetFloat(AttackSpeedParameter, attackClip.length / duration);
        animator.SetTrigger(AttackParameter);
        animator.Update(0f);
        if (normalizedStart > 0f)
        {
            animator.Play(AttackState, 0, normalizedStart);
            animator.Update(0f);
        }
    }

    public bool PlayDeath(Action completed)
    {
        if (!HasDeath)
            return false;
        currentMotion = Motion.Death;
        onFinished = completed;
        corpseElapsed = 0f;
        animator.ResetTrigger(AttackParameter);
        animator.SetBool(AliveParameter, false);
        animator.SetTrigger(DeathParameter);
        animator.Update(0f);
        return true;
    }

    public void SetFacing(Vector2 direction)
    {
        if (spriteRenderer && Mathf.Abs(direction.x) > 0.01f)
            spriteRenderer.flipX = artworkFacesLeft ? direction.x > 0f : direction.x < 0f;
    }

    private void LateUpdate()
    {
        if (!Ready || !animator.enabled)
            return;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (currentMotion == Motion.Attack && state.shortNameHash != AttackState && !animator.IsInTransition(0))
            currentMotion = animator.GetBool(MovingParameter) ? Motion.Move : Motion.Idle;
        if (currentMotion != Motion.Death || state.shortNameHash != DeathState || state.normalizedTime < 1f)
            return;
        corpseElapsed += Time.deltaTime;
        if (corpseElapsed < corpseHoldSeconds)
            return;
        Action completed = onFinished;
        onFinished = null;
        completed?.Invoke();
    }
}
