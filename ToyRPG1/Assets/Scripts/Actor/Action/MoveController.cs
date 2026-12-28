using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public abstract class MoveController : MonoBehaviour, IMove
{
    public ActorSnapshot Snapshot { get; private set; }
    
    public float WalkSpeed => Actor.GetWalkSpeed();
    public float RotSpeed => Actor.GetRotationSpeed();
    public float Acceleration => Actor.GetAcceleration();

    protected Actor Actor { get; private set; }

    CharacterController controller;
    Vector3 currentVelocity;

    void Awake()
    {
        if (!TryGetComponent(out Actor actor))
        {
            MyDebug.LogError($"Cannot find Actor component on {gameObject.name}");
            enabled = false;
            return;
        }

        Actor = actor;
        controller = GetComponent<CharacterController>();
    }

    public void Init(ActorData data)
    {
    }

    public virtual void Apply(ActorSnapshot snapshot)
    {
        Snapshot = snapshot;

        if (snapshot.State.IsStationary())
            currentVelocity = new Vector3(0f, currentVelocity.y, 0f);
        else if (snapshot.State != ActorState.Move)
            ResetMotion();
    }

    public virtual bool CanProcess()
    {
        return isActiveAndEnabled && Actor.CanAct;
    }

    public abstract void Process();

    protected void MoveWithVelocity(Vector3 targetVelocity)
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (controller == null)
            return;

        currentVelocity = CalculateVelocity(currentVelocity, targetVelocity, Acceleration, controller.isGrounded);
        controller.Move(currentVelocity * Time.deltaTime);
    }

    internal static Vector3 CalculateVelocity(Vector3 velocity, Vector3 targetVelocity, float acceleration, bool grounded)
    {
        var result = Vector3.Lerp(velocity, targetVelocity, acceleration * Time.deltaTime);
        result.y = grounded && velocity.y < 0f
            ? GlobalValues.GroundedForce
            : velocity.y + GlobalValues.Gravity * Time.deltaTime;
        return result;
    }

    protected void SyncTransform(Vector3 position, Quaternion rotation)
    {
        SetTransformPose(position, rotation);
        ResetMotion();
    }

    protected void SetTransformPose(Vector3 position, Quaternion rotation)
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (controller == null)
        {
            transform.SetPositionAndRotation(position, rotation);
            return;
        }

        var wasEnabled = controller.enabled;
        if (wasEnabled)
            controller.enabled = false;

        transform.SetPositionAndRotation(position, rotation);

        if (wasEnabled)
            controller.enabled = true;
    }

    protected void ResetMotion()
    {
        currentVelocity = Vector3.zero;
    }

    protected void Rotate(Quaternion targetRot)
    {
        var dot = Quaternion.Dot(transform.rotation, targetRot);
        if (dot >= GlobalValues.RotationAlignmentDotThreshold)
            return;
        
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, RotSpeed * Time.deltaTime);
    }
}
