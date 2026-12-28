public interface IMove : IAction
{
    public float WalkSpeed { get; }
    public float RotSpeed { get; }
    public float Acceleration { get; }
}