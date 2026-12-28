using UnityEngine;

[CreateAssetMenu(menuName = "ToyRPG/Skill")]
public class SkillData : ScriptableObject
{
    [SerializeField] SkillAction _actionTemplate;
    [SerializeField, Min(1)] int _skillID;
    [SerializeField, Min(0f)] float _range = GlobalValues.DefaultTargetRange;

    public SkillAction ActionTemplate => _actionTemplate;
    public int SkillID => _skillID;
    public float Range => _range;
}
