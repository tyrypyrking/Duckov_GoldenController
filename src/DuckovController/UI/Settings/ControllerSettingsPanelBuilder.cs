using UnityEngine;
using UnityEngine.UI;

namespace DuckovController.UI.Settings
{
    // Builds the Controller Mod settings tab by constructing our OWN row GameObjects from
    // scratch, skinned 1:1 native via NativeRowStyle (baked deterministic style + the game's
    // ProceduralImage rounded corners + LeTai.TrueShadow). No cloning of live game rows — that
    // clone-vs-live disconnect (game-driven LayoutGroup/CSF/HLG) caused a run of layout bugs.
    // Each row carries a ControllerSettingsRowMarker for X-reset (OptionsPanelTabCycler).
    internal static partial class ControllerSettingsPanelBuilder
    {
        // Retained only so section files' `ActiveDropdownTemplate!` refs compile; unused by the
        // static builders (kept null-safe).
        internal static GameObject? ActiveDropdownTemplate;

        // Section registry — add new sections here.
        private static readonly ISettingsSection[] _sections =
        {
            new Sections.SmartTakeSection(),
            new Sections.SmartHealSection(),
            new Sections.AimAssistSection(),
            new Sections.CostDisplaySection(),
            new Sections.HapticsSection(),
        };

        internal static ControllerSettingsPanel BuildInto(
            RectTransform root, Config.ControllerConfig cfg, string settingsPath,
            GameObject? dropdownRowTemplate,
            GameObject? sliderRowTemplate = null)
        {
            ActiveDropdownTemplate = dropdownRowTemplate;
            var panel = root.gameObject.AddComponent<ControllerSettingsPanel>();
            panel.Cfg = cfg;
            panel.SettingsPath = settingsPath;

            // Fill the host container the way native tabs do: mirror the live Common-tab
            // content RectTransform (stretch anchors) instead of baking main-menu numbers.
            // The pause-menu OptionsPanel container is larger; stretch anchors adapt to both
            // hosts automatically (they're container-relative), and copying the live sibling
            // sidesteps the CanvasScaler/Deck-units pitfall that baking numbers would hit.
            StretchRootToHost(root);

            // The tab-content container ("Content") runs a VerticalLayoutGroup. Native tab
            // contents escape it via LayoutElement.ignoreLayout=true — that's how they keep
            // their own ContentSizeFitter-driven, overlapping top-pinned rects. Our clone
            // stripped that LayoutElement, so without ignoreLayout the group grabs our root,
            // top-pins it, and (no preferred height) crushes it to height 0 — the inner
            // ScrollRect viewport then becomes 0-tall and masks away every row (looks empty,
            // only the focus chevron shows). ignoreLayout=true keeps the StretchRootToHost
            // size (matches the live host) and lets our inner scroll own the layout.
            var rootLe = root.GetComponent<LayoutElement>() ?? root.gameObject.AddComponent<LayoutElement>();
            rootLe.ignoreLayout = true;

            // Drop layout components from root; rows use absolute positioning inside inner ScrollRect.
            var oldVlg = root.GetComponent<VerticalLayoutGroup>();
            if (oldVlg != null) UnityEngine.Object.DestroyImmediate(oldVlg);
            var oldCsf = root.GetComponent<ContentSizeFitter>();
            if (oldCsf != null) UnityEngine.Object.DestroyImmediate(oldCsf);

            // Inner ScrollRect stretches to fill root; rows scroll independently of the game's outer ScrollView.
            var listRoot = CreateInnerScroll(root);

            // Reset row-index counter for this content root.
            _rowIndexByParent[listRoot.GetInstanceID()] = 0;

            // Row width = the live content width (prefer the native tab-content width for a clean
            // read, fall back to our root rect, then the 1416 default). Static rows are built to
            // this; no live template is required.
            float w = 0f;
            if (dropdownRowTemplate?.transform is RectTransform tr) w = tr.rect.width > 1f ? tr.rect.width : tr.sizeDelta.x;
            if (w < 1f) w = root.rect.width;
            if (w > 1f) RowWidth = w;
            NativeRowStyle.EnsureAssets();

            panel.ListRoot = listRoot;
            foreach (var section in _sections)
            {
                var label = AddSectionHeaderStatic(listRoot, section.Title, out var headerRt);

                var record = new ControllerSettingsPanel.SectionLayout
                {
                    Title = section.Title,
                    HeaderLabel = label,
                    Header = headerRt,
                    IsEnabled = section.IsEnabled,
                };

                var collected = new System.Collections.Generic.List<RectTransform>();
                _collectRowsInto = collected;
                section.Build(panel, listRoot, sliderRowTemplate);
                _collectRowsInto = null;

                if (collected.Count == 0)
                    Log.Warn($"ControllerSettings: section '{section.Title}' added no rows — no master control, cannot collapse/expand.");

                if (collected.Count > 0)
                {
                    record.MasterRow = collected[0];
                    for (int i = 1; i < collected.Count; i++) record.SubRows.Add(collected[i]);
                }
                panel.Sections.Add(record);
            }

            // Size scroll Content to fit all rows. Rebuild first so the freshly-created
            // stretch scroll/viewport resolve their rects (viewport height drives the
            // Content floor); without this the viewport reads 0 and the floor falls back.
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            int rowCount = _rowIndexByParent.TryGetValue(listRoot.GetInstanceID(), out int n) ? n : 0;
            SetContentHeight(listRoot, rowCount);

            panel.RelayoutSections();

            return panel;
        }
    }
}
