using UnityEngine;

namespace SpartaPlanet.World
{
    public enum EnvironmentKind { Desert, Glacier, Magma }
    [CreateAssetMenu(menuName="SpartaPlanet/Environment")]
    public sealed class EnvironmentData : ScriptableObject
    {
        public EnvironmentKind kind;
        public Color groundColor=new Color(.75f,.57f,.32f);
        public Color roadColor=new Color(.45f,.32f,.19f);
        public Color obstacleColor=new Color(.3f,.22f,.14f);
        public Color decorationColor=new Color(.9f,.75f,.45f);
        [Range(.02f,.3f)] public float obstacleDensity=.12f;
        [Range(1,3)] public int clusterRadius=2;
        [Range(0,100)] public int decorationCount=40;
        public Sprite obstacleSprite;
    }
}
