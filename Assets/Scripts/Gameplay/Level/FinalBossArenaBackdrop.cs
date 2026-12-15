using UnityEngine;
using UnityEngine.Tilemaps;

namespace WelpTimeToDie.Levels
{
    /// <summary>Draws the dungeon passage and the machinery bays of the boss room.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ProceduralTerrainMap))]
    public sealed class FinalBossArenaBackdrop : MonoBehaviour
    {
        private const int BayWidth = 6;
        private const int PanelSize = 2;
        private const int PassageHeight = 8;
        private const int EntranceWidth = 4;

        [SerializeField] private Tilemap wall;
        [SerializeField] private TerrainTilemapRenderer ground;
        [SerializeField] private TileBase masonry;
        [SerializeField] private TileBase reinforcedMasonry;
        [SerializeField] private TileBase caveWall;
        [SerializeField] private TileBase[] machineryPanel;

        private ProceduralTerrainMap terrain;

        public static int EntranceColumn(int width, int trailingSurfaceWidth) =>
            Mathf.Clamp(width - trailingSurfaceWidth, 0, width - 1);

        private void OnEnable()
        {
            terrain = GetComponent<ProceduralTerrainMap>();
            terrain.Generated += Render;
            Render();
        }

        private void OnDisable()
        {
            terrain.Generated -= Render;
            if (wall != null) wall.ClearAllTiles();
        }

        private void Render()
        {
            if (wall == null || masonry == null || terrain.HeightMap == null) return;

            BoundsInt bounds = terrain.Layout.PlayableCells;
            var tiles = new TileBase[bounds.size.x * bounds.size.y];
            int roomWidth = ground != null && ground.TrailingSurfaceWidth > 0
                ? ground.TrailingSurfaceWidth : bounds.size.x;
            int entrance = EntranceColumn(bounds.size.x, roomWidth);
            int roomFloor = terrain.HeightMap.GetColumnHeight(entrance);

            if (!RenderCaves(tiles, bounds.size.x))
                RenderPassage(tiles, bounds.size.x, bounds.size.y, entrance, roomFloor);
            RenderRoom(tiles, bounds.size.x, bounds.size.y, entrance, roomFloor);
            RenderDoorway(tiles, bounds.size.x, bounds.size.y, entrance, roomFloor);
            wall.ClearAllTiles();
            wall.SetTilesBlock(bounds, tiles);
        }

        private void RenderDoorway(TileBase[] tiles, int width, int height, int entrance, int floor)
        {
            TileBase trim = reinforcedMasonry != null ? reinforcedMasonry : masonry;
            // Frame both sides of the barrier's grid edge, clear of the machinery insets.
            for (int y = floor; y < height; y++)
            {
                if (entrance > 0) tiles[entrance - 1 + y * width] = trim;
                tiles[entrance + y * width] = trim;
            }

            int lintel = floor + PassageHeight;
            if (lintel >= height) return;
            if (entrance > 1) tiles[entrance - 2 + lintel * width] = trim;
            if (entrance + 1 < width) tiles[entrance + 1 + lintel * width] = trim;
        }

        private bool RenderCaves(TileBase[] tiles, int width)
        {
            foreach (var feature in terrain.Features.State.Features)
            {
                if (feature.Kind != TerrainFeatureKind.OpenPassage) continue;
                TileBase tile = caveWall != null ? caveWall : masonry;
                foreach (Vector3Int cell in feature.Cells)
                    tiles[cell.x + cell.y * width] = tile;
                return true;
            }
            return false;
        }

        private void RenderPassage(TileBase[] tiles, int width, int height, int entrance, int floor)
        {
            int gateway = Mathf.Max(0, entrance - EntranceWidth);
            TileBase trim = reinforcedMasonry != null ? reinforcedMasonry : masonry;
            for (int x = 0; x < entrance; x++)
                for (int y = 0; y < Mathf.Min(height - floor, PassageHeight); y++)
                {
                    if (x > gateway && y < 5) continue;
                    bool framed = x >= gateway || x % 8 == 0 || y == 0 || y == PassageHeight - 1;
                    tiles[x + (floor + y) * width] = framed ? trim : masonry;
                }
        }

        private void RenderRoom(TileBase[] tiles, int width, int height, int entrance, int floor)
        {
            var random = new System.Random(TerrainHeightGenerator.HashSeed(terrain.CurrentSeed + "/machinery"));
            bool hasPanel = machineryPanel != null && machineryPanel.Length == PanelSize * PanelSize;

            for (int bay = entrance; bay < width; bay += BayWidth)
            {
                // Keep a full stone jamb on both sides of each inset and vary its height by seed.
                int panelBottom = random.Next(2, 4);
                int panelLeft = random.Next(2, 4);
                for (int y = 0; y < height - floor; y++)
                    for (int x = 0; x < BayWidth && bay + x < width; x++)
                    {
                        TileBase tile = x == 0 || y == 0 ? reinforcedMasonry : masonry;
                        int panelX = x - panelLeft;
                        int panelY = y - panelBottom;
                        if (hasPanel && bay + panelLeft + PanelSize < width &&
                            panelX >= 0 && panelX < PanelSize && panelY >= 0 && panelY < PanelSize)
                            tile = machineryPanel[panelX + panelY * PanelSize];

                        tiles[bay + x + (floor + y) * width] = tile != null ? tile : masonry;
                    }
            }
        }
    }
}
