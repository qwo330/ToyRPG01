using FakeServer;
using System.Collections.Generic;
using UnityEngine.Pool;

public class ActorManager : SingletonMono<ActorManager>
{
    readonly Dictionary<int, Actor> entities = new();
    readonly Queue<ActorSnapshot> buffers = new();

    public int LocalPlayerID;
    
    void Update()
    {
        if (!GameManager.Instance.IsPlaying)
            return;

        ApplyPendingSnapshots();

        using (ListPool<Actor>.Get(out var processingActors))
        {
            processingActors.AddRange(entities.Values);
            foreach (var actor in processingActors)
            {
                if (!GameManager.Instance.IsPlaying)
                    break;

                if (actor != null && entities.ContainsKey(actor.EntityID))
                    actor.ProcessActions();
            }
        }

        ApplyPendingSnapshots();
    }

    public override void Reset()
    {
        ClearPendingCommands();
        LocalPlayerID = 0;
    }

    public void StopActors()
    {
        ClearPendingCommands();
        using (ListPool<Actor>.Get(out var stoppingActors))
        {
            stoppingActors.AddRange(entities.Values);
            foreach (var actor in stoppingActors)
            {
                if (actor != null)
                    actor.StopActions();
            }
        }
    }

    public void ClearPendingCommands()
    {
        buffers.Clear();
    }
    
    internal void CancelActorCommands(int entityID)
    {
        FakeGameServer.ClearPendingInput(entityID);

        var count = buffers.Count;
        for (var i = 0; i < count; i++)
        {
            var snapshot = buffers.Dequeue();
            if (snapshot.EntityID != entityID)
                buffers.Enqueue(snapshot);
        }
    }

    public void AddActor(Actor actor)
    {
        if (entities.TryAdd(actor.EntityID, actor))
        {
            MyDebug.Log($"Add Actor, ID: {actor.EntityID}");
        }
    }

    public void RemoveActor(Actor actor)
    {
        if (entities.Remove(actor.EntityID))
        {
            MyDebug.Log($"Remove Actor, ID: {actor.EntityID}");
        }
    }

    public Actor GetActor(int entityID)
    {
        return entities.GetValueOrDefault(entityID);
    }

    public Player GetLocalPlayer() => GetActor(LocalPlayerID) as Player;

    public void SetLocalPlayer(Player player)
    {
        LocalPlayerID = player.EntityID;
    }
    
    public void AddSnapshots(List<ActorSnapshot> snapshots)
    {
        foreach (var s  in snapshots)
        {
            AddSnapshot(s);
        }
    }
    
    public bool AddSnapshot(ActorSnapshot s)
    {
        if (!GameManager.Instance.IsPlaying)
            return false;

        if (!entities.ContainsKey(s.EntityID))
        {
            MyDebug.LogWarning($"Cannot find entity ID: {s.EntityID}");
            return false;
        }

        buffers.Enqueue(s);
        return true;
    }

    void ApplyPendingSnapshots()
    {
        while (buffers.TryDequeue(out var snapshot))
        {
            if (!GameManager.Instance.IsPlaying)
            {
                buffers.Clear();
                return;
            }

            if (!entities.TryGetValue(snapshot.EntityID, out var actor) || actor == null || !actor.CanAct)
                continue;

            var command = snapshot.SkillCommand;
            // 이전 요청의 시전 승인이 같은 프레임의 이동 예측보다 먼저 도착할 수 있다.
            if (!snapshot.IsServerSnapshot && !CanApplyLocalPrediction(actor, snapshot))
                continue;

            var hasServerTick = snapshot.IsServerSnapshot && snapshot.ServerTick != 0;
            if (hasServerTick && snapshot.ServerTick <= actor.LastAppliedServerTick)
                continue;

            if (command.HasValue && !actor.TryAcceptCommand(command.Value))
                continue;

            if (hasServerTick)
                actor.LastAppliedServerTick = snapshot.ServerTick;

            actor.ApplySnapshot(snapshot);
        }
    }

    static bool CanApplyLocalPrediction(Actor actor, ActorSnapshot snapshot)
    {
        return actor is Player { IsLocalPlayer: true }
            && snapshot.State == ActorState.Move
            && !snapshot.SkillCommand.HasValue
            && !actor.Snapshot.IsUninterruptible;
    }
}
