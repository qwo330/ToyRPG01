using UnityEngine;

public class ExplosiveProjectileSkillAction : SkillAction
{
    [SerializeField] ExplosiveProjectile _projectilePrefab;
    [SerializeField] PooledParticleEffect _effectPrefab;
    [SerializeField, Min(0f)] float _damageMultiplier = 1f;
    [SerializeField, Min(0f)] float _explosionRadius = 2f;

    public float DamageMultiplier => _damageMultiplier;
    public float ExplosionRadius => _explosionRadius;
    public override bool IsReady => base.IsReady && AttackPoint != null
        && _projectilePrefab != null && _effectPrefab != null;

    MyObjectPool<ExplosiveProjectile> _projectilePool;
    MyObjectPool<PooledParticleEffect> _effectPool;

    void OnDestroy()
    {
        _projectilePool?.Pool.Clear();
        _effectPool?.Pool.Clear();
    }

    public override void Init(ActorData data)
    {
        base.Init(data);
        
        if (_projectilePrefab != null)
            _projectilePool = new MyObjectPool<ExplosiveProjectile>(_projectilePrefab);
        
        if (_effectPrefab != null)
            _effectPool = new MyObjectPool<PooledParticleEffect>(_effectPrefab);
    }

    protected override void Activate(SkillCommand command)
    {
        var projectile = _projectilePool.Get();
        if (projectile == null)
            return;

        var direction = command.Target.Direction;
        var damage = Mathf.Max(0, Mathf.RoundToInt(Actor.GetAttackPower() * _damageMultiplier));
        
        projectile.Pool = _projectilePool;
        projectile.transform.SetPositionAndRotation(AttackPoint.position, Quaternion.FromToRotation(Vector3.up, direction));
        projectile.Play(direction, damage, Actor, _explosionRadius, _effectPool);
    }
}
