using UnityEngine;

namespace FakeServer
{
    internal static class ServerSkillHandler
    {
        internal static bool TryRegisterCastRequest(int entityID, SkillCommand command, SkillCommand? previous)
        {
            if (command.EntityID != entityID || command.SkillID <= 0 || command.Target.Type != SkillTargetType.Direction)
                return false;

            var actor = ActorManager.Instance.GetActor(entityID);
            if (actor == null || !actor.CanAct || actor.SkillController == null)
                return false;

            if (!IsNewCastRequest(command, previous))
                return false;

            return actor.SkillController.TryRegisterCastRequest(command);
        }

        internal static bool IsNewCastRequest(SkillCommand command, SkillCommand? previous)
        {
            return !previous.HasValue || previous.Value.Sequence < command.Sequence;
        }

        internal static bool TryResolveCast(Actor actor, SkillCommand? cast, SkillCommand? castEnd, Quaternion castEndRotation,
            ref PlayerInputCommand input, ref SkillCommand? command)
        {
            var skills = actor.SkillController;
            if (castEnd is { } end && skills != null && skills.TryCompleteCast(end))
            {
                input.State = ActorState.Idle;
                input.LookRotation = castEndRotation;
                command = null;
                return true;
            }

            if (cast is { } start && skills != null && skills.TryApproveCast(start))
            {
                input.State = ActorState.Skill;
                input.LookRotation = QuaternionExtensions.SafeLookRotation(start.Target.Direction, actor.transform.rotation);
                command = start;
                return true;
            }

            RejectCast(skills, cast);
            return false;
        }

        internal static void RejectCast(SkillController skills, SkillCommand? cast)
        {
            if (cast is { } rejected)
                skills?.RejectCast(rejected.Sequence);
        }
    }
}
