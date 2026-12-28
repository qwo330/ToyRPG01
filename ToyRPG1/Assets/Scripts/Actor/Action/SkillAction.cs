using FakeServer;
using R3;
using UnityEngine;

public abstract class SkillAction : MonoBehaviour, IAction
{
    [SerializeField] AnimationClip _motion;
    [SerializeField, Min(0f)] float _activationDelay = 0.4015f;
    [SerializeField, Min(0f)] float _duration = 0.8333f;
    [SerializeField, Min(0f)] float _cooldown = 5f;

    public ActorSnapshot Snapshot { get; private set; }
    public int SkillID { get; private set; }
    public AnimationClip Motion => _motion;
    public float ActivationDelay => _activationDelay;
    public float Duration => _duration;
    public float Cooldown => _cooldown;
    public virtual bool IsReady => IsBoundAndEnabled && _motion != null && HasValidTiming;

    protected Actor Actor { get; private set; }
    protected Transform AttackPoint { get; private set; }

    bool IsBoundAndEnabled => isActiveAndEnabled && Actor != null;
    bool HasValidTiming => _activationDelay >= 0f
        && _duration > 0f && _activationDelay <= _duration && _cooldown >= 0f;

    SkillCommand _command;
    float _elapsedTime;
    bool _hasActivated;

    void OnDisable()
    {
        EndCast();
    }

    public virtual void Init(ActorData data)
    {
        Actor.OnDead.Subscribe(_ => CancelCast()).AddTo(this);
        Actor.OnDespawned.Subscribe(_ => CancelCast()).AddTo(this);
    }

    public void Apply(ActorSnapshot snapshot)
    {
        Snapshot = snapshot;
        if (!MatchesSkillSnapshot(snapshot, SkillID))
        {
            CancelCast();
            return;
        }

        if (snapshot.SkillCommand is { } command && command.SkillID == SkillID && command.EntityID == Actor.EntityID)
        {
            CancelCast();
            _command = command;
        }
    }

    public bool CanProcess()
    {
        return _command.SkillID > 0 && IsBoundAndEnabled && Actor.CanAct
            && MatchesSkillSnapshot(Snapshot, _command.SkillID);
    }

    public void Process()
    {
        if (_command.SkillID == 0)
            return;

        if (!CanProcess())
        {
            EndCast();
            return;
        }

        _elapsedTime += Time.deltaTime;
        if (!_hasActivated && _elapsedTime >= ActivationDelay)
        {
            _hasActivated = true;
            Activate(_command);
        }

        if (_command.SkillID != 0 && _elapsedTime >= Duration)
            EndCast();
    }

    protected abstract void Activate(SkillCommand command);

    internal void Bind(Actor actor, Transform attackPoint, int skillID)
    {
        Actor = actor;
        AttackPoint = attackPoint;
        SkillID = skillID;
    }

    internal void CancelCast()
    {
        _command = default;
        _elapsedTime = 0f;
        _hasActivated = false;
    }

    protected void EndCast()
    {
        var command = _command;
        CancelCast();
        if (command.SkillID != 0 && Actor != null && Actor.CanAct)
            FakeGameServer.RequestCastEnd(command, Snapshot.Rotation);
    }

    static bool MatchesSkillSnapshot(ActorSnapshot snapshot, int skillID)
    {
        return snapshot.State == ActorState.Skill && snapshot.SkillID == skillID;
    }
}
