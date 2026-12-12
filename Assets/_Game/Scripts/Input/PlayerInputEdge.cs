namespace StickDuel.Input
{
    public enum PlayerInputEdge
    {
        BeginJump,
        BeginGuard,
        ReleaseCharge,
        CancelCharge,
        RequestSkill,
        // 轮盘蓄满自动执行，键盘仍通过 ReleaseCharge 主动释放。
        BeginAutoJump,
        BeginAutoGuard
    }
}
