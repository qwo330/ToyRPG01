namespace FakeServer
{
    public abstract class ServerActorBrain
    {
        protected Actor Actor { get; }
        internal abstract bool IsReady { get; }

        protected ServerActorBrain(Actor actor)
        {
            Actor = actor;
        }

        internal abstract bool TryTick(out Command command, out SkillCommand? skillCommand);
    }
}
