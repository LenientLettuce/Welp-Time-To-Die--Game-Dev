using UnityEngine;
using UnityEngine.InputSystem;
using System;

namespace WelpTimeToDie.Cameras
{
    [RequireComponent(typeof(MapCameraController), typeof(Camera))]
    public sealed class MapCameraInput : MonoBehaviour
    {
        public Func<Vector2, bool> IsPointerOverHud { private get; set; }
        public Func<Vector2, bool> IsRightClickCaptured { private get; set; }
        private MapCameraController controller;
        private Camera mapCamera;
        private Vector2 lastPointerPosition;
        private Vector2 dragOrigin;
        private bool dragging;
        private bool browseGesture;

        private void Awake()
        {
            controller = GetComponent<MapCameraController>();
            mapCamera = GetComponent<Camera>();
        }

        private void Update()
        {
            if (Time.timeScale == 0) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                dragOrigin = lastPointerPosition = pointer;
                dragging = false;
                browseGesture = mapCamera.pixelRect.Contains(pointer) && !IsOverHud(pointer) &&
                    IsRightClickCaptured?.Invoke(pointer) != true;
                if (browseGesture) controller.BeginBrowse();
            }
            if (mouse.rightButton.isPressed && browseGesture)
            {
                if ((pointer - dragOrigin).sqrMagnitude > 9f) dragging = true;
                if (dragging)
                {
                    Vector2 delta = mapCamera.ScreenToWorldPoint(lastPointerPosition) - mapCamera.ScreenToWorldPoint(pointer);
                    controller.Pan(delta);
                }
                lastPointerPosition = pointer;
            }
            if (mouse.rightButton.wasReleasedThisFrame) browseGesture = false;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f && !IsOverHud(pointer))
                controller.ZoomBy(scroll / 120f, pointer);
        }

        private bool IsOverHud(Vector2 pointer) => IsPointerOverHud?.Invoke(pointer) == true;

        private void OnApplicationFocus(bool focused)
        {
            dragging = false;
            browseGesture = false;
        }
    }
}
