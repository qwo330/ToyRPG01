using UnityEngine;

[CreateAssetMenu(menuName = "ToyRPG/UI Settings")]
public class UISettings : ScriptableObject
{
    [SerializeField, Min(0f)] private float uiDisplayDuration = 10f;

    public float OverlayDisplayDuration => Mathf.Max(0f, uiDisplayDuration);
}
