using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WelpTimeToDie.RectanglePrototype
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class MovementAimDial : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private static readonly Color32 Grid = new Color32(67, 99, 119, 255);
        private static readonly Color32 Accent = new Color32(116, 228, 246, 255);
        private Vector2 aim;
        private float Radius => Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f - 7;

        public bool Interactable { get; set; }
        public event Action<Vector2> AimChanged;

        public void SetAim(Vector2 value)
        {
            if (aim == value) return;
            aim = value;
            SetVerticesDirty();
        }

        public void OnPointerDown(PointerEventData data) => ReadPointer(data);
        public void OnDrag(PointerEventData data) => ReadPointer(data);
        public void OnPointerUp(PointerEventData data) => ReadPointer(data);

        private void ReadPointer(PointerEventData data)
        {
            if (!Interactable || data.button != PointerEventData.InputButton.Left || Radius <= 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, data.position,
                data.pressEventCamera, out Vector2 point)) return;
            Vector2 offset = (point - rectTransform.rect.center) / Radius;
            Vector2 direction = offset.sqrMagnitude < 0.0001f ? aim.normalized : offset.normalized;
            float power = Mathf.Clamp(offset.magnitude, RectangleCombat.MinMovementPower, 1f);
            AimChanged?.Invoke(direction * power);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = Radius;
            if (radius <= 0) return;
            Vector2 center = rectTransform.rect.center;
            Circle(mesh, center, radius, new Color32(24, 40, 52, 255), true);
            Circle(mesh, center, radius, Grid, false);
            Circle(mesh, center, radius * RectangleCombat.LegacyMovementPower, Grid, false);
            Line(mesh, center - Vector2.right * radius, center + Vector2.right * radius, 1, Grid);
            Line(mesh, center - Vector2.up * radius, center + Vector2.up * radius, 1, Grid);
            Vector2 tip = center + aim * radius;
            Line(mesh, center, tip, 2, Accent);
            Circle(mesh, tip, 5, Accent, true);
        }

        private static void Circle(VertexHelper mesh, Vector2 center, float radius, Color32 tint, bool filled)
        {
            const int segments = 48;
            Vector2 previous = center + Vector2.right * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * (Mathf.PI * 2 / segments);
                Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                if (filled)
                {
                    int index = mesh.currentVertCount;
                    mesh.AddVert(center, tint, Vector2.zero);
                    mesh.AddVert(previous, tint, Vector2.zero);
                    mesh.AddVert(next, tint, Vector2.zero);
                    mesh.AddTriangle(index, index + 1, index + 2);
                }
                else Line(mesh, previous, next, 1, tint);
                previous = next;
            }
        }

        private static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color32 tint)
        {
            Vector2 normal = Vector2.Perpendicular(end - start).normalized * (width * 0.5f);
            int index = mesh.currentVertCount;
            mesh.AddVert(start - normal, tint, Vector2.zero);
            mesh.AddVert(start + normal, tint, Vector2.zero);
            mesh.AddVert(end + normal, tint, Vector2.zero);
            mesh.AddVert(end - normal, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
