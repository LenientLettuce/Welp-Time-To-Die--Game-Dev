using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D.Animation;

namespace WelpTimeToDie.RectanglePrototype
{
    // Samples the existing fighter rigs once per plan. Only the render copies move during the loop.
    internal sealed class RectangleGhostPreview : IDisposable
    {
        private const float PlaybackRate = 15f;
        private const float StartHold = 0.10f, ImpactHold = 0.08f, EndHold = 0.45f;
        private readonly Material material;
        private readonly Material classPreviewMaterial;
        private readonly GhostFighter player;
        private readonly GhostFighter[] enemies;
        private int firstImpact;
        public int FighterCount => enemies.Length + 1;

        public RectangleGhostPreview(PlayerPhysicsAnimator playerRig, SpriteRenderer playerBody,
            RectangleStage stage, int fighterCount)
        {
            var ghostShader = Resources.Load<Shader>("CombatGhost");
            var shader = ghostShader ?? Shader.Find("Sprites/Default");
            material = shader != null ? new Material(shader) { hideFlags = HideFlags.DontSave } : null;
            if (ghostShader != null)
            {
                classPreviewMaterial = new Material(ghostShader) { hideFlags = HideFlags.DontSave };
                classPreviewMaterial.SetFloat("_DetailFloor", 0.55f);
            }
            player = new GhostFighter("Player", playerRig != null ? playerRig.transform : playerBody.transform,
                playerRig != null, material, classPreviewMaterial, new Color(0.47f, 0.91f, 1f), showPath: true);
            enemies = new GhostFighter[fighterCount - 1];
            for (int i = 0; i < enemies.Length; i++)
            {
                var rig = (Component)stage.EnemyRig(i + 1) ?? stage.GoblinRig(i + 1);
                var source = rig != null ? rig.transform : stage.EnemyBody(i + 1)?.transform;
                if (source == null) continue;
                Color tint = i == 0 ? new Color(1f, 0.75f, 0.46f) : new Color(0.86f, 0.68f, 1f);
                enemies[i] = new GhostFighter($"Enemy {i + 1}", source, rig != null, material,
                    classPreviewMaterial, tint, showPath: false);
            }
        }

        public void Capture(RectanglePlan plan, PlayerPhysicsAnimator playerRig, RectangleStage stage)
        {
            var opening = plan.Opening;
            try
            {
                playerRig?.BeginPreview();
                for (int i = 1; i < FighterCount; i++)
                {
                    stage.EnemyRig(i)?.BeginPreview();
                    stage.GoblinRig(i)?.BeginPreview();
                }
                firstImpact = 0;
                playerRig?.Show(opening.Player, opening.Frame, false);
                playerRig?.Simulate(1f / RectangleStage.PlaybackRate);
                player.Capture(0, opening.Player);
                for (int i = 0; i < enemies.Length; i++)
                {
                    if (i + 1 >= opening.Fighters.Count) continue;
                    var fighter = opening.DisplayFighter(i + 1);
                    stage.EnemyRig(i + 1)?.Show(fighter, opening.Frame, false);
                    var humanoid = stage.GoblinRig(i + 1);
                    humanoid?.Show(fighter, opening.Frame, false);
                    enemies[i]?.Capture(0, fighter);
                }
                for (int i = 0; i < plan.Frames.Count; i++)
                {
                    var frame = plan.Frames[i];
                    playerRig?.Show(frame.Player, frame.Frame, false);
                    playerRig?.Simulate(1f / RectangleStage.PlaybackRate);
                    player.Capture(i + 1, frame.Player);
                    bool impact = frame.Player.HurtFlash == 4;
                    for (int j = 0; j < frame.Fighters.Count - 1; j++)
                    {
                        var fighter = frame.DisplayFighter(j + 1);
                        var rig = stage.EnemyRig(j + 1);
                        rig?.Show(fighter, frame.Frame, false);
                        rig?.Simulate(1f / RectangleStage.PlaybackRate);
                        var goblin = stage.GoblinRig(j + 1);
                        goblin?.Show(fighter, frame.Frame, false);
                        goblin?.Simulate(1f / RectangleStage.PlaybackRate);
                        enemies[j]?.Capture(i + 1, fighter);
                        impact |= fighter.HurtFlash == 4;
                    }
                    if (firstImpact == 0 && impact) firstImpact = i + 1;
                }
                player.SetPath(plan.Frames.Count);
            }
            finally
            {
                playerRig?.EndPreview();
                for (int i = 1; i < FighterCount; i++)
                {
                    stage.EnemyRig(i)?.EndPreview();
                    stage.GoblinRig(i)?.EndPreview();
                }
            }
        }

