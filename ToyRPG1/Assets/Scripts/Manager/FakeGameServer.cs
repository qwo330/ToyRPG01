using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine.Pool;

internal static class FakeGameServer
{
    static readonly Dictionary<int, (PlayerInputCommand Command, int Combo)> pendingInputs = new();
    static bool _responseScheduled;

    internal static void SubmitInput(int entityID, PlayerInputCommand command, int combo)
    {
        pendingInputs[entityID] = (command, combo);
        if (_responseScheduled)
            return;

        PlayerLoopHelper.AddContinuation(PlayerLoopTiming.PreLateUpdate, SendSnapshots);
        _responseScheduled = true;
    }

    static void ClearPendingInputs()
    {
        pendingInputs.Clear();
    }

    static void SendSnapshots()
    {
        _responseScheduled = false;
        if (pendingInputs.Count == 0)
            return;

        if (!ActorManager.HasInstance)
        {
            ClearPendingInputs();
            return;
        }

        var manager = ActorManager.Instance;
        using (ListPool<ActorSnapshot>.Get(out var snapshots))
        {
            foreach (var input in pendingInputs)
            {
                var actor = manager.GetActor(input.Key);
                if (actor == null || !actor.CanAct)
                    continue;

                var (command, combo) = input.Value;
                snapshots.Add(new ActorSnapshot
                {
                    EntityID = input.Key,
                    Position = actor.transform.position,
                    Rotation = actor.transform.rotation,
                    State = command.State,
                    Combo = combo,
                    IsServerSnapshot = true,
                });
            }

            ClearPendingInputs();
            
            if (snapshots.Count > 0)
                manager.AddSnapshots(snapshots);
        }
    }
}
