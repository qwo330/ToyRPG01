using System.Collections.Generic;
using R3;
using UnityEngine;

[RequireComponent(typeof(ActorAnimator))]
public abstract class Actor : MonoBehaviour
{
    [SerializeField] ActorData data;

    public int EntityID;
    public int MaxHP;
    public int HP;
    
    public ActorData Data => data;
    public ActorSnapshot Snapshot { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsSpawned { get; private set; }
    public virtual bool CanAct => IsSpawned && isActiveAndEnabled && !IsDead && GameManager.Instance.IsPlaying;

    public Observable<ActorSpawnEvent> OnSpawned => spawnedSubject;
    public Observable<ActorDespawnEvent> OnDespawned => despawnedSubject;
    public Observable<ActorHitEvent> OnHit => hitSubject;
    public Observable<ActorDeadEvent> OnDead => deadSubject;
    public Observable<ActorHPChangedEvent> OnHealthChanged => healthChangedSubject;
    public Observable<ActorSnapshot> OnSnapshotChanged => snapshotChangedSubject;

    protected bool IsInitialized { get; private set; }
    protected bool IsDeathFinalized { get; private set; }

    readonly List<IAction> actions = new();
    readonly List<ISkillCommandHandler> skillCommandHandlers = new();
    readonly Dictionary<GameObject, int> originalLayers = new();
    readonly Subject<ActorSpawnEvent> spawnedSubject = new();
    readonly Subject<ActorDespawnEvent> despawnedSubject = new();
    readonly Subject<ActorHitEvent> hitSubject = new();
    readonly Subject<ActorDeadEvent> deadSubject = new();
    readonly Subject<ActorHPChangedEvent> healthChangedSubject = new();
    readonly Subject<ActorSnapshot> snapshotChangedSubject = new();

    ActorAnimator actorAnimator;

    void Awake()
    {
        if (data != null)
            return;

        MyDebug.LogError($"ActorData is not set on {gameObject.name}");
        gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        DespawnCore();
        spawnedSubject.Dispose();
        despawnedSubject.Dispose();
        hitSubject.Dispose();
        deadSubject.Dispose();
        healthChangedSubject.Dispose();
        snapshotChangedSubject.Dispose();
    }

    protected void InitializeIfNeeded()
    {
        if (IsInitialized)
            return;

        Init();
    }

    protected virtual void Init()
    {
        IsInitialized = true;

        actions.Clear();
        actions.AddRange(gameObject.GetComponents<IAction>());

        skillCommandHandlers.Clear();
        skillCommandHandlers.AddRange(gameObject.GetComponents<ISkillCommandHandler>());

        MaxHP = Data.MaxHP;
        HP = MaxHP;

        foreach (var action in actions)
        {
            action.Init(Data);
        }

        IsDead = false;
        
        EntityID = gameObject.GetInstanceID();
        ResetActorSnapshot();

        if (TryGetComponent(out actorAnimator))
        {
            actorAnimator.Init();
        }
        else
        {
            MyDebug.LogWarning($"Cannot find ActorAnimator component on {gameObject.name}");
        }
    }

    public virtual int GetAttackPower() => Data.AttackPower;

    public virtual float GetAttackCooldown() => Data.AttackCooltime;

    public virtual float GetAttackRange() => Data.AttackRange;

    public virtual AttackTiming[] GetAttackTimings() => Data.AttackTimings;

    public virtual float GetWalkSpeed() => Data.WalkSpeed;

    public virtual float GetRotationSpeed() => Data.RotSpeed;

    public virtual float GetAcceleration() => Data.Acceleration;

    public void ApplySnapshot(ActorSnapshot s)
    {
        if (!CanAct || Snapshot.DataIndex >= s.DataIndex)
            return;
        
        Snapshot = s;

        foreach (var action in actions)
        {
            action.Apply(Snapshot);
        }

        PublishSnapshotChanged();
    }

    public void ProcessActions()
    {
        if (!isActiveAndEnabled)
            return;

        foreach (var action in actions)
        {
            action.Process();
        }
    }

    public void ApplySkillCommand(SkillCommand command)
    {
        if (!CanAct)
            return;

        foreach (var handler in skillCommandHandlers)
        {
            handler.HandleSkillCommand(command);
        }
    }

    public void StopActions()
    {
        foreach (var action in actions)
        {
            if (action is AttackAction attack)
                attack.ClearAttackState();
        }

        if (!IsDead)
            ResetActorSnapshot();
    }

    protected void ResetActorSnapshot(ActorState state = ActorState.Idle)
    {
        ResetActorSnapshot(transform.position, transform.rotation, state);
    }

    protected void ResetActorSnapshot(Vector3 position, Quaternion rotation, ActorState state = ActorState.Idle)
    {
        Snapshot = new ActorSnapshot
        {
            EntityID = EntityID,
            DataIndex = Snapshot.DataIndex + 1,
            Position = position,
            Rotation = rotation,
            State = state
        };

        foreach (var action in actions)
        {
            if (action is IMove move)
                move.Apply(Snapshot);
        }

        PublishSnapshotChanged();
    }
    
    public void Dead()
    {
        var previousHP = HP;
        if (HP > 0)
        {
            HP = 0;
            PublishHealthChanged(null, previousHP, HP);
        }

        TryDead(null, previousHP, previousHP);
    }

    public virtual void TakeDamage(DamageInfo damageInfo)
    {
        if (!CanAct)
            return;

        var damage = Mathf.Max(0, damageInfo.Amount);
        if (damage == 0)
            return;

        var previousHP = HP;
        HP = Mathf.Max(0, HP - damage);

        PublishHealthChanged(damageInfo.Attacker, previousHP, HP);
        
        if (HP <= 0)
        {
            TryDead(damageInfo.Attacker, previousHP, damage);
            return;
        }

        hitSubject.OnNext(new ActorHitEvent(this, damageInfo.Attacker, damage, previousHP, HP, MaxHP));
    }

    public void OnDeathAnimationEndEvent()
    {
        if (!IsDead || IsDeathFinalized)
            return;

        IsDeathFinalized = true;
        OnDeathAnimationEnd();
    }

    protected abstract void OnDeathAnimationEnd();

    protected void ResetHealth()
    {
        var previousHP = HP;
        RestoreLayers();
        HP = MaxHP;
        IsDead = false;
        IsDeathFinalized = false;
        PublishHealthChanged(null, previousHP, HP);
    }

    public virtual void Spawn()
    {
        if (IsSpawned)
            return;

        InitializeIfNeeded();
        ResetHealth();
        ResetActorSnapshot();
        IsSpawned = true;
        ActorManager.Instance.AddActor(this);
        var change = new ActorSpawnEvent(this, transform.position, transform.rotation, Snapshot);
        CombatEventProcessor.Instance?.Process(change);
        spawnedSubject.OnNext(change);
    }

    public virtual void Despawn()
    {
        DespawnCore();
    }

    void DespawnCore()
    {
        if (!IsSpawned)
            return;

        IsSpawned = false;
        if (ActorManager.HasInstance)
            ActorManager.Instance.RemoveActor(this);
        
        var e = new ActorDespawnEvent(this, Snapshot);
        if (CombatEventProcessor.HasInstance)
            CombatEventProcessor.Instance.Process(e);
        despawnedSubject.OnNext(e);
    }

    bool TryDead(Actor attacker, int previousHP, int damage)
    {
        if (IsDead)
            return false;

        IsDead = true;
        IsDeathFinalized = false;
        ActorManager.Instance.RemoveActor(this);
        SetDeathLayer();
        ResetActorSnapshot(ActorState.Dead);
        
        var e = new ActorDeadEvent(this, attacker, damage, previousHP, HP, MaxHP);
        CombatEventProcessor.Instance?.Process(e);
        deadSubject.OnNext(e);

        if (actorAnimator == null || !actorAnimator.HasDeathAnimationEndEvent())
            OnDeathAnimationEndEvent();
        
        return true;
    }

    void SetDeathLayer()
    {
        originalLayers.Clear();
        originalLayers.Add(gameObject, gameObject.layer);
        gameObject.layer = GameLayers.DeadActor;

        foreach (var collider in GetComponentsInChildren<Collider>(true))
        {
            if (collider.GetComponentInParent<Actor>() != this)
                continue;

            var target = collider.gameObject;
            if (originalLayers.ContainsKey(target))
                continue;

            originalLayers.Add(target, target.layer);
            target.layer = GameLayers.DeadActor;
        }
    }

    void RestoreLayers()
    {
        foreach (var entry in originalLayers)
        {
            if (entry.Key != null)
                entry.Key.layer = entry.Value;
        }

        originalLayers.Clear();
    }

    void PublishHealthChanged(Actor instigator, int previousHP, int currentHP)
    {
        if (previousHP == currentHP)
            return;

        var e = new ActorHPChangedEvent(this, instigator, previousHP, currentHP, MaxHP);
        CombatEventProcessor.Instance?.Process(e);
        healthChangedSubject.OnNext(e);
    }

    void PublishSnapshotChanged()
    {
        snapshotChangedSubject.OnNext(Snapshot);
    }
}

struct Command
{
    public bool IsActive;
    public int Priority;
    public ActorState State;

    public Vector3 MoveDirection;
    public Quaternion LookRotation;

    public static Command Idle(Actor actor)
    {
        if (actor == null)
            return new Command();

        return new Command
        {
            State = ActorState.Idle,
            MoveDirection = actor.transform.position,
            LookRotation = actor.transform.rotation
        };
    }
}

public enum EActorState
{
    None = 0,
    Idle,
    Run,
    Jump,
    Attack,
    Hit,
    Dead,

    // player 외의 행동
    StandBy = 100, // 대기 모션
    Roam,
}