        public RectangleCombat Draw(RectanglePlan plan, float time, out float blend)
        {
            int count = plan.Frames.Count;
            float duration = Mathf.Max(0.55f, count / PlaybackRate);
            float impactTime = StartHold + duration * firstImpact / count;
            float pause = firstImpact > 0 ? ImpactHold : 0f;
            float finish = StartHold + duration + pause;
            float elapsed = Mathf.Repeat(time, finish + EndHold);
            float playTime = elapsed < impactTime ? elapsed : Mathf.Max(impactTime, elapsed - pause);
            float sample = Mathf.Clamp01((playTime - StartHold) / duration) * count;
            if (firstImpact > 0)
                sample = elapsed >= impactTime && elapsed < impactTime + pause
                    ? firstImpact : EaseAroundImpact(sample, firstImpact);
            int index = Mathf.FloorToInt(sample);
            blend = sample - index;
            var frame = index == 0 ? plan.Opening : plan.Frames[index - 1];
            int next = Mathf.Min(index + 1, count);
            float alpha = Mathf.SmoothStep(0f, 1f, elapsed / StartHold)
                * (1f - Mathf.SmoothStep(0f, 1f, (elapsed - finish - 0.23f) / (EndHold - 0.23f)));
            bool playerHit = index > 0 && frame.Player.HurtFlash == 4;
            bool contact = playerHit;
            for (int i = 1; i < frame.Fighters.Count; i++) contact |= index > 0 && frame.Fighters[i].HurtFlash == 4;
            bool playerCue = player.Draw(index, next, blend, alpha, !contact);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (i + 1 >= frame.Fighters.Count)
                {
                    enemies[i]?.Hide();
                    continue;
                }
                var fighter = frame.DisplayFighter(i + 1);
                bool close = Mathf.Abs(frame.Player.X - fighter.X) < 2.4f && Mathf.Abs(frame.Player.Y - fighter.Y) < 1.6f;
                enemies[i]?.Draw(index, next, blend, alpha, !contact && (!close || !playerCue));
            }
            return frame;
        }

        private static float EaseAroundImpact(float sample, int impact)
        {
            const float window = 1.5f;
            float offset = sample - impact;
            if (Mathf.Abs(offset) >= window) return sample;
            float t = Mathf.Abs(offset) / window;
            return impact + offset * t * (2f - t);
        }

        public void Hide()
        {
            player.Hide();
            foreach (var enemy in enemies) enemy?.Hide();
        }

        public void Dispose()
        {
            player.Dispose();
            foreach (var enemy in enemies) enemy?.Dispose();
            if (material != null) UnityEngine.Object.Destroy(material);
            if (classPreviewMaterial != null) UnityEngine.Object.Destroy(classPreviewMaterial);
        }

        private sealed class GhostFighter
        {
            private const float OverlappingPlayerOpacity = 0.22f;
            private const float MovingPlayerOpacity = 0.90f;
            private const float EnemyOpacity = 0.90f;
            private readonly Transform[] source;
            private readonly bool rigged;
            private readonly Color tint;
            private readonly LocalPose[] samples;
            private readonly RectangleFighter[] fighters = new RectangleFighter[RectangleCombat.PreviewFrames + 1];
            private readonly GhostPose motion;
            private readonly SpriteRenderer[] liveSprites;
            private readonly float[] liveAlpha;
            private readonly LineRenderer path, destination, cue;
            private bool backdropActive;
            private int firstSample, lastSample;

            public GhostFighter(string name, Transform live, bool rigged, Material material,
                Material classPreviewMaterial, Color tint, bool showPath)
            {
                source = live.GetComponentsInChildren<Transform>(true);
                this.rigged = rigged;
                this.tint = tint;
                samples = new LocalPose[(RectangleCombat.PreviewFrames + 1) * source.Length];
                liveSprites = live.GetComponentsInChildren<SpriteRenderer>(true);
                liveAlpha = new float[liveSprites.Length];
                motion = new GhostPose(name + " preview", source, material, classPreviewMaterial);
                if (showPath)
                {
                    path = CreateLine(name + " preview path", material, 8, 0.055f);
                    destination = CreateLine(name + " preview destination", material, 8, 0.045f);
                }
                cue = CreateLine(name + " preview cue", material, 10, 0.10f);
            }

