using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuckovController.UI.Settings
{
    // STATIC row construction — builds our own GameObjects skinned 1:1 native via NativeRowStyle
    // (game ProceduralImage rounded corners + TrueShadow). No cloning of live game rows; no
    // dependency on game-driven LayoutGroup/CSF/HLG. Selector rows cycle in place via A
    // (BooleanToggleMarker); slider rows step via D-pad (ControllerSliderInputMarker).
    internal static partial class ControllerSettingsPanelBuilder
    {
        // Row root: fixed width, centred in the (host-dependent) content, stacked by index.
        // Pivot centre + top anchor so RelayoutSections' `pos.y = RowYStart - i*RowYStep` lands right.
        private static RectTransform NewRow(RectTransform list, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(list, false);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(RowWidth, NativeRowStyle.RowHeight);

            int key = list.GetInstanceID();
            if (!_rowIndexByParent.TryGetValue(key, out int idx)) idx = 0;
            _rowIndexByParent[key] = idx + 1;
            rt.anchoredPosition = new Vector2(0f, RowYStart - idx * RowYStep);

            if (_collectRowsInto != null) _collectRowsInto.Add(rt);
            return rt;
        }

        // Place a child relative to the row's top-left corner (native rows anchor children there).
        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
        }

        private static void StretchIn(RectTransform rt, float left, float right)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-right, 0f);
        }

        private const float RowMidY = -NativeRowStyle.RowHeight / 2f; // child Y (row centre from top-left)

        // ---- section header (gold label, not focusable) ----
        private static TextMeshProUGUI AddSectionHeaderStatic(RectTransform list, string text, out RectTransform headerRt)
        {
            var rt = NewRow(list, $"Header_{text}");
            headerRt = rt;
            var label = NativeRowStyle.MakeLabel(rt, "Label", text, NativeRowStyle.LabelFontSize + 1f,
                NativeRowStyle.HeaderGold, TextAlignmentOptions.Left);
            label.fontStyle |= FontStyles.Bold;
            // Same placement as row name labels so header text shares their left column edge.
            // Width matches LabelW; wrapping is off + overflow on, so long titles extend rightward
            // from that shared left edge instead of re-centering wider and drifting left.
            Place(label.rectTransform, NativeRowStyle.LabelX, RowMidY, NativeRowStyle.LabelW, NativeRowStyle.RowHeight);
            return label;
        }

        // ---- selector row (bool / enum / int-choice): label + rounded value box, A cycles ----
        private static void AddSelectorRow(ControllerSettingsPanel p, RectTransform list, string label,
            string[] options, Func<int> getIdx, Action<int> setIdx, int defaultIdx)
        {
            if (options == null || options.Length == 0) options = new[] { "" };
            var row = NewRow(list, $"Sel_{label}");
            NativeRowStyle.MakeRowBackground(row);

            var nameLabel = NativeRowStyle.MakeLabel(row, "Label", label, NativeRowStyle.LabelFontSize,
                NativeRowStyle.LabelColor, TextAlignmentOptions.Left);
            Place(nameLabel.rectTransform, NativeRowStyle.LabelX, RowMidY, NativeRowStyle.LabelW, 40f);

            var box = NativeRowStyle.MakeBox(row, "Box");
            box.raycastTarget = true;
            Place(box.rectTransform, NativeRowStyle.BoxX, RowMidY, NativeRowStyle.BoxW, NativeRowStyle.BoxH);

            var valueLabel = NativeRowStyle.MakeLabel(box.rectTransform, "Value", "", NativeRowStyle.ValueFontSize,
                NativeRowStyle.ValueColor, TextAlignmentOptions.Left);
            StretchIn(valueLabel.rectTransform, 24f, 44f);

            var arrow = NativeRowStyle.MakeArrow(box.rectTransform, "Arrow");
            arrow.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            arrow.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.sizeDelta = new Vector2(NativeRowStyle.ArrowSize, NativeRowStyle.ArrowSize);
            arrow.rectTransform.anchoredPosition = new Vector2(-NativeRowStyle.ArrowInsetRight, 0f);
            // play_arrow sprite points RIGHT (►); rotate -90° clockwise so it points DOWN (▼) like native.
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);

            int Clamp(int i) => Mathf.Clamp(i, 0, options.Length - 1);
            void Render() => valueLabel.text = options[Clamp(getIdx())];
            Render();

            // Focus target: a Selectable on the box; A cycles via BooleanToggleMarker.
            var sel = box.gameObject.AddComponent<Selectable>();
            sel.transition = Selectable.Transition.None;
            sel.navigation = new Navigation { mode = Navigation.Mode.None };
            sel.targetGraphic = box;

            var toggle = box.gameObject.AddComponent<BooleanToggleMarker>();
            toggle.Cycle = () =>
            {
                int next = (Clamp(getIdx()) + 1) % options.Length;
                try { setIdx(next); } catch (Exception e) { Log.Error($"Selector '{label}' set: {e.Message}"); }
                Render();
                p.NotifyValueChanged();
            };

            p.RefreshCallbacks.Add(Render);

            var marker = row.gameObject.AddComponent<ControllerSettingsRowMarker>();
            marker.ResetToDefault = () =>
            {
                try { setIdx(Clamp(defaultIdx)); } catch (Exception e) { Log.Error($"Selector '{label}' reset: {e.Message}"); }
                Render();
                p.NotifyValueChanged();
            };
        }

        // ---- public section API (signatures unchanged; template params ignored) ----
        internal static void AddBoolRow(ControllerSettingsPanel p, RectTransform list, GameObject template, string label,
            Func<bool> get, Action<bool> set, bool @default)
        {
            AddSelectorRow(p, list, label, new[] { "Off", "On" },
                () => get() ? 1 : 0, v => set(v != 0), @default ? 1 : 0);
        }

        internal static void AddEnumRow(ControllerSettingsPanel p, RectTransform list, GameObject template, string label,
            string[] options, Func<int> get, Action<int> set, int @defaultIndex)
        {
            AddSelectorRow(p, list, label, options, get, set, @defaultIndex);
        }

        internal static void AddIntRow(ControllerSettingsPanel p, RectTransform list, GameObject template, string label,
            int[] choices, Func<int> get, Action<int> set, int @default)
        {
            var options = new string[choices.Length];
            for (int i = 0; i < choices.Length; i++) options[i] = choices[i].ToString();
            int FindIdx(int v)
            {
                int best = 0, bestDiff = int.MaxValue;
                for (int i = 0; i < choices.Length; i++)
                {
                    int d = Math.Abs(choices[i] - v);
                    if (d < bestDiff) { bestDiff = d; best = i; }
                }
                return best;
            }
            AddSelectorRow(p, list, label, options,
                () => FindIdx(get()),
                v => set(choices[Mathf.Clamp(v, 0, choices.Length - 1)]),
                FindIdx(@default));
        }

        internal static void AddEnumRow(RectTransform list, GameObject template, string label,
            string[] options, Func<int> get, Action<int> set, int @defaultIndex)
        {
            // legacy wrapper (no panel) — unused in static path; kept for source compat.
        }

        // ---- slider row: label + value + native slider, D-pad steps ----
        internal static void AddSliderIntRow(ControllerSettingsPanel p, RectTransform list, GameObject sliderTemplate,
            string label, int min, int max, int step, Func<int> get, Action<int> set, int @default)
        {
            var row = NewRow(list, $"Slider_{label}");
            NativeRowStyle.MakeRowBackground(row);

            var nameLabel = NativeRowStyle.MakeLabel(row, "Label", label, NativeRowStyle.LabelFontSize,
                NativeRowStyle.LabelColor, TextAlignmentOptions.Left);
            Place(nameLabel.rectTransform, NativeRowStyle.SLabelX, RowMidY, NativeRowStyle.SLabelW, 40f);

            var valueLabel = NativeRowStyle.MakeLabel(row, "Value", "", NativeRowStyle.LabelFontSize,
                NativeRowStyle.LabelColor, TextAlignmentOptions.Center);
            Place(valueLabel.rectTransform, NativeRowStyle.SValueX, RowMidY, NativeRowStyle.SValueW, 40f);

            var slider = NativeRowStyle.MakeSlider(row, "Slider", NativeRowStyle.SliderW, NativeRowStyle.SliderH);
            Place(slider.GetComponent<RectTransform>(), NativeRowStyle.SliderX, RowMidY, NativeRowStyle.SliderW, NativeRowStyle.SliderH);
            slider.minValue = min; slider.maxValue = max; slider.wholeNumbers = true;

            int initial = Mathf.Clamp(get(), min, max);
            slider.SetValueWithoutNotify(initial);
            valueLabel.text = initial.ToString();

            slider.onValueChanged.RemoveAllListeners();
            slider.onValueChanged.AddListener(v =>
            {
                int iv = Mathf.Clamp(Mathf.RoundToInt(v), min, max);
                try { set(iv); } catch (Exception e) { Log.Error($"Slider '{label}' set: {e.Message}"); }
                valueLabel.text = iv.ToString();
                p.NotifyValueChanged();
            });

            p.RefreshCallbacks.Add(() =>
            {
                int iv = Mathf.Clamp(get(), min, max);
                slider.SetValueWithoutNotify(iv);
                valueLabel.text = iv.ToString();
            });

            var stepMarker = slider.gameObject.AddComponent<ControllerSliderInputMarker>();
            stepMarker.Step = step;

            var marker = row.gameObject.AddComponent<ControllerSettingsRowMarker>();
            marker.ResetToDefault = () =>
            {
                int dv = Mathf.Clamp(@default, min, max);
                try { set(dv); } catch (Exception e) { Log.Error($"Slider '{label}' reset: {e.Message}"); }
                slider.SetValueWithoutNotify(dv);
                valueLabel.text = dv.ToString();
                p.NotifyValueChanged();
            };
        }
    }
}
