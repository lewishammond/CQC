#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Scene-view drawing for a selected bot: what it can see, what it remembers, where it wants to go and where it
    /// is aiming.
    /// </summary>
    public static class BotGizmos
    {
        public static void Draw(BotAgent bot)
        {
            var context = bot.Context;
            var self = context.Self;
            var skill = context.Skill;
            var position = (Vector3)self.Position;

            DrawSight(position, self.Forward, skill);
            DrawWhiskers(position, context.Sensor);
            DrawMemory(context);
            DrawIntent(bot, position);
        }

        private static void DrawSight(Vector3 position, Vector2 forward, in BotSkill skill)
        {
            Handles.color = AIDebugColors.WithAlpha(AIDebugColors.Proximity, 0.5f);
            Handles.DrawWireDisc(position, Vector3.forward, skill.ProximitySenseRange);

            Handles.color = AIDebugColors.WithAlpha(AIDebugColors.Sight, 0.35f);
            if (skill.FieldOfView >= 360f) {
                Handles.DrawWireDisc(position, Vector3.forward, skill.SightRange);
                return;
            }
            float half = skill.FieldOfView * 0.5f;
            var from = Quaternion.Euler(0f, 0f, -half) * (Vector3)forward;
            Handles.DrawWireArc(position, Vector3.forward, from, skill.FieldOfView, skill.SightRange);
            Handles.DrawLine(position, position + from * skill.SightRange);
            Handles.DrawLine(position, position + Quaternion.Euler(0f, 0f, half) * (Vector3)forward * skill.SightRange);
        }

        private static void DrawWhiskers(Vector3 position, SteeringSensor sensor)
        {
            if (sensor.Range <= 0f)
                return;
            for (int i = 0; i < SteeringSensor.Directions; i++) {
                float free = sensor.FreeDistance(i);
                bool blocked = free < sensor.Range - 0.01f;
                Handles.color = AIDebugColors.WithAlpha(blocked ? AIDebugColors.Blocked : AIDebugColors.Clear, 0.6f);
                Handles.DrawLine(position, position + (Vector3)(SteeringSensor.Direction(i) * free));
            }
        }

        private static void DrawMemory(BotContext context)
        {
            var memory = context.Memory;
            for (int i = 0; i < memory.Count; i++) {
                ref var record = ref memory[i];
                var estimate = (Vector3)record.EstimatePosition(context.Time);
                var color = record.Relation == AgentRelation.Hostile ? AIDebugColors.Enemy : AIDebugColors.Ally;
                if (!record.Visible)
                    color = AIDebugColors.Remembered;
                if (!record.IsKnown(context.Time))
                    color = AIDebugColors.WithAlpha(color, 0.35f);
                Handles.color = color;
                Handles.DrawWireDisc(estimate, Vector3.forward, Mathf.Max(0.3f, record.Radius));
                if (record.AgentId == context.Blackboard.TargetAgentId)
                    Handles.DrawWireDisc(estimate, Vector3.forward, Mathf.Max(0.3f, record.Radius) * 1.4f);
            }
        }

        private static void DrawIntent(BotAgent bot, Vector3 position)
        {
            var pilot = bot.Pilot;
            Handles.color = AIDebugColors.Desired;
            Handles.DrawLine(position, position + (Vector3)(pilot.DesiredVelocity * 0.25f), 2f);
            Handles.color = AIDebugColors.Steered;
            Handles.DrawLine(position, position + (Vector3)(pilot.SteeredDirection * 2.5f), 2f);

            if (pilot.AimDirection == Vector2.zero)
                return;
            Handles.color = pilot.Firing ? AIDebugColors.Firing : AIDebugColors.Aim;
            Handles.DrawLine(position, position + (Vector3)(pilot.AimDirection * 6f));
            if (bot.Context.Intent.Aim.Mode == AimMode.Agent) {
                Handles.color = AIDebugColors.LeadPoint;
                Handles.DrawWireDisc(pilot.LeadPoint, Vector3.forward, 0.35f);
            }
        }
    }
}
#endif