            public void Capture(int sample, RectangleFighter fighter)
            {
                if (sample == 0) firstSample = -1;
                if (fighter == null) return;
                if (firstSample < 0) firstSample = sample;
                lastSample = sample;
                fighters[sample] = fighter;
                int offset = sample * source.Length;
                for (int i = 0; i < source.Length; i++)
                    samples[offset + i] = new LocalPose(source[i]);
                if (!rigged)
                {
                    var body = source[0];
                    var center = new Vector3(fighter.X, fighter.Y + (fighter.IsAlive ? fighter.BodyHeight / 2 : 0.15f), body.position.z);
                    samples[offset].Position = body.parent != null ? body.parent.InverseTransformPoint(center) : center;
                    samples[offset].Scale = fighter.IsAlive
                        ? new Vector3(2 * fighter.HalfWidth, fighter.BodyHeight, 1f)
                        : new Vector3(fighter.BodyHeight, 0.3f, 1f);
                }
            }

            public void SetPath(int last)
            {
                Vector3 previous = Feet(fighters[0]);
                path.positionCount = last + 1;
                path.SetPosition(0, previous);
                int points = 1;
                float length = 0f;
                for (int i = 1; i <= last; i++)
                {
                    Vector3 point = Feet(fighters[i]);
                    float distance = Vector3.Distance(previous, point);
                    if (distance < 0.02f && (i < last || distance < 0.001f)) continue;
                    path.SetPosition(points++, point);
                    length += distance;
                    previous = point;
                }
                path.positionCount = points;
                path.enabled = destination.enabled = length >= 0.3f;
                if (!path.enabled) return;

                Vector3 end = path.GetPosition(points - 1);
                const float radius = 0.105f;
                destination.positionCount = 4;
                destination.loop = true;
                destination.SetPosition(0, end + Vector3.up * radius);
                destination.SetPosition(1, end + Vector3.right * radius);
                destination.SetPosition(2, end + Vector3.down * radius);
                destination.SetPosition(3, end + Vector3.left * radius);
            }

            public bool Draw(int sample, int next, float blend, float alpha, bool showActionCue)
            {
                var fighter = fighters[sample];
                var following = fighters[next];
                float motionBlend = following.BlinkFrame > fighter.BlinkFrame ? 0 : blend;
                float opacity = EnemyOpacity;
                if (fighter.IsPlayer)
                {
                    RestoreBackdrop();
                    // Keep the live class color readable where the forecast overlaps its starting pose.
                    Vector3 position = Vector3.Lerp(Feet(fighter), Feet(following), motionBlend);
                    float separation = Vector3.Distance(position, Feet(fighters[firstSample]));
                    opacity = Mathf.Lerp(OverlappingPlayerOpacity, MovingPlayerOpacity,
                        Mathf.InverseLerp(0.1f, 0.85f, separation));
                }
                else DimBackdrop(alpha);

                Color previewTint = fighter.IsPlayer ? PreviewClassTint(fighter.Class) : tint;
                float flash = Mathf.Lerp(fighter.HurtFlash, following.HurtFlash, blend);
                Color color = Color.Lerp(previewTint, Color.white, flash * 0.09f);
                motion.SetClassStyle(fighter.IsRoguePlayer || fighter.IsWizardPlayer);
                motion.Draw(samples, sample, next, firstSample, lastSample, motionBlend, WithAlpha(color, opacity * alpha));
                if (path != null)
                {
                    path.startColor = WithAlpha(previewTint, 0.25f);
                    path.endColor = WithAlpha(previewTint, 0.45f);
                    destination.startColor = destination.endColor = WithAlpha(previewTint, 0.90f);
                }
                cue.enabled = false;
                if (showActionCue) DrawCue(fighter, following, blend, alpha, previewTint);
                return cue.enabled;
            }

            private static Color PreviewClassTint(FighterClass fighterClass) => fighterClass switch
            {
                FighterClass.Wizard => new Color32(223, 247, 149, 255),
                FighterClass.Rogue => new Color32(137, 245, 208, 255),
                _ => new Color32(180, 192, 255, 255)
            };

