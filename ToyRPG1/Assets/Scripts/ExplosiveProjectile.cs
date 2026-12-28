using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ExplosiveProjectile : MonoBehaviour
{
    [SerializeField, Min(0.01f)] float _moveSpeed = 10f;
    [SerializeField, Min(0.01f)] float _maxDistance = 10f;
    [SerializeField, Min(0.01f)] float _collisionRadius = 0.1f;
    [SerializeField] LayerMask _targetLayers = GameLayers.EnemyMask;
    [SerializeField] LayerMask _collisionLayers =
        GameLayers.EnemyMask | GameLayers.TerrainMask | GameLayers.ObstacleMask;

    public MyObjectPool<ExplosiveProjectile> Pool { private get; set; }

    readonly HashSet<Actor> _hitActors = new();
    Rigidbody _body;
    ParticleSystem[] _particles;
    Actor _owner;
    MyObjectPool<PooledParticleEffect> _effectPool;
    Vector3 _direction;
    float _distance;
    float _explosionRadius;
    int _damage;
    bool _isFired;

    void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _particles = GetComponentsInChildren<ParticleSystem>(true);
    }

    void FixedUpdate()
    {
        if (!_isFired)
            return;

        if (!GameManager.Instance.IsPlaying)
        {
            ReturnToPool();
            return;
        }

        var distance = Mathf.Min(_moveSpeed * Time.fixedDeltaTime, _maxDistance - _distance);
        // 이동 구간을 검사해 얇은 벽을 통과하지 않도록 한다.
        if (Physics.SphereCast(_body.position, _collisionRadius, _direction, out var hit,
                distance, _collisionLayers.value, QueryTriggerInteraction.Ignore)
            && IsCollisionTarget(hit.collider))
        {
            Explode(hit.point);
            return;
        }

        _body.MovePosition(_body.position + _direction * distance);
        _distance += distance;
        if (_distance >= _maxDistance)
            ReturnToPool();
    }

    void OnTriggerEnter(Collider other)
    {
        if (_isFired && GameManager.Instance.IsPlaying && IsCollisionTarget(other))
            Explode(other.ClosestPoint(_body.position));
    }

    void OnDisable()
    {
        _isFired = false;
        _owner = null;
        _effectPool = null;
        _hitActors.Clear();
        foreach (var particle in _particles)
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void Play(Vector3 direction, int damage, Actor owner, float explosionRadius,
        MyObjectPool<PooledParticleEffect> effectPool)
    {
        _direction = direction.normalized;
        _damage = damage;
        _owner = owner;
        _explosionRadius = Mathf.Max(0f, explosionRadius);
        _effectPool = effectPool;
        _distance = 0f;
        _body.position = transform.position;
        _body.rotation = transform.rotation;
        _isFired = true;
        foreach (var particle in _particles)
        {
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(false);
        }

        // 발사 위치가 적이나 벽과 겹쳐 있는 경우도 충돌로 처리한다.
        var overlaps = Physics.OverlapSphere(_body.position, _collisionRadius,
            _collisionLayers.value, QueryTriggerInteraction.Ignore);
        foreach (var collider in overlaps)
        {
            if (!IsCollisionTarget(collider))
                continue;
            Explode(collider.ClosestPoint(_body.position));
            break;
        }
    }

    bool IsCollisionTarget(Collider collider)
    {
        if (collider == null || collider.isTrigger
            || (_collisionLayers.value & (1 << collider.gameObject.layer)) == 0)
            return false;

        var actor = collider.GetComponentInParent<Actor>();
        return actor == null || (actor != _owner && !actor.IsDead);
    }

    void Explode(Vector3 center)
    {
        if (!_isFired)
            return;

        _isFired = false;
        var effect = _effectPool?.Get();
        if (effect != null)
        {
            effect.Pool = _effectPool;
            effect.Play(center);
        }

        var colliders = Physics.OverlapSphere(center, _explosionRadius,
            _targetLayers.value & ~GameLayers.DeadActorMask, QueryTriggerInteraction.Ignore);
        _hitActors.Clear();
        foreach (var collider in colliders)
        {
            var target = collider.GetComponentInParent<Actor>();
            if (target == null || target == _owner || target.IsDead || !_hitActors.Add(target))
                continue;

            target.TakeDamage(new DamageInfo(_owner, _damage, collider.ClosestPoint(center)));
        }

        ReturnToPool();
    }

    void ReturnToPool()
    {
        _isFired = false;
        if (Pool != null)
            Pool.Release(this);
        else
            gameObject.SetActive(false);
    }
}
