using System.Collections.Generic;
using R3;
using UnityEngine;

public class HitFlash : MonoBehaviour
{
    static readonly int FlashAmountID = Shader.PropertyToID("_HitFlashAmount");
    static readonly int FlashColorID = Shader.PropertyToID("_HitFlashColor");

    [SerializeField, Min(0.01f)] float _duration = 0.1f;
    [SerializeField, Range(0f, 1f)] float _intensity = 0.85f;
    [SerializeField] Color _flashColor = Color.white;

    readonly List<RendererBinding> _bindings = new();
    MaterialPropertyBlock _propertyBlock;
    Actor _actor;
    float _remainingTime;

    void Awake()
    {
        if (!TryGetComponent(out _actor))
        {
            MyDebug.LogError($"Cannot find Actor component on {gameObject.name}");
            enabled = false;
            return;
        }

        _propertyBlock = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponentInParent<Actor>() != _actor)
                continue;

            var materials = r.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m != null && m.HasProperty(FlashAmountID) && m.HasProperty(FlashColorID))
                    _bindings.Add(new RendererBinding(r, i));
            }
        }

        if (_bindings.Count == 0)
        {
            MyDebug.LogError($"HitFlash-compatible material is not set on {gameObject.name}");
            enabled = false;
            return;
        }

        _actor.OnHit.Subscribe(_ => PlayFlash()).AddTo(this);
        _actor.OnSpawned.Subscribe(_ => ResetFlash()).AddTo(this);
        _actor.OnDespawned.Subscribe(_ => ResetFlash()).AddTo(this);
        _actor.OnDead.Subscribe(_ => ResetFlash()).AddTo(this);
    }

    void Update()
    {
        if (_remainingTime <= 0f)
            return;

        _remainingTime = Mathf.Max(0f, _remainingTime - Time.deltaTime);
        SetFlashAmount(_intensity * Mathf.Clamp01(_remainingTime / _duration));
    }

    void OnDisable()
    {
        ResetFlash();
    }

    void PlayFlash()
    {
        if (!isActiveAndEnabled || !_actor.CanAct)
            return;

        _remainingTime = Mathf.Max(0.01f, _duration);
        SetFlashAmount(_intensity);
    }

    void ResetFlash()
    {
        _remainingTime = 0f;
        SetFlashAmount(0f);
    }

    void SetFlashAmount(float amount)
    {
        foreach (var binding in _bindings)
        {
            if (binding.Renderer == null)
                continue;

            binding.Renderer.GetPropertyBlock(_propertyBlock, binding.MaterialIndex);
            _propertyBlock.SetFloat(FlashAmountID, amount);
            _propertyBlock.SetColor(FlashColorID, _flashColor);
            binding.Renderer.SetPropertyBlock(_propertyBlock, binding.MaterialIndex);
        }
    }

    readonly struct RendererBinding
    {
        public RendererBinding(Renderer renderer, int materialIndex)
        {
            Renderer = renderer;
            MaterialIndex = materialIndex;
        }

        public Renderer Renderer { get; }
        public int MaterialIndex { get; }
    }
}