            private void DrawCue(RectangleFighter fighter, RectangleFighter following, float blend, float alpha, Color tint)
            {
                if (alpha <= 0f) return;
                Vector3 feet = Vector3.LerpUnclamped(Feet(fighter), Feet(following), blend);
                float side = fighter.Facing;
                if (!fighter.IsAlive || fighter.Stun > 0 || RectangleCombat.IsGolemRangedMove(fighter.Move)) return;
                if (fighter.Move == CombatMove.Block && !fighter.IsWizardPlayer)
                {
                    SetCue(feet, side, WithAlpha(tint, alpha * 0.95f),
                        new Vector2(0.52f, 0.34f), new Vector2(0.73f, 0.53f), new Vector2(0.81f, 1.12f), new Vector2(0.52f, 1.45f));
                    return;
                }

                var spec = RectangleCombat.Spec(fighter, fighter.Move);
                float phase = fighter.Elapsed + blend - spec.Startup;
                if (fighter.Move == CombatMove.Uppercut || (fighter.Move == CombatMove.Punch && !fighter.IsRoguePlayer) ||
                    (fighter.IsPlayer && phase >= 0)) return;
                float anticipation = fighter.Goblin == GoblinRole.None ? 1 : 3;
                if (spec.Damage == 0 || (spec.Projectile && fighter.Move != CombatMove.ThrowWeapon) ||
                    phase < -anticipation || phase >= spec.Active + 1f) return;
                float intensity = Mathf.Min(Mathf.Clamp01(1 + phase / anticipation), Mathf.Clamp01(spec.Active + 1f - phase));
                var strikeColor = WithAlpha(tint, alpha * intensity);
                switch (fighter.Move)
                {
                    case CombatMove.Heavy:
                        SetCue(feet, side, strikeColor, new Vector2(0.42f, 1.65f), new Vector2(1.06f, 1.34f), new Vector2(1.48f, 0.62f));
                        break;
                    case CombatMove.AxeSwing:
                        SetCue(feet, side, strikeColor, new Vector2(0.28f, 1.93f), new Vector2(0.99f, 1.71f),
                            new Vector2(1.38f, 1.24f), new Vector2(1.48f, 0.73f));
                        break;
                    case CombatMove.SpearThrust:
                        SetCue(feet, side, strikeColor, new Vector2(0.75f, 0.98f), new Vector2(2.36f, 0.98f),
                            new Vector2(2.1f, 1.11f));
                        break;
                    case CombatMove.ShieldBash:
                        SetCue(feet, side, strikeColor, new Vector2(0.7f, 0.41f), new Vector2(1.12f, 0.53f),
                            new Vector2(1.12f, 1.21f), new Vector2(0.75f, 1.35f));
                        break;
                    case CombatMove.ThrowWeapon:
                        float lift = fighter.AimY;
                        SetCue(feet, side, strikeColor, new Vector2(0.7f, 1.02f + lift * 0.4f), new Vector2(2.05f, 1.02f + lift * 1.6f),
                            new Vector2(1.79f, 1.2f + lift * 1.4f));
                        break;
                    case CombatMove.Sweep:
                        SetCue(feet, side, strikeColor, new Vector2(0.38f, 0.14f), new Vector2(0.94f, 0.03f), new Vector2(1.48f, 0.21f));
                        break;
                    default:
                        bool kick = fighter.IsPlayer && (fighter.Move == CombatMove.Kick || fighter.Move == CombatMove.DashKick);
                        float height = kick ? 0.56f : 1.03f;
                        SetCue(feet, side, strikeColor, new Vector2(0.45f, height - 0.12f),
                            new Vector2(0.95f, height), new Vector2(kick ? 1.63f : 1.32f, height + 0.12f));
                        break;
                }
            }

            private LineRenderer CreateLine(string name, Material lineMaterial, int order, float width)
            {
                var node = new GameObject(name) { hideFlags = HideFlags.DontSave, layer = source[0].gameObject.layer };
                node.transform.SetParent(motion.Root.parent, false);
                var line = node.AddComponent<LineRenderer>();
                line.sharedMaterial = lineMaterial;
                line.sortingLayerID = motion.SortingLayer;
                line.sortingOrder = order;
                line.startWidth = line.endWidth = width;
                line.numCornerVertices = 3;
                line.numCapVertices = 3;
                line.enabled = false;
                return line;
            }

