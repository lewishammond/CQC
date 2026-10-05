using UnityEngine;

public class OrbitLight2D : MonoBehaviour
{
    [SerializeField] Transform m_Target;
    [SerializeField] float m_Radius = 6f;
    [SerializeField] float m_DegreesPerSecond = 45f;
    [SerializeField] float m_StartAngle = 180f;

    float m_Angle;

    void OnEnable()
    {
        m_Angle = m_StartAngle;
        UpdatePosition();
    }

    void Update()
    {
        m_Angle = Mathf.Repeat(m_Angle + m_DegreesPerSecond * Time.deltaTime, 360f);
        UpdatePosition();
    }

    void UpdatePosition()
    {
        var center = m_Target != null ? m_Target.position : Vector3.zero;
        var radians = m_Angle * Mathf.Deg2Rad;
        transform.position = new Vector3(
            center.x + Mathf.Cos(radians) * m_Radius,
            center.y + Mathf.Sin(radians) * m_Radius,
            transform.position.z);
    }

    public void Configure(Transform target, float radius)
    {
        m_Target = target;
        m_Radius = radius;
    }
}
