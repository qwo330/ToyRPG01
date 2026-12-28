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
    public SkillController SkillController { get; private set; }
    public virtual bool CanAct => IsSpawned && isActiveAndEnabled && !IsDead && GameManager.Instance.IsPlaying;

    public Observable<ActorSpawnEvent> OnSpawned => spawnedSubject;
    public Observable<ActorDespawnEvent> OnDespawned => despawnedSubject;
    public Observable<ActorHitEvent> OnHit => hitSubject;
    public Observable<ActorDeadEvent> OnDead => deadSubject;
    public Observable<ActorHPChangedEvent> OnHealthChanged => healthChangedSubject;
    public Observable<ActorSnapshot> OnSnapshotChanged => snapshotChangedSubject;

    protected bool IsInitialized { get; private set; }
    protected bool IsDeathFinalized { get; private set; }
    internal uint LastAppliedServerTick { get; set; }

    readonly List<IAction> actions = new();
    readonly HashSet<IAction> _initializedActions = new();
    readonly Queue<(IAction Action, bool Register)> _pendingActionChanges = new();
    readonly Dictionary<GameObject, int> originalLayers = new();
    readonly Subject<ActorSpawnEvent> spawnedSubject = new();
    readonly Subject<ActorDespawnEvent> despawnedSubject = new();
    readonly Subject<ActorHitEvent> hitSubject = new();
    readonly Subject<ActorDeadEvent> deadSubject = new();
    readonly Subject<ActorHPChangedEvent> healthChangedSubject = new();
    readonly Subject<ActorSnapshot> snapshotChangedSubject = new();

    ActorAnimator actorAnimator;
    int _actionIterationDepth;
    uint _lastIssuedSequence;
    uint _lastHandledSequence;

    void Awake()
    {
        if (data != null)
            return;

        MyDebug.LogError($"ActorData is not set on {gameObject.name}");
        gameObject.SetActive(false);
    }

    protected virtual void OnDisable()
    {
        if (IsSpawned)
            ResetActionState();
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
        if (TryGetComponent<SkillController>(out var skills))
            SkillController = skills;

        actions.Clear();
        actions.AddRange(gameObject.GetComponents<IAction>());

        MaxHP = Data.MaxHP;
        HP = MaxHP;

        using (new ActionIterationScope(this))
        {
            foreach (var action in actions)
                InitializeAction(action);
        }

        IsDead = false;
        
        EntityID = gameObject.GetInstanceID();
        ResetActorSnapshot();

        if (SkillController != null)
            SkillController.Initialize();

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

    internal uint NextCommandSequence()
    {
        return ++_lastIssuedSequence;
    }

    internal bool TryAcceptCommand(SkillCommand command)
    {
        if (command.EntityID != EntityID || command.Sequence <= _lastHandledSequence)
            return false;

        _lastHandledSequence = command.Sequence;
        if (_lastIssuedSequence < command.Sequence)
            _lastIssuedSequence = command.Sequence;
        return true;
    }

    public void ApplySnapshot(ActorSnapshot s)
    {
        if (!CanAct)
            return;

        // 새 액션 등록 시 이미 처리한 명령을 다시 전달하지 않는다.
        var state = s;
        state.SkillCommand = null;
        Snapshot = state;

        using (new ActionIterationScope(this))
        {
            foreach (var action in actions)
                action.Apply(s);
        }

        PublishSnapshotChanged();
    }

    public void ProcessActions()
    {
        if (!isActiveAndEnabled)
            return;

        using (new ActionIterationScope(this))
        {
            foreach (var action in actions)
                action.Process();
        }
    }

    public void StopActions()
    {
        using (new ActionIterationScope(this))
        {
            foreach (var action in actions)
            {
                switch (action)
                {
                    case AttackAction attack:
                        attack.ClearAttackState();
                        break;
                    
                    case SkillAction skill:
                        skill.CancelCast();
                        break;
                }
            }
        }

        if (SkillController != null)
            SkillController.ClearCastState();

        if (!IsDead)
            ResetActorSnapshot();
    }

    internal void RegisterAction(IAction action)
    {
        _pendingActionChanges.Enqueue((action, true));
        ApplyPendingActionChanges();
    }

    internal void UnregisterAction(IAction action)
    {
        _pendingActionChanges.Enqueue((action, false));
        ApplyPendingActionChanges();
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
            Position = position,
            Rotation = rotation,
            State = state
        };

        using (new ActionIterationScope(this))
        {
            foreach (var action in actions)
            {
                if (action is IMove move)
                    move.Apply(Snapshot);
            }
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

        LastAppliedServerTick = 0;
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

    void InitializeAction(IAction action)
    {
        if (_initializedActions.Add(action))
            action.Init(Data);
    }

    void ApplyPendingActionChanges()
    {
        if (_actionIterationDepth > 0 || _pendingActionChanges.Count == 0)
            return;

        // Init과 Apply에서 이어지는 등록 요청도 같은 큐에서 순서대로 처리한다.
        using (new ActionIterationScope(this))
        {
            while (_pendingActionChanges.Count > 0)
            {
                var (action, register) = _pendingActionChanges.Dequeue();
                if (!register)
                {
                    actions.Remove(action);
                    continue;
                }

                if (action.IsNullOrDestroyed() || actions.Contains(action))
                    continue;

                InitializeAction(action);
                action.Apply(Snapshot);
                actions.Add(action);
            }
        }
    }

    void DespawnCore()
    {
        if (!IsSpawned)
            return;

        IsSpawned = false;
        if (ActorManager.HasInstance)
            ActorManager.Instance.RemoveActor(this);
        
        var e = new ActorDespawnEvent(this, Snapshot);
        ResetActionState();
        if (CombatEventProcessor.HasInstance)
            CombatEventProcessor.Instance.Process(e);
        despawnedSubject.OnNext(e);
    }

    void ResetActionState()
    {
        if (ActorManager.HasInstance)
            ActorManager.Instance.CancelActorCommands(EntityID);

        if (SkillController != null)
            SkillController.ResetCooldowns();

        StopActions();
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

    readonly struct ActionIterationScope : System.IDisposable
    {
        readonly Actor _actor;

        public ActionIterationScope(Actor actor)
        {
            _actor = actor;
            _actor._actionIterationDepth++;
        }

        public void Dispose()
        {
            _actor._actionIterationDepth--;
            _actor.ApplyPendingActionChanges();
        }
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
