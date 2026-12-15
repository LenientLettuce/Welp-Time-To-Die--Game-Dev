using System.Collections.Generic;
using UnityEngine;

namespace WelpTimeToDie.Levels
{
    /// <summary>Carves two traversable lanes and short side passages before a reserved boss room.</summary>
    internal sealed class BranchingCaveBuilder
    {
        public const int MinimumWidth = 56;
        public const int RequiredDepth = 19;
        private const int DesignWidth = 64;

        private readonly TerrainHeightMap source;
        private readonly int width;
        private readonly int roomFloor;
        private readonly System.Random random;
        private readonly HashSet<Vector3Int> passages = new HashSet<Vector3Int>();

        public BranchingCaveBuilder(TerrainHeightMap source, int width)
        {
            this.source = source;
            this.width = width;
            roomFloor = source.GetColumnHeight(width);
            random = new System.Random(TerrainHeightGenerator.HashSeed(source.Seed + "/caves"));
        }

        public IReadOnlyList<TerrainFeature> Build(out TerrainHeightMap heightMap)
        {
            // Keep flat takeoffs and landings at each pit. Vary the terrain between them.
            int upperShelf = 3 + Variation();
            int lowerShelf = -10 + random.Next(0, 2);
            int[] upper = MakeFloor(new Vector2Int(0, 0), new Vector2Int(27, 0),
                new Vector2Int(34, 4 + Variation()), new Vector2Int(42, upperShelf),
                new Vector2Int(53, upperShelf), new Vector2Int(62, 7), new Vector2Int(64, 7));
            int[] lower = MakeFloor(new Vector2Int(10, -6), new Vector2Int(18, -9),
                new Vector2Int(29, -9), new Vector2Int(32, lowerShelf),
                new Vector2Int(42, lowerShelf), new Vector2Int(46, -7),
                new Vector2Int(54, -6), new Vector2Int(60, 0), new Vector2Int(64, 0));

            CarveLane(upper, 0);
            CarveLane(lower, 10);
            for (int x = Column(10); x < Column(14); x++)
                CarveColumn(passages, x, lower[x], upper[x] + 5);

            // Leave a shared landing on the cave side of the boss gate.
            for (int x = Column(59); x < width; x++)
                CarveColumn(passages, x, lower[x], upper[x] + 5);

            // The upper offshoot curls back toward the entrance. The lower one ends in a pocket.
            for (int x = Column(17); x < Column(31); x++)
                CarveColumn(passages, x, 8, 12 + (x % 4 == 0 ? 1 : 0));
            for (int x = Column(27); x < Column(31); x++)
                CarveColumn(passages, x, upper[x], 12);

            for (int x = Column(36); x < Column(47); x++)
                CarveColumn(passages, x, -15, -11);
            for (int x = Column(36); x < Column(40); x++)
                CarveColumn(passages, x, -15, lower[x] + 4);

            var features = new List<TerrainFeature>
            {
                new TerrainFeature(TerrainFeatureKind.OpenPassage, passages, default, default)
            };
            AddPit(features, upper, 21, 24, 2);
            AddPit(features, upper, 47, 50, 2);
            AddPit(features, lower, 22, 25, 3);
            AddPit(features, lower, 50, 53, 3);

            var heights = new int[source.Width];
            for (int x = 0; x < heights.Length; x++)
                heights[x] = x < width ? source.Height : source.GetColumnHeight(x);
            heightMap = new TerrainHeightMap(heights, source.Height, source.Seed);
            return features;
        }

        private int[] MakeFloor(params Vector2Int[] points)
        {
            var floor = new int[width];
            for (int segment = 1; segment < points.Length; segment++)
            {
                Vector2Int from = points[segment - 1], to = points[segment];
                int left = Column(from.x), right = Column(to.x);
                for (int x = left; x < right; x++)
                    floor[x] = Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, (x - left) / (float)(right - left)));
            }
            return floor;
        }

        private void CarveLane(int[] floor, int start)
        {
            int clearance = 5;
            for (int x = Column(start); x < width; x++)
            {
                if (x % 3 == 0) clearance = random.Next(5, 7);
                CarveColumn(passages, x, floor[x], floor[x] + clearance);
            }
        }

        private void AddPit(List<TerrainFeature> features, int[] floor, int start, int end, int depth)
        {
            int left = Column(start), right = Column(end);
            int bottom = floor[left] - depth;
            for (int x = left + 1; x < right; x++) bottom = Mathf.Min(bottom, floor[x] - depth);
            var cells = new List<Vector3Int>();
            for (int x = left; x < right; x++)
                CarveColumn(cells, x, bottom, floor[x]);
            features.Add(new TerrainFeature(TerrainFeatureKind.OpenSpikePit, cells, default, default,
                new Rect(left, roomFloor + floor[left], right - left, 0)));
        }

        private void CarveColumn(ICollection<Vector3Int> cells, int x, int bottom, int top)
        {
            for (int y = Mathf.Max(1, roomFloor + bottom); y < Mathf.Min(source.Height - 1, roomFloor + top); y++)
                cells.Add(new Vector3Int(x, y));
        }

        private int Column(int designColumn) => Mathf.RoundToInt(designColumn * width / (float)DesignWidth);
        private int Variation() => random.Next(-1, 2);
    }
}
