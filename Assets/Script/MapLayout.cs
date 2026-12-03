using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.World
{
    // Pure generation result: never stores mutable run data in EnvironmentData assets.
    public sealed class MapLayout
    {
        public readonly int Width, Height, Seed, Difficulty;
        public readonly float CellSize;
        public readonly Vector2 Center;
        public readonly bool[,] Roads, Blocked, Safe;
        public readonly List<Vector2Int> Beacons = new List<Vector2Int>();
        public readonly List<Vector2[]> Routes = new List<Vector2[]>();
        public EnvironmentData Environment
        {
            get;
        }
        public int BuildSites
        {
            get; private set;
        }
        public Bounds Bounds => new Bounds(Center, new Vector3(Width * CellSize, Height * CellSize, 1));
        public MapLayout(int width, int height, float size, Vector2 center, int seed, int difficulty, EnvironmentData environment)
        {
            Width = width;
            Height = height;
            CellSize = size;
            Center = center;
            Seed = seed;
            Difficulty = difficulty;
            Environment = environment;
            Roads = new bool[width, height];
            Blocked = new bool[width, height];
            Safe = new bool[width, height];
        }
        public bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public Vector2 World(int x, int y) => Center + new Vector2((x - Width / 2) * CellSize, (y - Height / 2) * CellSize);
        public Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.RoundToInt((p.x - Center.x) / CellSize) + Width / 2, Mathf.RoundToInt((p.y - Center.y) / CellSize) + Height / 2);
        public bool CanBuild(Vector2 p, float radius)
        {
            Vector2Int lo = Cell(p - Vector2.one * (radius + CellSize * .5f)), hi = Cell(p + Vector2.one * (radius + CellSize * .5f));
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                {
                    if (!Inside(x, y))
                        return false;
                    Vector2 d = p - World(x, y);
                    float dx = Mathf.Max(Mathf.Abs(d.x) - CellSize * .5f, 0), dy = Mathf.Max(Mathf.Abs(d.y) - CellSize * .5f, 0);
                    if (dx * dx + dy * dy <= radius * radius && (Blocked[x, y] || Roads[x, y] || Safe[x, y]))
                        return false;
                }
            return true;
        }
        public bool Validate(out string reason)
        {
            reason = "";
            var seen = new bool[Width, Height];
            var queue = new Queue<Vector2Int>();
            var origin = new Vector2Int(Width / 2, Height / 2);
            queue.Enqueue(origin);
            seen[origin.x, origin.y] = true;
            var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in directions)
                {
                    var n = p + d;
                    if (Inside(n.x, n.y) && !seen[n.x, n.y] && !Blocked[n.x, n.y])
                    {
                        seen[n.x, n.y] = true;
                        queue.Enqueue(n);
                    }
                }
            }
            foreach (var b in Beacons)
                if (!seen[b.x, b.y])
                {
                    reason = "Disconnected beacon";
                    return false;
                }
            foreach (var route in Routes)
                foreach (var point in route)
                {
                    var c = Cell(point);
                    if (!Inside(c.x, c.y) || Blocked[c.x, c.y] || !Roads[c.x, c.y])
                    {
                        reason = "Invalid route";
                        return false;
                    }
                }
            BuildSites = 0;
            for (int x = 2; x < Width - 2; x++)
                for (int y = 2; y < Height - 2; y++)
                    if (seen[x, y] && CanBuild(World(x, y), .65f))
                        BuildSites++;
            if (BuildSites < 30)
            {
                reason = "Insufficient construction space";
                return false;
            }
            return true;
        }
        public static MapLayout Generate(int width, int height, float size, Vector2 center, int seed, int difficulty, EnvironmentData environment)
        {
            var m = new MapLayout(width, height, size, center, seed, difficulty, environment);
            var rng = new System.Random(seed);
            var origin = new Vector2Int(width / 2, height / 2);
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    if (Vector2Int.Distance(new Vector2Int(x, y), origin) <= 4)
                        m.Safe[x, y] = true;
            var candidates = new List<Vector2Int>();
            for (int x = 3; x < width - 3; x += 3)
            {
                candidates.Add(new Vector2Int(x, 2));
                candidates.Add(new Vector2Int(x, height - 3));
            }
            for (int y = 3; y < height - 3; y += 3)
            {
                candidates.Add(new Vector2Int(2, y));
                candidates.Add(new Vector2Int(width - 3, y));
            }
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var p = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = p;
            }
            int count = Mathf.Clamp(2 + (difficulty - 1) / 2, 2, 6);
            foreach (var candidate in candidates)
            {
                bool spaced = true;
                foreach (var b in m.Beacons)
                    if (Vector2Int.Distance(candidate, b) < 5)
                        spaced = false;
                if (spaced)
                    m.Beacons.Add(candidate);
                if (m.Beacons.Count == count)
                    break;
            }
            foreach (var beacon in m.Beacons)
            {
                var route = new List<Vector2>();
                var p = beacon;
                // Monotonic randomized grid walk: always progresses toward the base, never loops.
                while (true)
                {
                    route.Add(m.World(p.x, p.y));
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            if (m.Inside(p.x + dx, p.y + dy))
                                m.Roads[p.x + dx, p.y + dy] = true;
                    if (p == origin)
                        break;
                    bool horizontal = p.x != origin.x && (p.y == origin.y || rng.Next(2) == 0);
                    if (horizontal)
                        p.x += Math.Sign(origin.x - p.x);
                    else
                        p.y += Math.Sign(origin.y - p.y);
                }
                m.Routes.Add(route.ToArray());
            }
            int desired = Mathf.RoundToInt(width * height * Mathf.Min(.28f, environment.obstacleDensity + .002f * (difficulty - 1))), placed = 0;
            for (int attempt = 0; attempt < width * height * 4 && placed < desired; attempt++)
            {
                int cx = rng.Next(1, width - 1), cy = rng.Next(1, height - 1), r = rng.Next(1, environment.clusterRadius + 1);
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if (dx * dx + dy * dy > r * r || !m.Inside(x, y) || m.Safe[x, y] || m.Roads[x, y] || m.Blocked[x, y] || placed >= desired)
                            continue;
                        m.Blocked[x, y] = true;
                        placed++;
                    }
            }
            if (!m.Validate(out _))
            {
                // Bounded fallback keeps the already-connected roads and removes obstructing terrain.
                Array.Clear(m.Blocked, 0, m.Blocked.Length);
                if (!m.Validate(out var error))
                    throw new InvalidOperationException(error);
            }
            return m;
        }
    }
}
