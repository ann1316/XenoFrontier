using System;
using System.Collections.Generic;
using SpartaPlanet.Combat;
using UnityEngine;

namespace SpartaPlanet.World
{
    [DisallowMultipleComponent, RequireComponent(typeof(CClone), typeof(CMapSurface))]
    public sealed class MapManager : MonoBehaviour
    {
        [SerializeField] private EnvironmentData[] environments;
        [SerializeField] private SpriteRenderer terrain;
        [SerializeField] private DefenseBase station;
        [SerializeField] private Transform rootPrefab;
        [SerializeField] private SpriteRenderer tilePrefab;
        [SerializeField] private MonsterBeacon beaconPrefab;
        [SerializeField, Range(25, 61)] private int width = 33;
        [SerializeField, Range(21, 51)] private int height = 25;
        [SerializeField, Min(.8f)] private float cellSize = 1f;
        private CClone cloning;
        private Transform generatedRoot;
        private readonly List<MonsterBeacon> beacons = new List<MonsterBeacon>();
        public MapLayout Layout
        {
            get; private set;
        }
        public Bounds MapBounds => Layout != null ? Layout.Bounds : terrain.bounds;
        public IReadOnlyList<MonsterBeacon> Beacons => beacons;
        public EnvironmentData[] Environments => environments;
        private void Awake() => cloning = GetComponent<CClone>(); private void OnDestroy()
        {
            if (generatedRoot)
                Destroy(generatedRoot.gameObject);
            beacons.Clear();
            Layout = null;
        }
        public MapLayout Prepare(int stage, int seed)
        {
            if (environments == null || environments.Length != 3 || !station || !terrain || !rootPrefab || !tilePrefab || !beaconPrefab)
                throw new InvalidOperationException("MapManager references are incomplete.");
            // Validate render assets before StageManager clears inventory or destroys the old run.
            if (!terrain.sprite || !tilePrefab.sprite)
                throw new InvalidOperationException("Terrain and tile prefab require Sprite references.");
            if (stage < 1 || width < 25 || width > 61 || height < 21 || height > 51 || float.IsNaN(cellSize) || float.IsInfinity(cellSize))
                throw new InvalidOperationException("Invalid stage or map dimensions.");
            var environment = environments[(stage - 1) % environments.Length];
            if (!environment)
                throw new InvalidOperationException("Missing environment data.");
            if (environment.clusterRadius < 1 || environment.clusterRadius > 3)
                throw new InvalidOperationException("Obstacle cluster radius must be between 1 and 3.");
            return MapLayout.Generate(width | 1, height | 1, Mathf.Max(.8f, cellSize), station.transform.position, seed, stage, environment);
        }
        public bool CanBuild(Vector2 point, float radius, out string reason)
        {
            bool valid = Layout != null && Layout.CanBuild(point, radius);
            reason = valid ? "" : "Cannot build on roads, obstacles or the base safety zone.";
            return valid;
        }
        private SpriteRenderer Visual(string name, Vector2 position, Vector2 scale, Color color, int order, Sprite sprite = null)
        {
            var visual = cloning.Create(tilePrefab, position, Quaternion.identity);
            visual.name = name;
            visual.transform.SetParent(generatedRoot, true);
            if (sprite)
                visual.sprite = sprite;
            var size = visual.sprite.bounds.size;
            visual.transform.localScale = new Vector3(scale.x / size.x, scale.y / size.y, 1);
            visual.color = color;
            visual.sortingOrder = order;
            return visual;
        }
        public void Apply(MapLayout layout)
        {
            if (!layout.Validate(out string error))
                throw new InvalidOperationException(error);
            if (!cloning)
                cloning = GetComponent<CClone>();
            if (generatedRoot)
            {
                generatedRoot.gameObject.SetActive(false);
                Destroy(generatedRoot.gameObject);
            }
            beacons.Clear();
            Layout = layout;
            generatedRoot = cloning.Create(rootPrefab, Vector3.zero, Quaternion.identity);
            generatedRoot.name = "GeneratedMap";
            generatedRoot.SetParent(transform, true);
            terrain.transform.position = new Vector3(layout.Center.x, layout.Center.y, terrain.transform.position.z);
            var spriteSize = terrain.sprite.bounds.size;
            terrain.transform.localScale = new Vector3(layout.Width * layout.CellSize / spriteSize.x, layout.Height * layout.CellSize / spriteSize.y, 1);
            terrain.color = layout.Environment.groundColor;
            terrain.sortingOrder = -30;
            var surface = GetComponent<CMapSurface>();
            bool textured = surface && surface.Apply(terrain, layout);
            var artworkRandom = new System.Random(layout.Seed ^ 8191);
            for (int x = 0; x < layout.Width; x++)
            {
                for (int y = 0; y < layout.Height; y++)
                {
                    Vector2 position = layout.World(x, y);
                    if (layout.Roads[x, y] && !textured)
                    {
                        Visual("Route", position, Vector2.one * layout.CellSize, layout.Environment.roadColor, -20);
                    }
                    if (layout.Blocked[x, y])
                    {
                        Sprite sprite = layout.Environment.PickObstacle(artworkRandom);
                        float size = textured ? Mathf.Lerp(0.92f, 1.08f, (float)artworkRandom.NextDouble()) : 1f;
                        var visual = Visual(layout.Environment.kind + "Obstacle", position, Vector2.one * layout.CellSize * size,
                            textured ? Color.white : layout.Environment.obstacleColor, -10, sprite);
                        visual.flipX = textured && artworkRandom.Next(2) == 0;
                    }
                }
            }
            var rng = new System.Random(layout.Seed ^ 14531);
            for (int i = 0; i < layout.Environment.decorationCount; i++)
            {
                int x = rng.Next(layout.Width), y = rng.Next(layout.Height);
                if (layout.Safe[x, y] || layout.Roads[x, y] || layout.Blocked[x, y])
                    continue;
                Sprite decoration = textured ? layout.Environment.PickDecoration(artworkRandom) : null;
                Vector2 size = decoration ? Vector2.one * layout.CellSize * Mathf.Lerp(0.65f, 1f, (float)artworkRandom.NextDouble()) : new Vector2(.2f, .08f);
                var visual = Visual("GroundDetail", layout.World(x, y), size, decoration ? Color.white : layout.Environment.decorationColor, -25, decoration);
                visual.flipX = decoration && artworkRandom.Next(2) == 0;
            }
            for (int i = 0; i < layout.Beacons.Count; i++)
            {
                var cell = layout.Beacons[i];
                var beacon = cloning.Create(beaconPrefab, layout.World(cell.x, cell.y), Quaternion.identity);
                beacon.transform.SetParent(generatedRoot, true);
                beacon.name = "Beacon_" + (i + 1);
                // Divide the total spawn budget across beacons rather than multiplying it by their count.
                beacon.Configure(station, layout.Routes[i], StageManager.Instance ? StageManager.Instance.StageLevel : 1, layout.Beacons.Count, i);
                beacons.Add(beacon);
            }
        }
    }
}
