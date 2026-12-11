using UnityEngine;

public abstract class AnimationController : MonoBehaviour
{
    protected Animator Animator { get; private set; } 

    protected void Awake()
    {
        Animator = GetComponentInChildren<Animator>();

        if (Animator == null)
        {
            MyDebug.LogError($"Cannot find Animator component on {gameObject.name}");
        }
    }
    
    public abstract void UpdateAnimation(ActorSnapshot snapshot);
}
