using System.Collections.Generic;
using UnityEngine;

namespace FakeServer
{
    internal sealed class ServerInputHandler
    {
        readonly Dictionary<int, PlayerRequest> _pendingInputs = new();

        internal bool TrySubmitInput(int entityID, PlayerInputCommand command, int combo, SkillCommand? skillCommand)
        {
            if (command.State is not (ActorState.Idle or ActorState.Move or ActorState.Attack))
                return false;

            _pendingInputs.TryGetValue(entityID, out var request);
            request.HasInput = true;
            request.Input = command;
            request.Combo = combo;
            request.Attack = skillCommand;
            _pendingInputs[entityID] = request;
            return true;
        }

        internal bool TrySubmitCast(int entityID, SkillCommand command)
        {
            _pendingInputs.TryGetValue(entityID, out var request);
            if (!ServerSkillHandler.TryRegisterCastRequest(entityID, command, request.Cast))
                return false;

            request.Cast = command;
            _pendingInputs[entityID] = request;
            return true;
        }

        internal bool TrySubmitCastEnd(SkillCommand command, Quaternion rotation)
        {
            _pendingInputs.TryGetValue(command.EntityID, out var request);
            if (!ServerSkillHandler.IsNewCastRequest(command, request.CastEnd))
                return false;

            request.CastEnd = command;
            request.CastEndRotation = rotation;
            _pendingInputs[command.EntityID] = request;
            return true;
        }

        internal void ClearPendingInput(int entityID)
        {
            _pendingInputs.Remove(entityID);
        }

        internal void DiscardPendingInputs()
        {
            foreach (var input in _pendingInputs)
            {
                if (input.Value.Cast is { } cast && ActorManager.HasInstance)
                    ServerSkillHandler.RejectCast(ActorManager.Instance.GetActor(input.Key)?.SkillController, cast);
            }
            _pendingInputs.Clear();
        }

        internal void CollectSnapshots(ActorManager manager, List<ActorSnapshot> snapshots)
        {
            foreach (var input in _pendingInputs)
            {
                var actor = manager.GetActor(input.Key);
                if (actor != null && TryResolveInput(actor, input.Value, out var snapshot))
                    snapshots.Add(snapshot);
            }
            _pendingInputs.Clear();
        }

        bool TryResolveInput(Actor actor, PlayerRequest request, out ActorSnapshot snapshot)
        {
            snapshot = default;
            var skills = actor.SkillController;
            if (!actor.CanAct)
            {
                ServerSkillHandler.RejectCast(skills, request.Cast);
                return false;
            }

            var input = request.Input;
            var command = request.Attack;
            if (!ServerSkillHandler.TryResolveCast(actor, request.Cast, request.CastEnd, request.CastEndRotation, ref input, ref command))
            {
                if (!request.HasInput || (skills != null && skills.IsUsingSkill))
                    return false;

                if (command is { } attack && !ServerCombatHandler.IsValidPlayerAttack(actor, input.State, request.Combo, attack))
                    return false;
            }

            // 이동은 로컬에서 충돌과 중력까지 처리한 결과를 더미 응답으로 사용한다.
            snapshot = new ActorSnapshot
            {
                EntityID = actor.EntityID,
                Position = actor.transform.position,
                Rotation = input.State == ActorState.Move ? actor.transform.rotation : input.LookRotation,
                State = input.State,
                Combo = input.State == ActorState.Attack ? request.Combo : 0,
                SkillID = command?.SkillID ?? 0,
                SkillCommand = command,
                IsServerSnapshot = true
            };
            return true;
        }

        struct PlayerRequest
        {
            public bool HasInput;
            public PlayerInputCommand Input;
            public int Combo;
            public SkillCommand? Attack;
            public SkillCommand? Cast;
            public SkillCommand? CastEnd;
            public Quaternion CastEndRotation;
        }
    }
}
