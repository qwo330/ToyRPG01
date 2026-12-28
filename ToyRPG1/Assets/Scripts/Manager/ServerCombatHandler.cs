namespace FakeServer
{
    internal static class ServerCombatHandler
    {
        internal static bool IsValidPlayerAttack(Actor actor, ActorState state, int combo, SkillCommand command)
        {
            return state == ActorState.Attack && command.EntityID == actor.EntityID
                && command.SkillID == 0 && command.ComboIndex == combo;
        }

        internal static bool IsValidAIActorAttack(Actor actor, ActorState state, SkillCommand command, ActorManager manager)
        {
            var target = manager.GetActor(command.Target.ActorID);
            return state == ActorState.Attack && command.EntityID == actor.EntityID && command.SkillID == 0
                && command.Target.Type == SkillTargetType.Actor && target != null && target.CanAct;
        }
    }
}
