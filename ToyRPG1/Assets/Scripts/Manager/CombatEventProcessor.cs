using System;

public class CombatEventProcessor : SingletonMono<CombatEventProcessor>
{
    public event Action<ActorSpawnEvent> ActorSpawned;
    public event Action<ActorDespawnEvent> ActorDespawned;
    public event Action<ActorDeadEvent> ActorDied;
    public event Action<ActorHPChangedEvent> HealthChanged;
    public event Action<ActorHPChangedEvent> CombatFeedbackRequested;

    public void Process(ActorSpawnEvent e)
    {
        ActorSpawned?.Invoke(e);
    }

    public void Process(ActorHPChangedEvent e)
    {
        HealthChanged?.Invoke(e);

        if (e.Actor == null || !e.Actor.IsSpawned || !IsCombatFeedbackAllowed(e.Instigator))
            return;

        CombatFeedbackRequested?.Invoke(e);
    }

    public void Process(ActorDeadEvent e)
    {
        ActorDied?.Invoke(e);
    }

    public void Process(ActorDespawnEvent e)
    {
        ActorDespawned?.Invoke(e);
    }

    private static bool IsCombatFeedbackAllowed(Actor instigator)
    {
        if (instigator == null || instigator is not Player player || !ActorManager.HasInstance)
            return false;

        var localPlayer = ActorManager.Instance.GetLocalPlayer();
        if (localPlayer == null)
            return false;

        return player == localPlayer ||
            (localPlayer.PartyId.HasValue && player.PartyId == localPlayer.PartyId);
    }
}
