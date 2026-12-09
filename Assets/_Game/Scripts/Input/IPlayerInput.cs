using UnityEngine;

namespace StickDuel.Input
{
    public enum PlayerInputEdge
    {
        BeginJump,
        BeginGuard,
        ReleaseCharge,
        CancelCharge,
        RequestSkill
    }

    public interface IPlayerInput
    {
        float Movement { get; }
        Vector2 AimDirection { get; }

        // 以发生顺序取出边沿，避免两个物理步之间的短按被覆盖。
        bool TryDequeue(out PlayerInputEdge edge);
    }
}
