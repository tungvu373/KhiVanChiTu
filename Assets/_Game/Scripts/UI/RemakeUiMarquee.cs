using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Lightweight UI Toolkit horizontal marquee helper.
    /// Automatically stays static when text fits cleanly inside its container,
    /// and smoothly loops (pause -> scroll left -> pause -> reset) only when text overflows.
    /// </summary>
    public static class RemakeUiMarquee
    {
        public static VisualElement CreateMarqueeLabel(
            string text,
            float fontSize,
            Color? color = null,
            string cssClass = null,
            FontStyle fontStyle = FontStyle.Normal,
            float speedPxPerSec = 28f,
            float pauseStartSec = 1.2f,
            float pauseEndSec = 0.85f)
        {
            var clip = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    overflow = Overflow.Hidden,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    flexGrow = 1,
                    flexShrink = 1,
                    minWidth = 0
                }
            };
            clip.AddToClassList("marquee-clip");

            var lbl = new Label(text ?? "")
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    fontSize = fontSize,
                    unityFontStyleAndWeight = fontStyle,
                    whiteSpace = WhiteSpace.NoWrap,
                    overflow = Overflow.Visible,
                    flexShrink = 0,
                    marginTop = 0,
                    marginBottom = 0,
                    marginLeft = 0,
                    marginRight = 0,
                    paddingTop = 0,
                    paddingBottom = 0,
                    paddingLeft = 0,
                    paddingRight = 0
                }
            };
            if (color.HasValue) lbl.style.color = color.Value;
            if (!string.IsNullOrEmpty(cssClass)) lbl.AddToClassList(cssClass);
            clip.Add(lbl);

            AttachTicker(clip, lbl, speedPxPerSec, pauseStartSec, pauseEndSec);
            return clip;
        }

        /// <summary>
        /// Wraps an existing UXML Label in-place inside a clipping marquee container (safe to call once during bind).
        /// </summary>
        public static void WrapExistingLabel(
            Label lbl,
            float speedPxPerSec = 28f,
            float pauseStartSec = 1.2f,
            float pauseEndSec = 0.85f)
        {
            if (lbl == null || lbl.parent == null) return;
            if (lbl.parent.ClassListContains("marquee-clip")) return;

            var parent = lbl.parent;
            int idx = parent.IndexOf(lbl);
            var clip = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    overflow = Overflow.Hidden,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    flexGrow = 1,
                    flexShrink = 1,
                    minWidth = 0
                }
            };
            clip.AddToClassList("marquee-clip");

            parent.Insert(idx, clip);
            lbl.RemoveFromHierarchy();
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.overflow = Overflow.Visible;
            lbl.style.textOverflow = TextOverflow.Clip;
            lbl.style.flexShrink = 0;
            clip.Add(lbl);

            AttachTicker(clip, lbl, speedPxPerSec, pauseStartSec, pauseEndSec);
        }

        private static void AttachTicker(
            VisualElement clip,
            Label lbl,
            float speedPxPerSec,
            float pauseStartSec,
            float pauseEndSec)
        {
            const float stepSec = 0.033f;
            float phaseTimer = 0f;
            float offsetX = 0f;
            int phase = 0; // 0 = start pause, 1 = scroll left, 2 = end pause
            string lastText = null;
            float lastClipW = -1f;
            float cachedOverflowPx = 0f;
            bool isScrolling = false;
            IVisualElementScheduledItem item = null;

            void ResetTransform()
            {
                offsetX = 0f;
                phase = 0;
                phaseTimer = 0f;
                lbl.style.translate = new Translate(0f, 0f);
            }

            void ReevaluateOverflow()
            {
                if (clip.panel == null || clip.resolvedStyle.display == DisplayStyle.None)
                {
                    if (isScrolling)
                    {
                        isScrolling = false;
                        item?.Pause();
                    }
                    return;
                }

                string curText = lbl.text ?? "";
                float clipW = clip.contentRect.width;
                if (float.IsNaN(clipW) || clipW < 8f || string.IsNullOrEmpty(curText))
                {
                    if (isScrolling)
                    {
                        isScrolling = false;
                        item?.Pause();
                    }
                    return;
                }

                bool textChanged = !string.Equals(curText, lastText, StringComparison.Ordinal);
                bool widthChanged = Mathf.Abs(clipW - lastClipW) > 1.0f;
                if (textChanged || widthChanged)
                {
                    lastText = curText;
                    lastClipW = clipW;
                    float textW = lbl.contentRect.width;
                    if (float.IsNaN(textW) || textW <= 0f || textChanged)
                    {
                        Vector2 measured = lbl.MeasureTextSize(curText, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                        textW = measured.x;
                    }
                    cachedOverflowPx = textW - clipW;
                    if (textChanged) ResetTransform();
                }

                if (cachedOverflowPx <= 2f)
                {
                    if (offsetX != 0f) ResetTransform();
                    if (isScrolling)
                    {
                        isScrolling = false;
                        item?.Pause();
                    }
                }
                else if (!isScrolling)
                {
                    isScrolling = true;
                    item?.Resume();
                }
            }

            item = clip.schedule.Execute(() =>
            {
                if (clip.panel == null || clip.resolvedStyle.display == DisplayStyle.None)
                {
                    isScrolling = false;
                    item?.Pause();
                    return;
                }

                string curText = lbl.text ?? "";
                float clipW = clip.contentRect.width;
                if (float.IsNaN(clipW) || clipW < 8f || string.IsNullOrEmpty(curText))
                {
                    isScrolling = false;
                    item?.Pause();
                    return;
                }

                if (!string.Equals(curText, lastText, StringComparison.Ordinal) || Mathf.Abs(clipW - lastClipW) > 1.0f)
                {
                    ReevaluateOverflow();
                    if (!isScrolling) return;
                }

                float maxScroll = cachedOverflowPx + 10f;
                if (phase == 0)
                {
                    phaseTimer += stepSec;
                    if (phaseTimer >= pauseStartSec)
                    {
                        phase = 1;
                        phaseTimer = 0f;
                    }
                }
                else if (phase == 1)
                {
                    offsetX += speedPxPerSec * stepSec;
                    if (offsetX >= maxScroll)
                    {
                        offsetX = maxScroll;
                        phase = 2;
                        phaseTimer = 0f;
                    }
                    lbl.style.translate = new Translate(-offsetX, 0f);
                }
                else
                {
                    phaseTimer += stepSec;
                    if (phaseTimer >= pauseEndSec)
                    {
                        ResetTransform();
                    }
                }
            }).Every(33);
            item.Pause();

            // Event-driven overflow detection: 0 callbacks/sec when text fits cleanly!
            clip.RegisterCallback<GeometryChangedEvent>(_ => ReevaluateOverflow());
            lbl.RegisterCallback<GeometryChangedEvent>(_ => ReevaluateOverflow());
            clip.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                isScrolling = false;
                item?.Pause();
            });
            clip.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                lastClipW = -1f;
                clip.schedule.Execute(ReevaluateOverflow).StartingIn(16);
            });
        }
    }
}
