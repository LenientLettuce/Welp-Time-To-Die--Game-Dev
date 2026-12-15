using System;
using UnityEngine;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    // A copied collision world, shared by rehearsal and committed combat. No live Unity
    // physics or tilemap is changed while planning a move.
    public sealed class RectangleTerrain
    {
        private readonly TerrainHeightMap map;
        private readonly Vector2 origin;
        private readonly Vector2 cellSize;
        private readonly float revealDistance;
        public TerrainFeatureState State { get; private set; }
        public float MinX => origin.x;
        public float MaxX => origin.x + map.Width * cellSize.x;
        public float MinY => origin.y;
        public float MaxY => origin.y + map.Height * cellSize.y;
        public float BlockWidth => cellSize.x;
        private const float Skin = 0.002f;

        public RectangleTerrain(ProceduralTerrainMap terrain) : this(terrain.HeightMap,
            terrain.Features.State.Copy(), terrain.Layout.Grid.CellToWorld(terrain.Layout.PlayableCells.min),
            terrain.Layout.Grid.CellToWorld(terrain.Layout.PlayableCells.min + Vector3Int.one) -
                terrain.Layout.Grid.CellToWorld(terrain.Layout.PlayableCells.min), terrain.FeatureSettings.tunnelRevealDistance) { }

        public RectangleTerrain(TerrainHeightMap heightMap, TerrainFeatureState state, Vector2 worldOrigin, Vector2 size, float reveal = 5)
        {
            map = heightMap; State = state; origin = worldOrigin; cellSize = size; revealDistance = reveal;
            if (size.x <= 0 || size.y <= 0) throw new ArgumentException("Terrain needs a positive, axis-aligned grid.");
        }

        public RectangleTerrain Copy() => new RectangleTerrain(map, State.Copy(), origin, cellSize, revealDistance);

        internal int LongestTunnel()
        {
            int result = -1;
            float longest = 0;
            for (int i = 0; i < State.Features.Count; i++)
            {
                var feature = State.Features[i];
                float length = Mathf.Abs(feature.Exit.x - feature.Entrance.x);
                if (feature.Kind != TerrainFeatureKind.Tunnel || length <= longest) continue;
                longest = length;
                result = i;
            }
            return result;
        }

        internal float TunnelMidpoint(int index)
        {
            var feature = State.Features[index];
            return origin.x + (feature.Entrance.x + feature.Exit.x) * 0.5f * cellSize.x;
        }

        internal bool CanReveal(int index, RectangleFighter player)
        {
            if (!State.IsOpen(index)) return false;
            var tunnel = State.Features[index];
            var center = RectangleCombat.CorePosition(player) - origin;
            center = new Vector2(center.x / cellSize.x, center.y / cellSize.y);
            float radius = Mathf.Max(0, revealDistance);
            return (center - tunnel.EntranceRevealPoint).sqrMagnitude <= radius * radius ||
                (center - tunnel.ExitRevealPoint).sqrMagnitude <= radius * radius;
        }

        internal bool TryPlaceGoblinTrio(int index, int facing, RectangleFighter shield, RectangleFighter spear, RectangleFighter axe)
        {
            var tunnel = State.Features[index];
            float midpoint = TunnelMidpoint(index);
            const float spacing = RectangleCombat.BodySpacing + 0.02f;
            int first = Mathf.FloorToInt(Mathf.Min(tunnel.Entrance.x, tunnel.Exit.x));
            int last = Mathf.CeilToInt(Mathf.Max(tunnel.Entrance.x, tunnel.Exit.x));
            for (int attempt = 0; attempt <= (last - first) * 2; attempt++)
            {
                // Try the closest positions to the midpoint first in case a sloped column is too low.
                float center = midpoint + (attempt + 1) / 2 * (attempt % 2 == 0 ? 1 : -1) * cellSize.x;
                if (PlaceInTunnel(tunnel, center + facing * spacing, shield, first, last) &&
                    PlaceInTunnel(tunnel, center - facing * spacing, spear, first, last) &&
                    PlaceInTunnel(tunnel, center, axe, first, last)) return true;
            }
            return false;
        }

        private bool PlaceInTunnel(TerrainFeature tunnel, float x, RectangleFighter fighter, int first, int last)
        {
            int column = Mathf.FloorToInt((x - origin.x) / cellSize.x);
            if (column <= first || column >= last) return false;
            int floor = int.MaxValue;
            foreach (var cell in tunnel.Cells)
                if (cell.x == column) floor = Mathf.Min(floor, cell.y);
            if (floor == int.MaxValue || IsSolid(column, floor) || !IsSolid(column, floor - 1)) return false;
            float y = origin.y + floor * cellSize.y + Skin;
            if (!Fits(x, y, fighter)) return false;
            fighter.X = x;
            fighter.Y = y;
            return true;
        }

        internal Rect SpikeAtFeet(RectangleFighter fighter)
        {
            int column = Mathf.FloorToInt((fighter.X - origin.x) / cellSize.x);
            int left = Mathf.FloorToInt((fighter.X - fighter.HalfWidth + Skin - origin.x) / cellSize.x);
            int right = Mathf.FloorToInt((fighter.X + fighter.HalfWidth - Skin - origin.x) / cellSize.x);
            int row = Mathf.RoundToInt((fighter.Y - origin.y) / cellSize.y) - 1;
            if (!IsSolid(column, row))
            {
                for (int c = left; c <= right; c++)
                {
                    if (!IsSolid(c, row)) continue;
                    column = c;
                    break;
                }
            }
            return new Rect(origin.x + column * cellSize.x, origin.y + (row + 1) * cellSize.y, cellSize.x, cellSize.y);
        }

        internal Vector2 ClipBeam(Vector2 start, Vector2 end)
            => ClipSolidCells(start, end, Vector2.zero, 0);

        internal Vector2 ClipBlink(Vector2 start, Vector2 end, RectangleFighter fighter)
        {
            end = RectangleCombat.ClipToBounds(start, end, MinX + fighter.HalfWidth, MinY,
                MaxX - fighter.HalfWidth, MaxY - fighter.BodyHeight);
            return ClipSolidCells(start, end, new Vector2(fighter.HalfWidth - Skin, fighter.BodyHeight - Skin), Skin);
        }

        private Vector2 ClipSolidCells(Vector2 start, Vector2 end, Vector2 body, float bottomInset)
        {
            Vector2 delta = end - start;
            int left = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(start.x, end.x) - body.x - origin.x) / cellSize.x));
            int right = Mathf.Min(map.Width - 1, Mathf.FloorToInt((Mathf.Max(start.x, end.x) + body.x - origin.x) / cellSize.x));
            int bottom = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(start.y, end.y) + bottomInset - origin.y) / cellSize.y));
            int top = Mathf.Min(map.Height - 1, Mathf.FloorToInt((Mathf.Max(start.y, end.y) + body.y - origin.y) / cellSize.y));
            float extent = 1;
            for (int c = left; c <= right; c++)
                for (int r = bottom; r <= top; r++)
                {
                    if (!IsSolid(c, r)) continue;
                    float x = origin.x + c * cellSize.x, y = origin.y + r * cellSize.y;
                    float entry = 0, exit = extent;
                    if (RectangleCombat.Clip(start.x, delta.x, x - body.x, x + cellSize.x + body.x, ref entry, ref exit) &&
                        RectangleCombat.Clip(start.y, delta.y, y - body.y, y + cellSize.y - bottomInset, ref entry, ref exit))
                        extent = entry;
                }
            if (body != Vector2.zero && extent < 1)
                extent = Mathf.Max(0, extent - 0.002f / delta.magnitude);
            return start + delta * extent;
        }

        private bool IsSolid(int column, int row) =>
            map.IsSolid(column, row) && !State.IsRemoved(new Vector3Int(column, row));

        internal Vector2 GroundWaveTip(Vector2 start, float destinationX)
        {
            destinationX = Mathf.Clamp(destinationX, MinX + Skin, MaxX - Skin);
            int current = Mathf.FloorToInt((start.x - origin.x) / cellSize.x);
            int destination = Mathf.FloorToInt((destinationX - origin.x) / cellSize.x);
            int row = Mathf.FloorToInt((start.y - origin.y - 0.04f) / cellSize.y);
            int direction = Math.Sign(destination - current);
            while (current != destination)
            {
                int next = current + direction;
                if (IsSolid(next, row + 1) && !IsSolid(next, row + 2)) row++;
                else if (!IsSolid(next, row) && IsSolid(next, row - 1)) row--;
                else if (!IsSolid(next, row) || IsSolid(next, row + 1))
                {
                    float edge = origin.x + (direction > 0 ? next : current) * cellSize.x;
                    return new Vector2(edge - direction * Skin, origin.y + (row + 1) * cellSize.y + Skin);
                }
                current = next;
            }
            return new Vector2(destinationX, origin.y + (row + 1) * cellSize.y + Skin);
        }

        public float Surface(float x, float halfWidth = RectangleFighter.BaseHalfWidth)
        {
            int left = Mathf.FloorToInt((x - halfWidth - origin.x) / cellSize.x);
            int right = Mathf.FloorToInt((x + halfWidth - origin.x) / cellSize.x);
            int height = 0;
            for (int c = left; c <= right; c++) height = Math.Max(height, map.GetColumnHeight(c));
            return origin.y + height * cellSize.y + Skin;
        }

        internal Vector2 GroundedSpawn(float preferredX, float? preferredY, RectangleFighter fighter,
            System.Collections.Generic.IReadOnlyList<RectangleFighter> occupied = null, int occupiedCount = 0)
        {
            float left = MinX + fighter.HalfWidth;
            float right = MaxX - fighter.HalfWidth;
            float start = Mathf.Clamp(preferredX, left, right);
            float stride = cellSize.x * 0.5f;
            float closest = float.PositiveInfinity;
            var result = new Vector2(start, Surface(start, fighter.HalfWidth));
            for (int i = 0; i <= map.Width * 2; i++)
            {
                float distance = i * stride;
                if (distance > closest) break;
                if (start + distance <= right) CheckColumn(start + distance);
                if (i > 0 && start - distance >= left) CheckColumn(start - distance);
            }
            return result;

            void CheckColumn(float x)
            {
                int column = Mathf.FloorToInt((x - MinX) / cellSize.x);
                for (int row = map.GetColumnHeight(column) - 1; row >= 0; row--)
                {
                    if (!IsSolid(column, row) || IsSolid(column, row + 1)) continue;
                    float y = MinY + (row + 1) * cellSize.y + Skin;
                    float score = Mathf.Abs(x - start) + (preferredY.HasValue ? Mathf.Abs(y - preferredY.Value) : 0);
                    if (score < closest && Fits(x, y, fighter) &&
                        !SpawnOverlaps(x, y, fighter, occupied, occupiedCount) && !OverlapsOpenPit(x, y, fighter))
                    {
                        result = new Vector2(x, y);
                        closest = score;
                    }
                    // Procedurally placed actors use the exterior surface. An authored entrance
                    // can choose a lower floor if it has headroom to actually stand there.
                    if (!preferredY.HasValue) break;
                }
            }
        }

        private static bool SpawnOverlaps(float x, float y, RectangleFighter fighter,
            System.Collections.Generic.IReadOnlyList<RectangleFighter> occupied, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var other = occupied[i];
                if (Mathf.Abs(x - other.X) < fighter.HalfWidth + other.HalfWidth + 0.18f &&
                    y < other.Y + other.BodyHeight && other.Y < y + fighter.BodyHeight)
                    return true;
            }
            return false;
        }

        private bool OverlapsOpenPit(float x, float y, RectangleFighter fighter)
        {
            for (int i = 0; i < State.Features.Count; i++)
            {
                Rect spikes = State.Features[i].PitSpikes;
                if (spikes.width > 0 && State.IsOpen(i) &&
                    x + fighter.HalfWidth > MinX + spikes.xMin * cellSize.x &&
                    x - fighter.HalfWidth < MinX + spikes.xMax * cellSize.x &&
                    y <= MinY + spikes.yMax * cellSize.y && y + fighter.BodyHeight > MinY + spikes.yMin * cellSize.y)
                    return true;
            }
            return false;
        }

        internal bool Fits(Rect bounds)
        {
            if (bounds.xMin < MinX || bounds.xMax > MaxX || bounds.yMin < MinY || bounds.yMax > MaxY) return false;
            int left = Mathf.FloorToInt((bounds.xMin - origin.x + Skin) / cellSize.x);
            int right = Mathf.FloorToInt((bounds.xMax - origin.x - Skin) / cellSize.x);
            int bottom = Mathf.FloorToInt((bounds.yMin - origin.y + Skin) / cellSize.y);
            int top = Mathf.FloorToInt((bounds.yMax - origin.y - Skin) / cellSize.y);
            for (int x = left; x <= right; x++)
                for (int y = bottom; y <= top; y++)
                    if (IsSolid(x, y)) return false;
            return true;
        }

        public bool Fits(float x, float y, RectangleFighter fighter = null)
        {
            float halfWidth = fighter?.HalfWidth ?? RectangleFighter.BaseHalfWidth;
            float height = fighter?.BodyHeight ?? RectangleFighter.BaseHeight;
            if (x - halfWidth < MinX || x + halfWidth > MaxX || y < MinY || y + height > MaxY) return false;
            int left = Mathf.FloorToInt((x - halfWidth + Skin - origin.x) / cellSize.x);
            int right = Mathf.FloorToInt((x + halfWidth - Skin - origin.x) / cellSize.x);
            int bottom = Mathf.FloorToInt((y + Skin - origin.y) / cellSize.y);
            int top = Mathf.FloorToInt((y + height - Skin - origin.y) / cellSize.y);
            for (int c = left; c <= right; c++)
                for (int r = bottom; r <= top; r++)
                    if (IsSolid(c, r)) return false;
            return true;
        }

        private void Evaluate(RectangleFighter fighter)
        {
            var center = new Vector3((fighter.X - origin.x) / cellSize.x,
                (fighter.Y + fighter.BodyHeight / 2 - origin.y) / cellSize.y);
            State.Evaluate(new Bounds(center, new Vector3(2 * fighter.HalfWidth / cellSize.x, fighter.BodyHeight / cellSize.y, 0)),
                fighter.VelocityY, revealDistance);
        }

        public bool Move(RectangleFighter fighter, float dx, float dy, bool allowStep, bool evaluateFeatures = true)
        {
            if (evaluateFeatures)
            {
                Evaluate(fighter);
                if (HitPitSpikes(fighter)) return true;
            }
            float halfWidth = fighter.HalfWidth;
            bool grounded = !Fits(fighter.X, fighter.Y - 0.035f, fighter) && fighter.VelocityY <= 0;
            int steps = Math.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) / 0.08f));
            float stepX = dx / steps, stepY = dy / steps;
            for (int i = 0; i < steps; i++)
            {
                float targetX = fighter.X + stepX;
                float x = Mathf.Clamp(targetX, MinX + halfWidth, MaxX - halfWidth);
                if (Fits(x, fighter.Y, fighter)) fighter.X = x;
                else
                {
                    bool stepped = false;
                    if (allowStep && grounded)
                    {
                        // Step only onto an exposed tile top, never through a low tunnel ceiling.
                        int first = Mathf.FloorToInt((fighter.Y - origin.y) / cellSize.y) + 1;
                        for (int row = first; row <= first + 1 && !stepped; row++)
                        {
                            float top = origin.y + row * cellSize.y + Skin;
                            if (top - fighter.Y > 0.02f && top - fighter.Y <= cellSize.y + 0.01f &&
                                Fits(fighter.X, top, fighter) && Fits(x, top, fighter))
                            { fighter.X = x; fighter.Y = top; stepped = true; }
                        }
                    }
                    if (!stepped)
                    {
                        if (fighter.VelocityX * stepX > 0) fighter.VelocityX = 0;
                        stepX = 0;
                    }
                }
                if (x != targetX && fighter.VelocityX * stepX > 0) fighter.VelocityX = 0;
                if (HitPitSpikes(fighter)) return true;
                float y = fighter.Y + stepY;
                if (Fits(fighter.X, y, fighter)) fighter.Y = y;
                else
                {
                    // Find the contact, rather than leaving the body floating a movement slice away.
                    float low = 0, high = 1;
                    for (int j = 0; j < 12; j++)
                    {
                        float middle = (low + high) / 2;
                        if (Fits(fighter.X, fighter.Y + stepY * middle, fighter)) low = middle; else high = middle;
                    }
                    fighter.Y += stepY * low;
                    fighter.VelocityY = 0;
                    stepY = 0;
                }
                if (evaluateFeatures)
                {
                    Evaluate(fighter);
                    if (HitPitSpikes(fighter)) return true;
                }
            }
            fighter.TerrainGrounded = !Fits(fighter.X, fighter.Y - 0.035f, fighter) && fighter.VelocityY <= 0;
            return false;
        }

        private bool HitPitSpikes(RectangleFighter fighter)
        {
            if (!fighter.IsAlive) return false;
            for (int i = 0; i < State.Features.Count; i++)
            {
                Rect spikes = State.Features[i].PitSpikes;
                if (spikes.width <= 0 || !State.IsOpen(i)) continue;
                float left = origin.x + spikes.xMin * cellSize.x;
                float right = origin.x + spikes.xMax * cellSize.x;
                float tip = origin.y + spikes.yMax * cellSize.y;
                float baseY = origin.y + spikes.yMin * cellSize.y;
                if (fighter.X + fighter.HalfWidth <= left || fighter.X - fighter.HalfWidth >= right ||
                    fighter.Y > tip || fighter.Y + fighter.BodyHeight <= baseY) continue;

                fighter.Y = tip;
                fighter.Health = 0;
                fighter.VelocityX = fighter.VelocityY = 0;
                return true;
            }
            return false;
        }

        public bool ClearStrike(RectangleFighter from, RectangleFighter to)
        {
            var a = new Vector2(from.X, from.Y + from.BodyHeight / 2);
            var b = new Vector2(to.X, to.Y + to.BodyHeight / 2);
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.1f);
            for (int i = 1; i < steps; i++)
            {
                var point = Vector2.Lerp(a, b, i / (float)steps);
                int c = Mathf.FloorToInt((point.x - origin.x) / cellSize.x);
                int r = Mathf.FloorToInt((point.y - origin.y) / cellSize.y);
                if (IsSolid(c, r)) return false;
            }
            return true;
        }
    }
}
