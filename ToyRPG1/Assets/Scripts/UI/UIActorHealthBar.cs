using System;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class UIActorHealthBar : UIBase<UIHealthBarData>
{
    [SerializeField] private Slider _slider;
    [SerializeField] private TMP_Text _healthText;

    public Slider Slider => _slider;
    public TMP_Text HealthText => _healthText;

    private IDisposable _healthSubscription;

    protected override void ApplyViewData(UIHealthBarData viewData)
    {
        DisposeHealthSubscription();

        var actor = viewData.Actor;
        if (actor == null)
        {
            SetHealth(0, 0);
            return;
        }

        SetHealth(actor.HP, actor.MaxHP);
        _healthSubscription = actor.OnHealthChanged.Subscribe(e => SetHealth(e.CurrentHP, e.MaxHP));
    }

    protected override void OnClose()
    {
        DisposeHealthSubscription();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        DisposeHealthSubscription();
    }

    private void SetHealth(int hp, int maxHp)
    {
        var maximum = Mathf.Max(0, maxHp);
        var current = Mathf.Clamp(hp, 0, maximum);
        var fillRatio = maximum > 0 ? (float)current / maximum : 0f;
        _slider.SetValueWithoutNotify(fillRatio);
        if (_healthText != null)
            _healthText.text = $"{current} / {maximum}";
    }

    private void DisposeHealthSubscription()
    {
        _healthSubscription?.Dispose();
        _healthSubscription = null;
    }
}
