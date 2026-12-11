using UnityEngine;

public class Player : Actor
{
    [SerializeField] bool localPlayer;

    public bool IsLocalPlayer => localPlayer;
    public int? PartyId { get; set; }

    void Start()
    {
        Spawn();
    }

    public override void Spawn()
    {
        base.Spawn();
        if (IsLocalPlayer)
            ActorManager.Instance.SetLocalPlayer(this);
    }

    protected override void Init()
    {
        if (!TryGetComponent<AttackAction>(out _))
            MyDebug.LogError($"Cannot find AttackAction component on {gameObject.name}");

        if (localPlayer)
        {
            if (!TryGetComponent<LocalMoveController>(out _))
                gameObject.AddComponent<LocalMoveController>();
            if (!TryGetComponent<PlayerInput>(out _))
                gameObject.AddComponent<PlayerInput>();
        }
        else if (!TryGetComponent<RemoteMoveController>(out _))
        {
            gameObject.AddComponent<RemoteMoveController>();
        }

        base.Init();
    }

    protected override void OnDeathAnimationEnd()
    {
    }
}
