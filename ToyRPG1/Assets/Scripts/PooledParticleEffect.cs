using UnityEngine;

public class PooledParticleEffect : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float _lifetime = 5f;

    public MyObjectPool<PooledParticleEffect> Pool { private get; set; }

    ParticleSystem[] _particles;
    AudioSource[] _audioSources;
    float _remainingTime;
    bool _isPlaying;

    void Awake()
    {
        _particles = GetComponentsInChildren<ParticleSystem>(true);
        _audioSources = GetComponentsInChildren<AudioSource>(true);
    }

    void Update()
    {
        if (!_isPlaying)
            return;

        _remainingTime -= Time.deltaTime;
        if (_remainingTime > 0f && GameManager.Instance.IsPlaying)
            return;

        _isPlaying = false;
        if (Pool != null)
            Pool.Release(this);
        else
            gameObject.SetActive(false);
    }

    void OnDisable()
    {
        _isPlaying = false;
        foreach (var particle in _particles)
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (var source in _audioSources)
            source.Stop();
    }

    public static void PlayFromPool(MyObjectPool<PooledParticleEffect> pool, Vector3 position)
    {
        var effect = pool.Get();
        if (effect == null)
            return;

        effect.Pool = pool;
        effect.Play(position);
    }

    public void Play(Vector3 position)
    {
        transform.SetPositionAndRotation(position, Quaternion.identity);
        _remainingTime = _lifetime;
        _isPlaying = true;
        foreach (var particle in _particles)
        {
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(false);
        }
        foreach (var source in _audioSources)
            source.Play();
    }
}
