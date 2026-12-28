using UnityEngine;

/// <summary>
/// actor의 값 변화를 다루는 자료형. 입력 방식에 관계없이 동일한 처리를 제공한다.
/// </summary>
public struct ActorSnapshot
{
    public int EntityID;
    public uint ServerTick; // 0이면 서버 틱이 지정되지 않은 스냅샷.

    public Vector3 Position; // World-space position.
    public Quaternion Rotation;
    public ActorState State;
    public int Combo;
    public int SkillID;

    public bool IsUninterruptible => State is ActorState.Skill;

    internal bool IsServerSnapshot;
    internal SkillCommand? SkillCommand;
}
