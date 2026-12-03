using UnityEngine;

/// <summary>An Animator owns the visual pulse; this component only manages its pool lease.</summary>
[RequireComponent(typeof(CPooledObject), typeof(Animator))]
public sealed class CImpactEffect : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float lifetime = 0.45f;
    private Animator animator;
    private float elapsed;
    private void Awake() => animator = GetComponent<Animator>();
    private void OnEnable()
    {
        elapsed = 0f;
        animator.Rebind();
        animator.Update(0f);
    }
    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= lifetime)
        {
            CPooledObject.Release(gameObject);
        }
    }
}
