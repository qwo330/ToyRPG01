using System.Collections.Generic;
using R3;
using UnityEngine;

public interface IAttack : IAction
{
    public int AttackPower { get; }
    public float AttackCoolTime { get; }
    public float AttackRange { get; }

    void OnNormalAttackEvent();
}

public abstract class AttackAction : MonoBehaviour, IAttack
{
    public ActorSnapshot Snapshot { get; private set; }
    public int AttackPower => Actor.GetAttackPower();
    public float AttackCoolTime => Actor.GetAttackCooldown();
    public float AttackRange => Actor.GetAttackRange();

    protected Actor Actor { get; private set; }

    readonly Queue<SkillCommand> pendingCommands = new();

    protected virtual void Awake()
    {
        if (TryGetComponent(out Actor actor))
        {
            Actor = actor;
            return;
        }

        MyDebug.LogError($"Cannot find Actor component on {gameObject.name}");
        enabled = false;
    }

    public virtual void Init(ActorData data)
    {
        Actor.OnDespawned.Subscribe(_ => ClearAttackState()).AddTo(this);
    }

    public virtual void Apply(ActorSnapshot snapshot)
    {
        Snapshot = snapshot;
        if (snapshot.IsUninterruptible)
        {
            ClearAttackState();
            return;
        }

        if (snapshot.State != ActorState.Attack || !CanProcess())
            return;

        if (snapshot.SkillCommand is { SkillID: 0 } command
            && command.EntityID == Actor.EntityID)
            pendingCommands.Enqueue(command);
    }

    public virtual bool CanProcess()
    {
        return isActiveAndEnabled && Actor != null
            && Actor.CanAct && !Snapshot.IsUninterruptible;
    }

    public virtual void Process()
    {
        if (!CanProcess())
            return;

        while (pendingCommands.Count > 0)
            ExecuteAttack(pendingCommands.Dequeue());
    }

    public abstract void OnNormalAttackEvent();

    public void ClearAttackState()
    {
        pendingCommands.Clear();
        ResetAttack();
    }

    protected abstract void ExecuteAttack(SkillCommand command);

    protected virtual void ResetAttack()
    {
    }

    protected virtual Vector3 GetFireDirection()
    {
        var direction = transform.forward;
        direction.y = 0f;

        if (direction.sqrMagnitude <= GlobalValues.IgnoreDistance)
            return Vector3.forward;

        return direction.normalized;
    }

    protected virtual Quaternion GetProjectileRotation(Vector3 direction)
    {
        return Quaternion.FromToRotation(Vector3.up, direction);
    }
}
