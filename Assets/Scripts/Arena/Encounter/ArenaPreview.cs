using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    internal sealed class ArenaPreview
    {
        private RectanglePlan shownPlan;
        private float elapsed;
        private int terrainRevision = -1;

        public bool Visible => shownPlan != null;
        public bool Enabled { get; private set; } = true;

        public void Toggle() => Enabled = !Enabled;

        public void InvalidateTerrain() => terrainRevision = -1;

        public void Update(RectangleStage stage, ProceduralTerrainMap terrain, RectangleCombat world,
            RectanglePlan plan, float deltaTime)
        {
            if (!Enabled || plan == null)
            {
                if (Visible) Hide(stage, terrain);
                return;
            }

            if (shownPlan != plan)
            {
                stage.PreparePreview(world, plan);
                shownPlan = plan;
                elapsed = 0f;
            }
            else elapsed += deltaTime;

            var future = stage.DrawPreview(world, shownPlan, elapsed);
            if (terrain == null || future.Terrain == null) return;

            int revision = future.Terrain.State.Revision == world.Terrain.State.Revision ? -1 : future.Terrain.State.Revision;
            if (revision == terrainRevision) return;

            if (revision < 0) terrain.Features.ClearPreview();
            else terrain.Features.Visuals.RenderPreview(future.Terrain.State);
            terrainRevision = revision;
        }

        public void Hide(RectangleStage stage, ProceduralTerrainMap terrain)
        {
            if (stage != null) stage.HidePreview();
            if (terrainRevision >= 0 && terrain != null && terrain.Features != null) terrain.Features.ClearPreview();
            Reset();
        }

        // Unloading a scene must not redraw effects or touch its terrain.
        public void Reset()
        {
            InvalidateTerrain();
            shownPlan = null;
        }
    }
}
