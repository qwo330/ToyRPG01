using FakeServer;
using System;
using UnityEngine;

[RequireComponent(typeof(RemoteMoveController))]
public class Enemy : Actor
{
    public EnemyData EnemyData => Data as EnemyData;

    MyObjectPool<Enemy> pool;
    Action<Enemy> released;

#if UNITY_EDITOR
    Vector3 _spawnPosition;
#endif

    void OnEnable()
    {
        if (IsSpawned && !IsDead)
            RegisterServerAIActor();
    }

    protected override void OnDisable()
    {
        if (IsSpawned)
            FakeGameServer.UnregisterAIActor(EntityID);

        base.OnDisable();
    }

    protected override void Init()
    {
        EnsureSpawnComponents();
        base.Init();
    }

    public void Spawn(Vector3 spawnPoint, Quaternion rotation, MyObjectPool<Enemy> sourcePool, Action<Enemy> onReleased)
    {
        if (IsSpawned)
            return;

        EnsureSpawnComponents();
        transform.SetPositionAndRotation(spawnPoint, rotation);
        InitializeIfNeeded();

        pool = sourcePool;
        released = onReleased;

        Spawn();
    }

    public override void Spawn()
    {
        if (IsSpawned)
            return;

        base.Spawn();
        RegisterServerAIActor();
    }

    protected override void OnDeathAnimationEnd()
    {
        if (GameManager.Instance.IsPlaying)
            ReturnToPool();
    }

    public override void Despawn()
    {
        if (!IsSpawned)
            return;

        base.Despawn();
        released?.Invoke(this);
        released = null;

        if (pool == null)
        {
            gameObject.SetActive(false);
            return;
        }

        pool.Release(this);
    }

    public void ReturnToPool()
    {
        Despawn();
    }

    void EnsureSpawnComponents()
    {
        if (!TryGetComponent<ActorAnimator>(out _))
            gameObject.AddComponent<ActorAnimator>();

        if (!TryGetComponent<RemoteMoveController>(out _))
            gameObject.AddComponent<RemoteMoveController>();
    }

    void RegisterServerAIActor()
    {
#if UNITY_EDITOR
        _spawnPosition = transform.position;
#endif
        FakeGameServer.RegisterAIActor(this);
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        var data = EnemyData;
        if (data == null)
            return;

        var leashCenter = Application.isPlaying && IsSpawned ? _spawnPosition : transform.position;
        DrawRangeGizmo(leashCenter, data.LeashRange, Color.green);
        DrawRangeGizmo(transform.position, data.DetectRadius, Color.yellow);
        DrawRangeGizmo(transform.position, data.AttackRange, Color.red);
    }

    static void DrawRangeGizmo(Vector3 center, float radius, Color color)
    {
        if (radius <= 0f)
            return;

        Gizmos.color = color;
        Gizmos.DrawWireSphere(center, radius);
    }
#endif
}
