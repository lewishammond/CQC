using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CQC.Game.Loading;
using CQC.Game.Physics;
using CQC.Game.Ship.Tuning;
using Unity.U2D.Physics;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Playtest
{
    /// <summary>
    /// Dev-only: flies scripted manoeuvres on a real ship, measures them, and compares the result with the offline
    /// simulator so tuning changes can be verified by an agent or a designer. Not for gameplay use.
    /// Agent entry points (Play Mode, via <c>unity command eval</c>): <see cref="Run"/>, <see cref="RunAll"/>, <see cref="Status"/>.
    /// Reports land in <c>Temp/ShipPlaytest/</c> (project root, not imported).
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class ShipPlaytestDriver : MonoBehaviour
    {
        private const int k_LiveTraceLength = 300;
        private const float k_ResetPause = 0.3f;

        [SerializeField] private ShipMovement ship;
        [Tooltip("Disabled while a scenario flies the ship, re-enabled afterwards.")]
        [SerializeField] private ShipController controller;
        [SerializeField] private Vector2 spawnPosition;
        [Tooltip("Run every scenario automatically on entering Play Mode.")]
        [SerializeField] private bool runAllOnStart;

        private static ShipPlaytestDriver s_Instance;

        private readonly Queue<ShipFlightScenario> m_Queue = new();
        private readonly List<ShipFlightSample> m_Samples = new();
        private readonly List<ShipFlightSample> m_LiveTrace = new(k_LiveTraceLength);
        private readonly List<ShipPlaytestReport> m_Reports = new();
        private ShipFlightScenario m_Current;
        private int m_Step;
        private int m_StepCount;
        private float m_PauseLeft;
        private float m_LiveTime;
        private bool m_ControllerWasEnabled;
        private Vector2 m_Origin;
        private GameObject m_Wall;

        public static ShipPlaytestDriver Instance => s_Instance;

        /// <summary>Raised after each scenario finishes, with its report.</summary>
        public event Action<ShipPlaytestReport> ScenarioCompleted;

        public ShipMovement Ship => ship;
        public bool IsRunning => m_Current != null || m_Queue.Count > 0;
        public string CurrentScenario => m_Current?.Name;
        public IReadOnlyList<ShipPlaytestReport> Reports => m_Reports;
        public IReadOnlyList<ShipFlightSample> LiveTrace => m_LiveTrace;

        public static string ReportDirectory => Path.Combine(
            Application.isEditor ? Path.GetDirectoryName(Application.dataPath) : Application.persistentDataPath, "Temp", "ShipPlaytest");

        /// <summary>Queues one scenario by name (case-insensitive). Returns a status line for the caller.</summary>
        public static string Run(string scenarioName)
        {
            if (s_Instance == null)
                return "No ShipPlaytestDriver in the scene (enter Play Mode in the harness scene).";
            if (!ShipFlightScenarios.TryGet(scenarioName, out ShipFlightScenario scenario))
                return $"Unknown scenario '{scenarioName}'. Known: {string.Join(", ", ScenarioNames())}";

            s_Instance.Enqueue(scenario);
            return $"Queued {scenario.Name}; reports in {ReportDirectory}";
        }

        /// <summary>Queues every built-in scenario.</summary>
        public static string RunAll()
        {
            if (s_Instance == null)
                return "No ShipPlaytestDriver in the scene (enter Play Mode in the harness scene).";

            s_Instance.m_Reports.Clear();
            foreach (ShipFlightScenario scenario in ShipFlightScenarios.All)
                s_Instance.Enqueue(scenario);
            return $"Queued {ShipFlightScenarios.All.Count} scenarios; summary will be written to {Path.Combine(ReportDirectory, "summary.txt")}";
        }

        /// <summary>One-line state for polling: running scenario and the latest results.</summary>
        public static string Status()
        {
            if (s_Instance == null)
                return "No ShipPlaytestDriver in the scene.";

            var builder = new StringBuilder();
            builder.Append(s_Instance.IsRunning ? $"RUNNING {s_Instance.CurrentScenario} ({s_Instance.m_Queue.Count} queued)" : "IDLE");
            foreach (ShipPlaytestReport report in s_Instance.m_Reports)
                builder.Append('\n').Append(report.real.ToSummary()).Append(" | sim-vs-real max pos err ").Append(report.maxPositionError.ToString("0.###"));
            return builder.ToString();
        }

        public static IEnumerable<string> ScenarioNames()
        {
            foreach (ShipFlightScenario scenario in ShipFlightScenarios.All)
                yield return scenario.Name;
        }

        public void Enqueue(ShipFlightScenario scenario) => m_Queue.Enqueue(scenario);

        public void CancelAll()
        {
            m_Queue.Clear();
            if (m_Current != null)
                Finish(false);
        }

        private void Awake()
        {
            if (ship == null)
                ship = FindAnyObjectByType<ShipMovement>();
            if (controller == null && ship != null)
                {
                controller = ship.GetComponentInParent<ShipController>();
                if (controller == null)
                    controller = ship.GetComponentInChildren<ShipController>();
            }
        }

        private void OnEnable()
        {
            s_Instance = this;
            PhysicsStepper2D.AfterSimulate += OnAfterSimulate;
        }

        private void OnDisable()
        {
            PhysicsStepper2D.AfterSimulate -= OnAfterSimulate;
            if (s_Instance == this)
                s_Instance = null;
        }

        // Outside the game flow nobody runs the scene's loaders (object pools for weapons etc.), so the harness does.
        private async void Start()
        {
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is IMustLoadBeforePlay loader && !loader.IsLoaded)
                    await loader.LoadBeforePlayAsync();
            }

            if (runAllOnStart && this != null)
                RunAll();
        }

        private void FixedUpdate()
        {
            if (ship == null)
                return;

            if (m_Current == null)
            {
                if (m_Queue.Count == 0)
                    return;

                if (m_PauseLeft > 0f)
                {
                    m_PauseLeft -= Time.fixedDeltaTime;
                    return;
                }

                Begin(m_Queue.Dequeue());
            }

            ShipFlightStep step = m_Current.StepAt(m_Step * Time.fixedDeltaTime);
            ship.SetFlightAssist(step.flightAssist);
            ship.UpdateMovement(step.aim, step.move, step.boost);
        }

        private void Begin(ShipFlightScenario scenario)
        {
            m_Current = scenario;
            m_Step = 0;
            m_StepCount = Mathf.RoundToInt(scenario.Duration / Time.fixedDeltaTime);
            m_Samples.Clear();

            if (controller != null)
            {
                m_ControllerWasEnabled = controller.enabled;
                controller.enabled = false;
            }

            ResetShip();
            m_Origin = ShipMovement.WorldCenterOfMass(ship.Body);

            if (scenario.Wall.HasValue)
                m_Wall = CreateWall(spawnPosition + scenario.Wall.Value.center, scenario.Wall.Value.size);
        }

        private static GameObject CreateWall(Vector2 position, Vector2 size)
        {
            var wall = new GameObject("Scenario Wall");
            wall.transform.position = position;
            var pose = wall.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition definition = pose.definition;
            definition.type = PhysicsBody.BodyType.Static;
            pose.definition = definition;
            var area = wall.AddComponent<PhysicsAreaPolygon>();
            area.geometry = PolygonGeometry.CreateBox(size, 0f);
            area.ApplyGeometry();
            wall.AddComponent<SpriteRenderer>();
            wall.AddComponent<ShipPlaytestBlock>().Configure(size, true);
            return wall;
        }

        private void ResetShip()
        {
            PhysicsBody body = ship.Body;
            if (body.isValid)
            {
                body.transform = new PhysicsTransform(spawnPosition, PhysicsRotate.FromDegrees(0f));
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            ship.transform.SetPositionAndRotation(spawnPosition, Quaternion.identity);
            ship.ResetBoost();
        }

        private void OnAfterSimulate()
        {
            if (ship == null)
                return;

            PhysicsBody body = ship.Body;
            if (!body.isValid)
                return;

            if (m_Current == null)
            {
                RecordLive(body);
                return;
            }

            m_Step++;
            m_Samples.Add(Sample(body, m_Step * Time.fixedDeltaTime, m_Origin));
            if (m_Step >= m_StepCount)
                Finish(true);
        }

        private ShipFlightSample Sample(PhysicsBody body, float time, Vector2 origin)
        {
            return new ShipFlightSample
            {
                time = time,
                position = ShipMovement.WorldCenterOfMass(body) - origin,
                velocity = body.linearVelocity,
                heading = body.rotation.degrees,
                angularVelocity = body.angularVelocity,
                energy01 = ship.Energy01,
                boosting = ship.IsBoosting,
                dashing = ship.IsDashing
            };
        }

        private void RecordLive(PhysicsBody body)
        {
            m_LiveTime += Time.fixedDeltaTime;
            if (m_LiveTrace.Count >= k_LiveTraceLength)
                m_LiveTrace.RemoveAt(0);
            m_LiveTrace.Add(Sample(body, m_LiveTime, Vector2.zero));
        }

        private void Finish(bool completed)
        {
            ShipFlightScenario scenario = m_Current;
            m_Current = null;
            m_PauseLeft = k_ResetPause;

            if (controller != null)
                controller.enabled = m_ControllerWasEnabled;

            ship.SetFlightAssist(true);
            ResetShip();
            if (m_Wall != null)
                Destroy(m_Wall);
            m_Wall = null;

            if (!completed)
                return;

            ShipPlaytestReport report = ShipPlaytestReport.Create(scenario, ship.MovementProfile, m_Samples, Time.fixedDeltaTime);
            m_Reports.Add(report);
            Debug.Log($"[ShipPlaytest] {report.real.ToSummary()} | sim-vs-real max pos err {report.maxPositionError:0.###}u, max speed err {report.maxSpeedError:0.###}u/s", this);
            WriteReport(report);
            ScenarioCompleted?.Invoke(report);

            if (m_Queue.Count == 0)
                WriteSummary();
        }

        private static void WriteReport(ShipPlaytestReport report)
        {
            try
            {
                Directory.CreateDirectory(ReportDirectory);
                File.WriteAllText(Path.Combine(ReportDirectory, report.scenario + ".json"), JsonUtility.ToJson(report, true));
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"[ShipPlaytest] Could not write report: {exception.Message}");
            }
        }

        private void WriteSummary()
        {
            try
            {
                Directory.CreateDirectory(ReportDirectory);
                File.WriteAllText(Path.Combine(ReportDirectory, "summary.txt"), Status());
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"[ShipPlaytest] Could not write summary: {exception.Message}");
            }
        }
    }

    /// <summary>Real-flight metrics next to the simulator's prediction for the same profile and inputs.</summary>
    [Serializable]
    public sealed class ShipPlaytestReport
    {
        public string scenario;
        public string profile;
        public string timestamp;
        public ShipScenarioResult real;
        public ShipScenarioResult sim;
        public float maxPositionError;
        public float maxSpeedError;
        public List<ShipFlightSample> realSamples = new();
        public List<ShipFlightSample> simSamples = new();

        internal static ShipPlaytestReport Create(ShipFlightScenario scenario, ShipMovementProfile profile, List<ShipFlightSample> samples, float deltaTime)
        {
            List<ShipFlightSample> simulated = ShipFlightSimulator.Run(profile, scenario, deltaTime);
            var report = new ShipPlaytestReport
            {
                scenario = scenario.Name,
                profile = profile.name,
                timestamp = DateTime.Now.ToString("s"),
                real = ShipFlightMetrics.Evaluate(scenario, samples, profile, "real"),
                sim = ShipFlightMetrics.Evaluate(scenario, simulated, profile, "sim"),
                realSamples = new List<ShipFlightSample>(samples),
                simSamples = simulated
            };

            // Walls aren't simulated, so there is nothing meaningful to compare against.
            int count = scenario.RequiresWorld ? 0 : Mathf.Min(samples.Count, simulated.Count);
            for (int i = 0; i < count; i++)
            {
                report.maxPositionError = Mathf.Max(report.maxPositionError, Vector2.Distance(samples[i].position, simulated[i].position));
                report.maxSpeedError = Mathf.Max(report.maxSpeedError, Mathf.Abs(samples[i].Speed - simulated[i].Speed));
            }

            return report;
        }
    }
}
