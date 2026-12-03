using UnityEngine;

namespace SpartaPlanet.World
{
    public enum EnvironmentKind
    {
        Desert, Glacier, Magma
    }
    [CreateAssetMenu(menuName = "SpartaPlanet/Environment")]
    public sealed class EnvironmentData : ScriptableObject
    {
        public EnvironmentKind kind;
        public Color groundColor = new Color(.75f, .57f, .32f);
        public Color roadColor = new Color(.45f, .32f, .19f);
        public Color obstacleColor = new Color(.3f, .22f, .14f);
        public Color decorationColor = new Color(.9f, .75f, .45f);
        [Range(.02f, .3f)] public float obstacleDensity = .12f;
        [Range(1, 3)] public int clusterRadius = 2;
        [Range(0, 100)] public int decorationCount = 40;
        public Sprite obstacleSprite;

        [Header("Terrain artwork")]
        [SerializeField] private Material surfaceMaterial;
        [SerializeField] private Texture2D groundTexture;
        [SerializeField] private Texture2D roadTexture;
        [SerializeField] private Sprite[] obstacleSprites;
        [SerializeField] private Sprite[] decorationSprites;
        [SerializeField, Range(1.2f, 2.65f)] private float roadWidthCells = 2.5f;
        [SerializeField, Range(0.08f, 0.2f)] private float roadFeatherCells = 0.16f;
        [SerializeField, Range(2f, 8f)] private float textureSizeCells = 4f;

        public Material SurfaceMaterial => surfaceMaterial;
        public Texture2D GroundTexture => groundTexture;
        public Texture2D RoadTexture => roadTexture;
        public float RoadWidthCells => Mathf.Clamp(roadWidthCells, 1.2f, 2.65f);
        public float RoadFeatherCells => Mathf.Clamp(roadFeatherCells, 0.08f, 0.2f);
        public float TextureSizeCells => Mathf.Clamp(textureSizeCells, 2f, 8f);

        public Sprite PickObstacle(System.Random random)
        {
            return PickSprite(obstacleSprites, random, obstacleSprite);
        }

        public Sprite PickDecoration(System.Random random)
        {
            return PickSprite(decorationSprites, random, null);
        }

        private static Sprite PickSprite(Sprite[] sprites, System.Random random, Sprite fallback)
        {
            if (sprites == null || sprites.Length == 0)
            {
                return fallback;
            }

            var sprite = sprites[random.Next(sprites.Length)];
            return sprite ? sprite : fallback;
        }
    }
}
