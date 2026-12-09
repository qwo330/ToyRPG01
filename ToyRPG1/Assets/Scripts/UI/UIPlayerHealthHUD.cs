using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(UIActorHealthBar))]
public class UIPlayerHealthHUD : MonoBehaviour
{
    private UIActorHealthBar _healthBar;

    private void Awake()
    {
        _healthBar = GetComponent<UIActorHealthBar>();
    }

    private void OnEnable()
    {
        CombatEventProcessor.Instance.ActorSpawned += HandleSpawned;

        var player = ActorManager.HasInstance ? ActorManager.Instance.GetLocalPlayer() : null;
        if (player != null && player.IsSpawned)
            Bind(player);
    }

    private void OnDisable()
    {
        if (CombatEventProcessor.HasInstance)
            CombatEventProcessor.Instance.ActorSpawned -= HandleSpawned;
    }

    private void HandleSpawned(ActorSpawnEvent e)
    {
        if (e.Actor is Player player && player != null && player.IsLocalPlayer)
            Bind(player);
    }

    private void Bind(Player player)
    {
        _healthBar.Open(new UIHealthBarData(player));
    }
}
