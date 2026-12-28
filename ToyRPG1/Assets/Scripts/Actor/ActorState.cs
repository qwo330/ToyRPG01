public enum ActorState : byte
{
    Idle = 0,
    Move = 1,
    Jump = 2,
    Hit = 9,
    Dead = 10,
    Attack = 100,
    Skill = 101,
}

public static class ActorStateExtensions
{
    public static bool IsStationary(this ActorState state)
    {
        return state is ActorState.Idle or ActorState.Attack;
    }
}
