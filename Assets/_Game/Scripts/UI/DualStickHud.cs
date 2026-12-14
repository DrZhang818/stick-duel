using StickDuel.Input;
using StickDuel.Ragdoll;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace StickDuel.UI
{
    internal static class DualStickHud
    {
        private static readonly Color Idle = new(0.78f, 0.88f, 1f, 0.65f);
        private static readonly Color Active = new(0.32f, 0.94f, 1f);
        private static readonly Color Charged = new(1f, 0.79f, 0.28f);
        private static readonly Color Base = new(0.03f, 0.08f, 0.16f, 0.54f);

        public static void Draw(DualStickState sticks, RagdollController player, bool skillFlash)
        {
            if (sticks == null || sticks.Radius <= 0 || Event.current.type != EventType.Repaint)
                return;

            Vector2 left = Center(sticks.LeftCenter);
            Vector2 right = Center(sticks.RightCenter);
            float radius = sticks.Radius;
            DrawStick(left, sticks.LeftOffset, radius, sticks.LeftActive, player.Fighter.IsGuarding);
            DrawStick(right, sticks.RightOffset, radius, sticks.RightActive, skillFlash);

            // 两段短弧标出上下蓄力区，金色点显示请求技能时手臂的实际方向。
            int halfSteps = Mathf.CeilToInt(DualStickState.ChargeHalfAngle / 4f);
            for (int i = -halfSteps; i <= halfSteps; i++)
            {
                float angle = i * DualStickState.ChargeHalfAngle * Mathf.Deg2Rad / halfSteps;
                Vector2 marker = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (radius * 0.96f);
                Circle(left + marker, radius * 0.033f, Active);
                Circle(left - marker, radius * 0.033f, Active);
            }
            if (skillFlash)
            {
                Vector2 arm = player.SkillDirection;
                Circle(right + new Vector2(arm.x, -arm.y) * (radius * 1.10f), radius * 0.075f, Charged);
            }

            // 松开后摇杆回中，用外圈指示点保留上一次瞄准方向。
            Circle(right + Direction(sticks.Aim) * radius, radius * 0.061f, Active);
            if (!player.IsCharging)
                return;

            const int segments = 40;
            int count = Mathf.CeilToInt(player.ChargeFraction * segments);
            for (int i = 0; i < count; i++)
            {
                float angle = i * (2f * Mathf.PI / segments);
                Vector2 tick = new(Mathf.Sin(angle), -Mathf.Cos(angle));
                Circle(left + tick * (radius * 1.11f), radius * 0.056f, Charged);
            }
        }

        private static Vector2 Center(Point point) => new(point.X, Screen.height - point.Y);
        private static Vector2 Direction(Point point) => new(point.X, -point.Y);

        private static void DrawStick(Vector2 center, Point offset, float r, bool held, bool highlight)
        {
            Color color = highlight ? Charged : held ? Active : Idle;
            float line = Mathf.Max(1f, r * 0.024f);
            Circle(center, r, Base);
            Circle(center, r, color, line);
            Circle(center, r * DualStickState.DeadZone, Idle, line * 0.65f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 axis = i % 2 == 0 ? Vector2.right : Vector2.up;
                Circle(center + axis * (i < 2 ? 0.84f : -0.84f) * r, r * 0.035f, color);
            }

            Vector2 thumb = center + Direction(offset) * (0.80f * r);
            Circle(thumb, r * 0.20f, color);
            Circle(thumb, r * 0.13f, Base);
        }

        private static void Circle(Vector2 center, float radius, Color color, float border = 0f)
        {
            Rect area = new(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
            GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 1f, color, border, radius);
        }
    }
}
