// TEMPORARY diagnostic for the diagonal engine-jitter bug. Delete after investigation.
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Ship.Playtest
{
    [NoAutoStaticsCleanup]
    public sealed class EngineJitterProbe : MonoBehaviour
    {
        public ShipMovement ship;
        public float seconds = 4f;
        public Vector2 move = new Vector2(1f, 1f).normalized;
        public Vector2 aim = Vector2.right;

        private readonly StringBuilder m_Csv = new();
        private Engine[] m_Engines;
        private FieldInfo m_Target, m_Displayed;
        private float m_Start;
        private int m_FixedSteps;

        private void Start()
        {
            var controller = ship.GetComponent<ShipController>();
            if (controller != null) controller.enabled = false;
            m_Engines = ship.GetComponentsInChildren<Engine>();
            m_Target = typeof(Engine).GetField("m_TargetThrottle", BindingFlags.Instance | BindingFlags.NonPublic);
            m_Displayed = typeof(Engine).GetField("m_DisplayedThrottle", BindingFlags.Instance | BindingFlags.NonPublic);
            m_Start = Time.time;
            m_Csv.Append("t,dt,fixedSteps,hullX,hullY,hullRot,bodyX,bodyY,bodyRot,angVel,velX,velY");
            foreach (var e in m_Engines)
                m_Csv.Append($",{e.name}_role,{e.name}_target,{e.name}_shown,{e.name}_nozX,{e.name}_nozY,{e.name}_rot");
            m_Csv.AppendLine();
        }

        private void FixedUpdate()
        {
            m_FixedSteps++;
            ship.UpdateMovement(aim, move);
        }

        private void LateUpdate()
        {
            var body = ship.Body;
            var bt = body.transform;
            m_Csv.Append($"{Time.time - m_Start:F4},{Time.deltaTime:F4},{m_FixedSteps},{ship.transform.position.x:F4},{ship.transform.position.y:F4},{ship.transform.eulerAngles.z:F3},{bt.position.x:F4},{bt.position.y:F4},{body.rotation.degrees:F3},{body.angularVelocity:F4},{body.linearVelocity.x:F3},{body.linearVelocity.y:F3}");
            m_FixedSteps = 0;
            foreach (var e in m_Engines)
                m_Csv.Append($",{e.Role},{(float)m_Target.GetValue(e):F3},{(float)m_Displayed.GetValue(e):F3},{e.transform.position.x:F4},{e.transform.position.y:F4},{e.transform.eulerAngles.z:F3}");
            m_Csv.AppendLine();
            if (Time.time - m_Start > seconds) {
                File.WriteAllText(Path.GetFullPath("Library/engine_probe.csv"), m_Csv.ToString());
                Destroy(this);
            }
        }
    }
}
