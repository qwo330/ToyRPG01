using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    [SerializeField] float moveSpeed;
    [SerializeField] float sqrEffectiveRange = 25f;
    [SerializeField] LayerMask targetLayers = GameLayers.EnemyMask;
    
    Vector3 startPoint;
    Vector3 direction;
    Actor owner;
    int power;
    bool isFired;
    
    bool IsInvaildRange => (transform.position - startPoint).sqrMagnitude > sqrEffectiveRange;
    
    MyObjectPool<Projectile> pool;
    MyObjectPool<PooledParticleEffect> hitEffectPool;
    public MyObjectPool<Projectile> Pool
    {
        set => pool = value;
    }

    void FixedUpdate()
    {
        if (!isFired || !GameManager.Instance.IsPlaying)
        {
            return;
        }

        if (IsInvaildRange)
        {
            OnReturnToPool();
            return;
        }

        transform.position += direction * moveSpeed * Time.deltaTime;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!isFired || !GameManager.Instance.IsPlaying)
            return;

        var target = other.GetComponentInParent<Actor>();
        if (target != null && target.IsDead)
            return;

        if (IsTargetLayer(other))
        {
            Hit(target, other.ClosestPoint(transform.position));
        }
        else
        {
            MyDebug.Log(other.name + " is not a target");
            OnReturnToPool();
        }
    }

    public void Play(Vector3 direction, int power)
    {
        Play(direction, power, null);
    }

    public void Play(Vector3 direction, int power, Actor owner)
    {
        Play(direction, power, owner, null);
    }

    public void Play(Vector3 direction, int power, Actor owner, MyObjectPool<PooledParticleEffect> hitEffectPool)
    {
        this.startPoint = transform.position;
        this.direction = direction;
        this.power = power;
        this.owner = owner;
        this.hitEffectPool = hitEffectPool;
        
        isFired = true;
    }
    
    public void Hit(Actor target, Vector3 hitPoint)
    {
        if (!isFired || !GameManager.Instance.IsPlaying)
            return;

        if (target == null)
        {
            MyDebug.LogError("Target is Null");
            return;
        }

        if (target.IsDead)
            return;
        
        if (power == 0)
        {
            MyDebug.LogError("Power is not set");
        }
        
        var previousHP = target.HP;
        target.TakeDamage(new DamageInfo(owner, power, hitPoint));
        if (target.HP < previousHP && hitEffectPool != null)
            PooledParticleEffect.PlayFromPool(hitEffectPool, hitPoint);

        OnReturnToPool();
    }

    bool IsTargetLayer(Collider target)
    {
        return (targetLayers.value & (1 << target.gameObject.layer)) != 0;
    }
    
    void OnReturnToPool()
    {
        isFired = false;
        owner = null;
        hitEffectPool = null;

        if (pool == null)
        {
            gameObject.SetActive(false);
            return;
        }
        
        pool.Release(this);
    }
}
