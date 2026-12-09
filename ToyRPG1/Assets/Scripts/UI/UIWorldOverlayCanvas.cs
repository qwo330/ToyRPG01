using System.Collections.Generic;
using UnityEngine;

public sealed class UIWorldOverlayCanvas : UICanvas
{
    [SerializeField] private UIOverlayHealthBar _healthBarPrefab;

    private readonly Dictionary<Actor, UIOverlayHealthBar> _healthBars = new();

    private MyObjectPool<UIOverlayHealthBar> _healthBarPool;
    private CombatEventProcessor _combatEvents;

    protected override void OnEnable()
    {
        base.OnEnable();

        if (_healthBarPrefab == null || !_healthBarPrefab.TryGetComponent<UIWorldOverlayFollower>(out _))
        {
            Debug.LogError("WorldOverlayCanvas requires a health bar prefab with a follower.", this);
            return;
        }

        if (UIManager.Instance.Settings == null)
            return;

        _healthBarPool ??= new MyObjectPool<UIOverlayHealthBar>(_healthBarPrefab);
        _combatEvents = CombatEventProcessor.Instance;
        if (_combatEvents == null)
            return;

        _combatEvents.CombatFeedbackRequested += HandleCombatFeedback;
    }

    protected override void OnDisable()
    {
        if (_combatEvents != null)
        {
            _combatEvents.CombatFeedbackRequested -= HandleCombatFeedback;
            _combatEvents = null;
        }
        
        var views = new List<UIOverlayHealthBar>(_healthBars.Values);
        _healthBars.Clear();
        foreach (var view in views)
        {
            if (view != null)
                view.Close();
        }

        base.OnDisable();
    }

    private void HandleCombatFeedback(ActorHPChangedEvent e)
    {
        if (e.Actor is not Enemy enemy || e.CurrentHP <= 0)
            return;
        
        if (UIManager.Instance.Settings.OverlayDisplayDuration <= 0f)
            return;

        if (_healthBars.TryGetValue(enemy, out var val) && val != null)
        {
            val.RefreshDisplayTime();
            return;
        }

        var bar = _healthBarPool.Get();
        if (bar == null)
            return;

        bar.transform.SetParent(transform, false);
        _healthBars[enemy] = bar;
        bar.Show(new UIHealthBarData(enemy), RemoveHealthBar);
    }

    private void RemoveHealthBar(Actor actor, UIOverlayHealthBar view)
    {
        if (_healthBars.TryGetValue(actor, out var currentView) && ReferenceEquals(currentView, view))
            _healthBars.Remove(actor);
    }
}
