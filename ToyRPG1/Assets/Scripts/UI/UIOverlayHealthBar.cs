using System;
using R3;
using UnityEngine;

public sealed class UIOverlayHealthBar : UIActorHealthBar, IPoolReturnReceiver
{
    private Action _returnToPool;
    private Action<Actor, UIOverlayHealthBar> _onReleased;
    private IDisposable _deathSubscription;
    private IDisposable _despawnSubscription;
    private float _hideAt;

    private void Update()
    {
        if (IsOpen && (Time.timeAsDouble >= _hideAt || CurrentViewData?.Actor == null))
            Close();
    }

    protected override void OnClose()
    {
        base.OnClose();
        ReleaseDisplay(CurrentViewData?.Actor);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        ReleaseDisplay(CurrentViewData?.Actor);
    }

    void IPoolReturnReceiver.BindPoolReturn(Action returnToPool)
    {
        _returnToPool = returnToPool;
        _currentPhase = UIShowPhase.None;
    }

    internal void Show(UIHealthBarData viewData, Action<Actor, UIOverlayHealthBar> onReleased)
    {
        _onReleased = onReleased;

        try
        {
            var actor = viewData.Actor;
            GetComponent<UIWorldOverlayFollower>().SetTarget(actor.gameObject);
            RefreshDisplayTime();
            _deathSubscription = actor.OnDead.Subscribe(_ => Close());
            _despawnSubscription = actor.OnDespawned.Subscribe(_ => Close());
            Open(viewData);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            ReleaseDisplay(viewData?.Actor);
            Close();
        }
    }

    internal void RefreshDisplayTime()
    {
        _hideAt = Time.time + UIManager.Instance.Settings.OverlayDisplayDuration;
    }

    protected override void Dispose()
    {
        var returnToPool = _returnToPool;
        _returnToPool = null;

        if (returnToPool == null)
            base.Dispose();
        else
            returnToPool();
    }

    private void ReleaseDisplay(Actor actor)
    {
        _deathSubscription?.Dispose();
        _deathSubscription = null;
        _despawnSubscription?.Dispose();
        _despawnSubscription = null;

        var onReleased = _onReleased;
        _onReleased = null;
        if (actor is not null)
            onReleased?.Invoke(actor, this);
    }
}
