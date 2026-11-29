using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class CTransform : MonoBehaviour
{
    private Rigidbody2D rb;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
     

    }
    public void Move(Vector2 vDirection, float fSpeed)
    {
        vDirection = vDirection.normalized;

        Vector2 nextPos = rb.position
            + vDirection * fSpeed * Time.fixedDeltaTime;

        rb.MovePosition(nextPos);
    }
    public void SetScale(Vector2 vScale)
    {
        transform.localScale = new Vector3(
            vScale.x, vScale.y, transform.localScale.z
        );
    }
    public void Rotate(float degreesPerSecond)
    {
        float nextAngle = rb.rotation
            + degreesPerSecond * Time.fixedDeltaTime;

        rb.MoveRotation(nextAngle);
    }

    public void SetRotation(float fAngle)
    {
        rb.MoveRotation(fAngle);
    }
}
