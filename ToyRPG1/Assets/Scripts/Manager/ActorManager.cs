using System.Collections.Generic;
using UnityEngine.Pool;

public class ActorManager : SingletonMono<ActorManager>
{
    readonly Dictionary<int, Actor> entities = new();
    readonly Queue<ActorSnapshot> buffers = new();
    readonly List<SkillCommand> skillCommands = new();

    public int LocalPlayerID;
    
    void Update()
    {
        if (!GameManager.Instance.IsPlaying)
            return;

        ApplyPendingSnapshots();

        foreach (var command in skillCommands)
        {
            if (!GameManager.Instance.IsPlaying)
                break;

            if (entities.TryGetValue(command.SourceID, out var actor))
            {
                actor.ApplySkillCommand(command);
            }
        }

        skillCommands.Clear();

        // 스킬 시작 상태를 적용한 뒤 액션을 실행한다.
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
        skillCommands.Clear();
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

    public bool AddSkillCommand(SkillCommand command)
    {
        if (!GameManager.Instance.IsPlaying)
            return false;

        if (entities.ContainsKey(command.SourceID) == false)
        {
            MyDebug.LogWarning($"Cannot find entity ID: {command.SourceID}");
            return false;
        }

        skillCommands.Add(command);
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

            if (snapshot.IsServerSnapshot && snapshot.ServerTick != 0)
            {
                if (snapshot.ServerTick <= actor.LastAppliedServerTick)
                    continue;

                actor.LastAppliedServerTick = snapshot.ServerTick;
            }

            actor.ApplySnapshot(snapshot);
        }
    }
}
