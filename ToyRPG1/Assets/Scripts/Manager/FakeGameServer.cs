using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Pool;

namespace FakeServer
{
    internal static class FakeGameServer
    {
        static readonly ServerInputHandler _inputHandler = new();
        static readonly ServerAIHandler _aiHandler = new();
        static bool _responseScheduled;

        static bool IsPlaying => ActorManager.HasInstance && GameManager.HasInstance && GameManager.Instance.IsPlaying;

        internal static void SubmitInput(int entityID, PlayerInputCommand command, int combo, SkillCommand? skillCommand)
        {
            if (_inputHandler.TrySubmitInput(entityID, command, combo, skillCommand))
                ScheduleResponse();
        }

        internal static void ClearPendingInput(int entityID)
        {
            _inputHandler.ClearPendingInput(entityID);
        }

        internal static void RegisterAIActor(Actor actor)
        {
            if (_aiHandler.TryRegisterAIActor(actor))
                ScheduleResponse();
        }

        internal static void UnregisterAIActor(int entityID)
        {
            _aiHandler.UnregisterAIActor(entityID);
        }

        internal static void ScheduleTick()
        {
            if (_aiHandler.HasActors)
                ScheduleResponse();
        }

        static void ScheduleResponse()
        {
            if (_responseScheduled)
                return;

            PlayerLoopHelper.AddContinuation(PlayerLoopTiming.PreLateUpdate, SendSnapshots);
            _responseScheduled = true;
        }

        static void SendSnapshots()
        {
            _responseScheduled = false;
            if (!IsPlaying)
            {
                _inputHandler.DiscardPendingInputs();
                return;
            }

            var manager = ActorManager.Instance;
            using (ListPool<ActorSnapshot>.Get(out var snapshots))
            {
                _inputHandler.CollectSnapshots(manager, snapshots);
                _aiHandler.CollectSnapshots(manager, snapshots);

                if (snapshots.Count > 0)
                    manager.AddSnapshots(snapshots);
            }
        }
    }
}