            private void SetCue(Vector3 feet, float side, Color color, Vector2 a, Vector2 b, Vector2 c,
                Vector2? d = null, Vector2? e = null)
            {
                cue.positionCount = e.HasValue ? 5 : d.HasValue ? 4 : 3;
                cue.SetPosition(0, feet + new Vector3(a.x * side, a.y));
                cue.SetPosition(1, feet + new Vector3(b.x * side, b.y));
                cue.SetPosition(2, feet + new Vector3(c.x * side, c.y));
                if (d.HasValue) cue.SetPosition(3, feet + new Vector3(d.Value.x * side, d.Value.y));
                if (e.HasValue) cue.SetPosition(4, feet + new Vector3(e.Value.x * side, e.Value.y));
                cue.startColor = cue.endColor = color;
                cue.enabled = true;
            }

            private static Vector3 Feet(RectangleFighter fighter) => new Vector3(fighter.X, fighter.Y + 0.19f);

            private void DimBackdrop(float alpha)
            {
                for (int i = 0; i < liveSprites.Length; i++)
                {
                    var sprite = liveSprites[i];
                    if (sprite == null) continue;
                    var color = sprite.color;
                    if (!backdropActive) liveAlpha[i] = color.a;
                    color.a = liveAlpha[i] * Mathf.Lerp(1f, 0.17f, alpha);
                    sprite.color = color;
                }
                backdropActive = true;
            }

            public void Hide()
            {
                motion.SetVisible(false);
                if (cue != null) cue.enabled = false;
                if (path != null) path.enabled = false;
                if (destination != null) destination.enabled = false;
                RestoreBackdrop();
            }

            private void RestoreBackdrop()
            {
                if (!backdropActive) return;
                for (int i = 0; i < liveSprites.Length; i++)
                {
                    var sprite = liveSprites[i];
                    if (sprite == null) continue;
                    var color = sprite.color;
                    color.a = liveAlpha[i];
                    sprite.color = color;
                }
                backdropActive = false;
            }

            public void Dispose()
            {
                Hide();
                motion.Dispose();
                if (path != null) UnityEngine.Object.Destroy(path.gameObject);
                if (destination != null) UnityEngine.Object.Destroy(destination.gameObject);
                if (cue != null) UnityEngine.Object.Destroy(cue.gameObject);
            }

            private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
        }

        private struct LocalPose
        {
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public bool Active;

            public LocalPose(Transform source)
            {
                Position = source.localPosition;
                Scale = source.localScale;
                Rotation = source.localRotation;
                Active = source.gameObject.activeSelf;
            }
        }

        private sealed class GhostPose
        {
            private const int PreviewSortingOrder = 9;
            private const int ForegroundSortingOrder = 11;
            private readonly Transform[] nodes;
            private readonly SpriteRenderer[] sprites;
            private readonly GameObject root;
            private readonly SortingGroup sortingGroup;
            private readonly Material material;
            private readonly Material classPreviewMaterial;
            private bool usesClassStyle;

            public Transform Root => root.transform;
            public int SortingLayer => sortingGroup.sortingLayerID;

