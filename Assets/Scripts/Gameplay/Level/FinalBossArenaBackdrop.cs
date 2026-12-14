using UnityEngine;
using UnityEngine.Tilemaps;

namespace WelpTimeToDie.Levels
{
    /// <summary>Builds machinery bays into the stone wall behind the flat boss arena.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ProceduralTerrainMap))]
    public sealed class FinalBossArenaBackdrop : MonoBehaviour
    {
        private const int BayWidth = 6;
        private const int PanelSize = 2;

        [SerializeField] private Tilemap wall;
        [SerializeField] private TileBase masonry;
        [SerializeField] private TileBase reinforcedMasonry;
        [SerializeField] private TileBase[] machineryPanel;

        private ProceduralTerrainMap terrain;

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

            BoundsInt playable = terrain.Layout.PlayableCells;
            int surface = playable.yMin + terrain.HeightMap.GetColumnHeight(0);
            var bounds = new BoundsInt(playable.xMin, surface, playable.zMin, playable.size.x, playable.yMax - surface, 1);
            var tiles = new TileBase[bounds.size.x * bounds.size.y];
            var random = new System.Random(TerrainHeightGenerator.HashSeed(terrain.CurrentSeed + "/machinery"));
            bool hasPanel = machineryPanel != null && machineryPanel.Length == PanelSize * PanelSize;

            for (int bay = 0; bay < bounds.size.x; bay += BayWidth)
            {
                // Keep a full stone jamb on both sides of each inset and vary its height by seed.
                int panelBottom = random.Next(2, 4);
                int panelLeft = random.Next(2, 4);
                for (int y = 0; y < bounds.size.y; y++)
                    for (int x = 0; x < BayWidth && bay + x < bounds.size.x; x++)
                    {
                        TileBase tile = x == 0 || y == 0 ? reinforcedMasonry : masonry;
                        int panelX = x - panelLeft;
                        int panelY = y - panelBottom;
                        if (hasPanel && bay + panelLeft + PanelSize < bounds.size.x &&
                            panelX >= 0 && panelX < PanelSize && panelY >= 0 && panelY < PanelSize)
                            tile = machineryPanel[panelX + panelY * PanelSize];

                        tiles[bay + x + y * bounds.size.x] = tile != null ? tile : masonry;
                    }
            }

            wall.ClearAllTiles();
            wall.SetTilesBlock(bounds, tiles);
        }
    }
}
