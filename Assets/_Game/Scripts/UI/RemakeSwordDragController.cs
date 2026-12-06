using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public enum RemakeSwordDragSourceKind
    {
        Bag = 0,
        Equipped = 1,
        FodderSlot = 2
    }

    public enum RemakeSwordDropTargetKind
    {
        MainSlot = 0,
        FodderSlot = 1,
        FodderArea = 2,
        EquippedSlot = 3,
        EquippedArea = 4,
        BagArea = 5
    }

    public readonly struct RemakeSwordDragPayload
    {
        public readonly RemakeSwordDragSourceKind SourceKind;
        public readonly int SourceIndex;
        public readonly int SwordLevel;

        public RemakeSwordDragPayload(RemakeSwordDragSourceKind sourceKind, int sourceIndex, int swordLevel)
        {
            SourceKind = sourceKind;
            SourceIndex = sourceIndex;
            SwordLevel = swordLevel;
        }
    }

    public readonly struct RemakeSwordDropZone
    {
        public readonly VisualElement Element;
        public readonly RemakeSwordDropTargetKind TargetKind;
        public readonly int TargetIndex;
        public readonly int Priority;

        public RemakeSwordDropZone(VisualElement element, RemakeSwordDropTargetKind targetKind, int targetIndex, int priority)
        {
            Element = element;
            TargetKind = targetKind;
            TargetIndex = targetIndex;
            Priority = priority;
        }
    }

    /// <summary>
    /// Unified Pointer Tap + Drag-and-Drop controller for SwordPath (Kiếm Lộ).
    /// Binds directly onto VisualElement sword tiles (no Unity Button Clickable pointer-capture conflict!),
    /// cleanly distinguishing short tap (< threshold -> open 3-row square action panel) from drag (>= threshold ->
    /// floating sword ghost + live drop-zone highlighting + drop execution).
    /// </summary>
    public sealed class RemakeSwordDragController
    {
        private const float MouseDragThresholdPx = 8f;
        private const float TouchDragThresholdPx = 12f;

        private static RemakeSwordDragController _activeDragInstance;
        public static bool IsAnyDragActive => _activeDragInstance != null && _activeDragInstance._isDragging;

        internal static VisualElement ResolveDocumentRoot(VisualElement element)
        {
            if (element == null) return null;
            VisualElement panelRoot = element.panel != null ? element.panel.visualTree : null;
            VisualElement cur = element;
            while (cur.parent != null && cur.parent != panelRoot)
                cur = cur.parent;
            return cur;
        }

        private readonly VisualElement _host;
        private readonly List<RemakeSwordDropZone> _dropZones = new List<RemakeSwordDropZone>(28);
        private readonly Func<RemakeSwordDragPayload, RemakeSwordDropTargetKind, int, bool> _canDrop;
        private readonly Func<RemakeSwordDragPayload, RemakeSwordDropTargetKind, int, string> _getHint;
        private readonly Func<RemakeSwordDragPayload, RemakeSwordDropTargetKind, int, bool> _onDrop;
        private readonly Action<RemakeSwordDragPayload> _onDropOutside;
        private readonly Action _onBeforeDragStart;

        private VisualElement _trackedPanelRoot;
        private bool _pointerTracking;
        private bool _isDragging;
        private bool _isTouchPointer;
        private int _activePointerId = -1;
        private Vector2 _pointerDownPos;
        private RemakeSwordDragPayload _activePayload;
        private VisualElement _activeSourceElement;
        private Action<VisualElement, RemakeSwordDragPayload> _activeOnTap;
        private VisualElement _ghostRoot;
        private Label _ghostHintLabel;
        private VisualElement _hoveredZoneEl;

        public RemakeSwordDragController(
            VisualElement host,
            Func<RemakeSwordDragPayload, RemakeSwordDropTargetKind, int, bool> canDrop,
            Func<RemakeSwordDragPayload, RemakeSwordDropTargetKind, int, string> getHint,
            Func<RemakeSwordDragPayload, RemakeSwordDropTargetKind, int, bool> onDrop,
            Action<RemakeSwordDragPayload> onDropOutside = null,
            Action onBeforeDragStart = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _canDrop = canDrop ?? ((_, __, ___) => false);
            _getHint = getHint ?? ((_, __, ___) => "");
            _onDrop = onDrop ?? ((_, __, ___) => false);
            _onDropOutside = onDropOutside;
            _onBeforeDragStart = onBeforeDragStart;

            _host.RegisterCallback<DetachFromPanelEvent>(_ => CancelDrag());
            _host.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (_isDragging) CancelDrag();
            });
        }

        public void RegisterDropZone(VisualElement element, RemakeSwordDropTargetKind kind, int targetIndex = -1, int priority = 0)
        {
            if (element == null) return;
            _dropZones.Add(new RemakeSwordDropZone(element, kind, targetIndex, priority));
        }

        public void RegisterDraggable(
            VisualElement element,
            RemakeSwordDragSourceKind sourceKind,
            int sourceIndex,
            int swordLevel,
            Action<VisualElement, RemakeSwordDragPayload> onTap = null)
        {
            if (element == null) return;
            var payload = new RemakeSwordDragPayload(sourceKind, sourceIndex, swordLevel);
            element.AddToClassList("sword-draggable");

            element.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.pointerType == "mouse" && evt.button != 0) return;
                CancelDrag();

                _pointerTracking = true;
                _isDragging = false;
                _isTouchPointer = evt.pointerType != "mouse";
                _activePointerId = evt.pointerId;
                _pointerDownPos = evt.position;
                _activePayload = payload;
                _activeSourceElement = element;
                _activeOnTap = onTap;

                AttachPanelTrackingCallbacks();
                // On mouse, stop ScrollView from reacting while preparing drag/tap on sword tile
                if (!_isTouchPointer)
                    evt.StopPropagation();
            });
        }

        private void AttachPanelTrackingCallbacks()
        {
            DetachPanelTrackingCallbacks();
            _trackedPanelRoot = _host.panel != null ? _host.panel.visualTree : _host;
            if (_trackedPanelRoot == null) return;
            _trackedPanelRoot.RegisterCallback<PointerMoveEvent>(OnPanelPointerMove, TrickleDown.TrickleDown);
            _trackedPanelRoot.RegisterCallback<PointerUpEvent>(OnPanelPointerUp, TrickleDown.TrickleDown);
            _trackedPanelRoot.RegisterCallback<PointerCancelEvent>(OnPanelPointerCancel, TrickleDown.TrickleDown);
        }

        private void DetachPanelTrackingCallbacks()
        {
            if (_trackedPanelRoot == null) return;
            _trackedPanelRoot.UnregisterCallback<PointerMoveEvent>(OnPanelPointerMove, TrickleDown.TrickleDown);
            _trackedPanelRoot.UnregisterCallback<PointerUpEvent>(OnPanelPointerUp, TrickleDown.TrickleDown);
            _trackedPanelRoot.UnregisterCallback<PointerCancelEvent>(OnPanelPointerCancel, TrickleDown.TrickleDown);
            _trackedPanelRoot = null;
        }

        private void OnPanelPointerMove(PointerMoveEvent evt)
        {
            if (!_pointerTracking || evt.pointerId != _activePointerId) return;
            Vector2 pos = evt.position;

            if (!_isDragging)
            {
                float threshold = _isTouchPointer ? TouchDragThresholdPx : MouseDragThresholdPx;
                if (Vector2.Distance(pos, _pointerDownPos) < threshold)
                    return;
                BeginDrag(pos);
            }

            if (_isDragging)
            {
                UpdateGhostPosition(pos);
                UpdateHoverFeedback(pos);
                evt.StopImmediatePropagation();
            }
        }

        private void OnPanelPointerUp(PointerUpEvent evt)
        {
            if (!_pointerTracking || evt.pointerId != _activePointerId) return;

            bool wasDragging = _isDragging;
            Vector2 dropPos = evt.position;
            RemakeSwordDragPayload payload = _activePayload;
            VisualElement srcEl = _activeSourceElement;
            var tapCb = _activeOnTap;

            if (!wasDragging)
            {
                CancelDrag();
                evt.StopImmediatePropagation();
                tapCb?.Invoke(srcEl, payload);
                return;
            }

            evt.StopImmediatePropagation();
            bool matched = TryFindBestDropZone(dropPos, payload, out var bestZone);
            CancelDrag();

            if (matched)
                _onDrop(payload, bestZone.TargetKind, bestZone.TargetIndex);
            else
                _onDropOutside?.Invoke(payload);
        }

        private void OnPanelPointerCancel(PointerCancelEvent evt)
        {
            if (_pointerTracking && evt.pointerId == _activePointerId)
                CancelDrag();
        }

        private void BeginDrag(Vector2 panelPos)
        {
            _isDragging = true;
            _activeDragInstance = this;
            _onBeforeDragStart?.Invoke();

            if (_host.panel != null)
                _host.CapturePointer(_activePointerId);

            _activeSourceElement?.AddToClassList("sword-dragging-source");
            RemakeAudioService.Instance?.PlayClick();

            for (int i = 0; i < _dropZones.Count; i++)
            {
                var z = _dropZones[i];
                if (z.Element != null && _canDrop(_activePayload, z.TargetKind, z.TargetIndex))
                    z.Element.AddToClassList("sword-drop-valid");
            }

            CreateGhostOverlay(_activePayload);
            UpdateGhostPosition(panelPos);
            UpdateHoverFeedback(panelPos);
        }

        private void CreateGhostOverlay(RemakeSwordDragPayload payload)
        {
            RemoveGhostOverlay();
            VisualElement visualRoot = ResolveDocumentRoot(_host);
            if (visualRoot == null) return;

            var ghost = new VisualElement
            {
                name = "sword-drag-ghost",
                pickingMode = PickingMode.Ignore
            };
            ghost.AddToClassList("sword-drag-ghost");

            var ico = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    width = 48,
                    height = 48,
                    backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(Mathf.Clamp(payload.SwordLevel, 1, 10)))
                }
            };
            ico.AddToClassList("icon-fixed");
            ghost.Add(ico);

            var lvLbl = new Label($"Lv.{payload.SwordLevel}")
            {
                pickingMode = PickingMode.Ignore
            };
            lvLbl.AddToClassList("sword-drag-ghost-lv");
            ghost.Add(lvLbl);

            _ghostHintLabel = new Label("")
            {
                pickingMode = PickingMode.Ignore
            };
            _ghostHintLabel.AddToClassList("sword-drag-ghost-hint");
            _ghostHintLabel.style.display = DisplayStyle.None;
            ghost.Add(_ghostHintLabel);

            visualRoot.Add(ghost);
            _ghostRoot = ghost;
        }

        private void UpdateGhostPosition(Vector2 panelPos)
        {
            if (_ghostRoot == null) return;
            Vector2 localPos = _ghostRoot.parent != null ? _ghostRoot.parent.WorldToLocal(panelPos) : panelPos;
            _ghostRoot.style.translate = new Translate(localPos.x - 38f, localPos.y - 52f, 0f);
        }

        private void UpdateHoverFeedback(Vector2 panelPos)
        {
            VisualElement nextHovered = null;
            string hint = "";

            if (TryFindBestDropZone(panelPos, _activePayload, out var zone))
            {
                nextHovered = zone.Element;
                hint = _getHint(_activePayload, zone.TargetKind, zone.TargetIndex);
            }
            else if (_activePayload.SourceKind == RemakeSwordDragSourceKind.FodderSlot)
            {
                hint = "Thả để gỡ phôi";
            }

            if (_hoveredZoneEl != nextHovered)
            {
                _hoveredZoneEl?.RemoveFromClassList("sword-drop-hover");
                _hoveredZoneEl = nextHovered;
                _hoveredZoneEl?.AddToClassList("sword-drop-hover");
            }

            if (_ghostHintLabel != null)
            {
                bool show = !string.IsNullOrEmpty(hint);
                _ghostHintLabel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show && _ghostHintLabel.text != hint)
                    _ghostHintLabel.text = hint;
            }
        }

        private bool TryFindBestDropZone(Vector2 panelPos, RemakeSwordDragPayload payload, out RemakeSwordDropZone best)
        {
            best = default;
            bool found = false;
            int bestPriority = int.MinValue;

            for (int i = 0; i < _dropZones.Count; i++)
            {
                var z = _dropZones[i];
                if (z.Element == null || z.Element.panel == null) continue;
                if (!z.Element.worldBound.Contains(panelPos)) continue;
                if (!_canDrop(payload, z.TargetKind, z.TargetIndex)) continue;

                if (!found || z.Priority > bestPriority)
                {
                    best = z;
                    bestPriority = z.Priority;
                    found = true;
                }
            }
            return found;
        }

        public void CancelDrag()
        {
            DetachPanelTrackingCallbacks();

            if (_isDragging && _activePointerId >= 0 && _host.HasPointerCapture(_activePointerId))
                _host.ReleasePointer(_activePointerId);

            _pointerTracking = false;
            _isDragging = false;
            if (_activeDragInstance == this)
                _activeDragInstance = null;
            _isTouchPointer = false;
            _activePointerId = -1;
            _activeSourceElement?.RemoveFromClassList("sword-dragging-source");
            _activeSourceElement = null;
            _activeOnTap = null;

            _hoveredZoneEl?.RemoveFromClassList("sword-drop-hover");
            _hoveredZoneEl = null;

            for (int i = 0; i < _dropZones.Count; i++)
            {
                var el = _dropZones[i].Element;
                if (el == null) continue;
                el.RemoveFromClassList("sword-drop-valid");
                el.RemoveFromClassList("sword-drop-hover");
            }

            RemoveGhostOverlay();
        }

        private void RemoveGhostOverlay()
        {
            if (_ghostRoot != null)
            {
                _ghostRoot.RemoveFromHierarchy();
                _ghostRoot = null;
            }
            _ghostHintLabel = null;
        }
    }
}