            public GhostPose(string name, Transform[] source, Material material, Material classPreviewMaterial)
            {
                this.material = material;
                this.classPreviewMaterial = classPreviewMaterial;
                root = new GameObject(name) { hideFlags = HideFlags.DontSave };
                root.SetActive(false);
                root.transform.SetParent(source[0].parent, false);
                nodes = new Transform[source.Length];
                nodes[0] = root.transform;
                var copies = new Dictionary<Transform, Transform> { [source[0]] = nodes[0] };
                for (int i = 1; i < source.Length; i++)
                {
                    var node = new GameObject(source[i].name) { layer = source[i].gameObject.layer };
                    node.transform.SetParent(copies[source[i].parent], false);
                    node.SetActive(source[i].gameObject.activeSelf);
                    copies.Add(source[i], nodes[i] = node.transform);
                }

                root.layer = source[0].gameObject.layer;
                sortingGroup = root.AddComponent<SortingGroup>();
                sortingGroup.sortingOrder = PreviewSortingOrder;
                var parts = new List<SpriteRenderer>();
                for (int i = 0; i < source.Length; i++)
                {
                    if (!source[i].TryGetComponent(out SpriteRenderer live)) continue;
                    if (parts.Count == 0) sortingGroup.sortingLayerID = live.sortingLayerID;
                    var sprite = nodes[i].gameObject.AddComponent<SpriteRenderer>();
                    sprite.sprite = live.sprite;
                    sprite.sharedMaterial = material != null ? material : live.sharedMaterial;
                    sprite.sortingLayerID = live.sortingLayerID;
                    sprite.sortingOrder = live.sortingOrder;
                    sprite.flipX = live.flipX;
                    sprite.flipY = live.flipY;
                    parts.Add(sprite);
                    if (!source[i].TryGetComponent(out SpriteSkin skin) || !skin.enabled || skin.rootBone == null) continue;
                    var ghostSkin = nodes[i].gameObject.AddComponent<SpriteSkin>();
                    var bones = new Transform[skin.boneTransforms.Length];
                    for (int j = 0; j < bones.Length; j++) copies.TryGetValue(skin.boneTransforms[j], out bones[j]);
                    ghostSkin.SetRootBone(copies[skin.rootBone]);
                    ghostSkin.SetBoneTransforms(bones);
                }
                sprites = parts.ToArray();
            }

            public void SetClassStyle(bool useClassStyle)
            {
                if (usesClassStyle == useClassStyle) return;

                usesClassStyle = useClassStyle;
                sortingGroup.sortingOrder = useClassStyle ? ForegroundSortingOrder : PreviewSortingOrder;
                if (classPreviewMaterial == null) return;

                foreach (var sprite in sprites)
                    if (sprite != null) sprite.sharedMaterial = useClassStyle ? classPreviewMaterial : material;
            }

            public void Draw(LocalPose[] samples, int sample, int next, int first, int last, float blend, Color tint)
            {
                int start = sample * nodes.Length, end = next * nodes.Length;
                Vector3 before = samples[Mathf.Max(first, sample - 1) * nodes.Length].Position;
                Vector3 after = samples[Mathf.Min(last, next + 1) * nodes.Length].Position;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var from = samples[start + i];
                    var to = samples[end + i];
                    var node = nodes[i];
                    if (node == null) continue;
                    if (i != 0 && node.gameObject.activeSelf != from.Active) node.gameObject.SetActive(from.Active);
                    Vector3 position = i == 0 && sample != next
                        ? SmoothPosition(before, from.Position, to.Position, after, blend)
                        : Vector3.LerpUnclamped(from.Position, to.Position, blend);
                    node.SetLocalPositionAndRotation(position,
                        Quaternion.SlerpUnclamped(from.Rotation, to.Rotation, blend));
                    // Keep a facing flip discrete so the silhouette never collapses through a scale of zero.
                    node.localScale = Mathf.Sign(from.Scale.x) == Mathf.Sign(to.Scale.x)
                        ? Vector3.LerpUnclamped(from.Scale, to.Scale, blend) : from.Scale;
                }
                foreach (var sprite in sprites) if (sprite != null) sprite.color = tint;
                SetVisible(true);
            }

            private static Vector3 SmoothPosition(Vector3 before, Vector3 from, Vector3 to, Vector3 after, float t)
                => new Vector3(SmoothAxis(before.x, from.x, to.x, after.x, t),
                    SmoothAxis(before.y, from.y, to.y, after.y, t), Mathf.LerpUnclamped(from.z, to.z, t));

            // Preserve the simulated endpoints and flatten the tangent at stops or reversals.
            private static float SmoothAxis(float before, float from, float to, float after, float t)
            {
                float step = to - from;
                float startSlope = JoinSlope(from - before, step);
                float endSlope = JoinSlope(step, after - to);
                return Mathf.LerpUnclamped(from, to, t * t * (3f - 2f * t))
                    + t * (1f - t) * ((1f - t) * startSlope - t * endSlope);
            }

            private static float JoinSlope(float previous, float next)
                => previous * next > 0f ? 2f * previous * next / (previous + next) : 0f;

            public void SetVisible(bool visible)
            {
                if (root != null && root.activeSelf != visible) root.SetActive(visible);
            }

            public void Dispose()
            {
                if (root != null) UnityEngine.Object.Destroy(root);
            }
        }
    }
}
