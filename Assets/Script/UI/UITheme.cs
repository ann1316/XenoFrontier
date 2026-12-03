using SpartaPlanet.Combat;
using SpartaPlanet.Research;
using UnityEngine;

public enum UIFrameKind
{
    Panel, Cyan, Amber, Violet, Slot, Selected, Track, Fill
}

/// <summary>Inspector-authored shared art. Contains presentation data, never gameplay rules.</summary>
[CreateAssetMenu(menuName = "SpartaPlanet/UI Theme", fileName = "FrontierUI")]
public sealed class UITheme : ScriptableObject
{
    [SerializeField] private Font font;
    [SerializeField] private Sprite[] frames = new Sprite[8];
    [SerializeField] private Sprite[] icons = new Sprite[12];

    public Font Font => font;
    public Sprite Frame(UIFrameKind kind) => frames[(int)kind];
    public Sprite Icon(int index) => index >= 0 && index < icons.Length ? icons[index] : null;
    public Sprite TurretIcon(TurretKind kind) => Icon(4 + (int)kind);

    public Sprite UpgradeIcon(ResearchDefinition definition)
    {
        if (!definition || definition.effects.Length == 0)
            return Icon(2);
        switch (definition.effects[0].kind)
        {
            case ResearchEffectKind.AllTurretDamage:
                return Icon(8);
            case ResearchEffectKind.AllTurretFireRate:
                return Icon(9);
            case ResearchEffectKind.MiningSpeed:
                return Icon(10);
            case ResearchEffectKind.AdditionalProjectileDamage:
                return Icon(11);
            case ResearchEffectKind.ResearchSpecimenReward:
                return Icon(1);
            default:
                return Icon(2);
        }
    }

    public static string TurretName(TurretKind kind)
    {
        switch (kind)
        {
            case TurretKind.Basic:
                return "기본 포탑";
            case TurretKind.Explosive:
                return "폭발 포탑";
            case TurretKind.Chain:
                return "전달 포탑";
            case TurretKind.Slow:
                return "감속 포탑";
            default:
                return kind.ToString();
        }
    }
}
