using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuckovController.UI.Settings
{
    internal static partial class ControllerSettingsPanelBuilder
    {
        // Per-content row counter; key = instanceID of parent RectTransform.
        private static readonly Dictionary<int, int> _rowIndexByParent = new();

        // Row Y: -25, -83, -141, ... (step 58).
        internal const float RowYStart = -25f;
        internal const float RowYStep  = 58f;

        // When non-null, freshly-built row RTs are appended here for section collapse/reflow tracking.
        internal static System.Collections.Generic.List<RectTransform>? _collectRowsInto;

        // Row width in canvas units — rows are this wide, centred in the (host-dependent) Content.
        // Set from the live tab-content width in BuildInto so it matches whatever host we're in.
        internal static float RowWidth = 1416f;

        // Make our tab content root fill its host container the way native tabs do — copy the live
        // Common-tab content RectTransform so it adapts to both the smaller main-menu OptionsPanel
        // and the larger pause-menu one. Falls back to explicit full stretch.
        private static void StretchRootToHost(RectTransform root)
        {
            var sibling = FindNativeTabContentSibling(root);
            if (sibling != null)
            {
                root.anchorMin = sibling.anchorMin;
                root.anchorMax = sibling.anchorMax;
                root.pivot     = sibling.pivot;
                root.offsetMin = sibling.offsetMin;
                root.offsetMax = sibling.offsetMax;
                return;
            }

            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot     = new Vector2(0.5f, 0.5f);
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            Log.Warn("StretchRootToHost: native Common-tab content not found — applied fallback full stretch.");
        }

        // Walk up to the owning OptionsPanel, read tabButtons[0] ("Common") + its `tab` content —
        // the live native sibling that already fills the host. Null on any miss.
        private static RectTransform? FindNativeTabContentSibling(RectTransform root)
        {
            try
            {
                var panelType = DuckovController.Patches.OptionsPanelPatch.ResolveType();
                if (panelType == null) return null;

                Component? panel = null;
                for (var cur = root.parent; cur != null; cur = cur.parent)
                {
                    if (cur.GetComponent(panelType) is Component c) { panel = c; break; }
                }
                if (panel == null) return null;

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                if (panelType.GetField("tabButtons", flags)?.GetValue(panel)
                    is not System.Collections.IList tabButtons || tabButtons.Count == 0)
                    return null;

                if (tabButtons[0] is not Component commonTab) return null;
                var tabField = commonTab.GetType().GetField("tab", flags);
                if (tabField?.GetValue(commonTab) is not GameObject commonContent) return null;

                return commonContent.transform as RectTransform;
            }
            catch (Exception e)
            {
                Log.Warn($"FindNativeTabContentSibling: {e.Message}");
                return null;
            }
        }

        // Inner ScrollRect filling the tab; Content sized after all rows are added. Rows scroll
        // independently of the game's outer options ScrollView.
        private static RectTransform CreateInnerScroll(RectTransform root)
        {
            var scrollGo = new GameObject("ControllerSettings_Scroll",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
            var scrollRt = (RectTransform)scrollGo.transform;
            scrollRt.SetParent(root, false);
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = Vector2.zero;
            var scrollImg = scrollGo.GetComponent<Image>();
            scrollImg.color = new Color(0f, 0f, 0f, 0f); // invisible but raycastable for wheel
            scrollImg.raycastTarget = true;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            // Clip with RectMask2D, NOT a stencil Mask. A stencil Mask nested inside the game's own
            // options Mask forces our rows to a 2-level stencil (==3) whose second bit is written by
            // a flimsy null-sprite/near-zero-alpha mask graphic — the value boxes then failed the
            // stencil test and rendered nothing (while stencil-independent TMP text still showed).
            // RectMask2D clips by rectangle in-shader and adds NO stencil level, so our graphics keep
            // the game's single stencil (==1) and render like native rows. A transparent raycast
            // Image keeps the scroll wheel working (RectMask2D itself isn't a raycast target).
            var viewportGo = new GameObject("Viewport",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            var viewportRt = (RectTransform)viewportGo.transform;
            viewportRt.SetParent(scrollRt, false);
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0f);
            vpImg.raycastTarget = true;
            scroll.viewport = viewportRt;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            var contentRt = (RectTransform)contentGo.transform;
            contentRt.SetParent(viewportRt, false);
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0f, 4000f);
            contentRt.anchoredPosition = Vector2.zero;
            scroll.content = contentRt;

            return contentRt;
        }

        // Size scroll Content to actual row count; floor at the viewport height so Content always
        // fills the (host-dependent) scroll area.
        internal static void SetContentHeight(RectTransform contentRt, int rowCount)
        {
            float viewportHeight = (contentRt.parent as RectTransform)?.rect.height ?? 0f;
            float floor = viewportHeight > 1f ? viewportHeight : 464f;
            float height = Mathf.Max(rowCount * RowYStep + 32f, floor);
            contentRt.sizeDelta = new Vector2(contentRt.sizeDelta.x, height);
        }

        private static void AddPlainText(RectTransform parent, string text)
        {
            var go = new GameObject("PlainText",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = 20f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Left;
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 32f;
        }
    }
}
