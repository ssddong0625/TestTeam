public interface IPlayerState
{
    void Enter();
    void Tick(float dt);
    void FixedTick(float fdt);
    void Exit();
}