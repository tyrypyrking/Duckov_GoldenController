using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuckovController.UI.Settings
{
    // Deterministic native style for the Controller settings tab. The placement/colour constants
    // below were captured once from the game's option rows and are hardcoded — no runtime style
    // capture, no live-row dependency. At runtime we only resolve a few shared assets (font,
    // procedural sprite, arrow sprite, procedural material) by their stable names, once and cached.
    // Rows are built from scratch and skinned to match native using the game's own ProceduralImage
    // (rounded corners) + LeTai.TrueShadow.
    internal static class NativeRowStyle
    {
        // ---- baked constants ----
        internal const float RowHeight = 50f;
        internal const float LabelFontSize = 27.6f;
        // Native dropdown value text: grey-blue, smaller than the row name label (rect ~27 tall).
        internal const float ValueFontSize = 24f;
        internal static readonly Color ValueColor = new Color(0.38f, 0.45f, 0.50f, 1f);

        private const string FontName        = "ResourceHanRoundedCN-Medium SDF";
        private const string BoxSpriteName   = "procedural_ui_image_default_sprite";
        private const string ArrowSpriteName = "play_arrow_48dp_FFFFFF_FILL1_wght400_GRAD0_opsz48";

        internal static readonly Color LabelColor  = Color.white;
        internal static readonly Color HeaderGold  = new Color(1f, 0.84f, 0f, 1f);
        private static readonly Color BoxColor      = Hex("#DCF2FFFF");
        private static readonly Color ArrowColor    = Hex("#3E4D52FF");
        private static readonly Color ArrowShadowColor = Hex("#002B4DB1");
        private static readonly Color SliderBgColor   = Hex("#00000080");
        private static readonly Color SliderFillColor = Hex("#FFB47EFF");
        private static readonly Color SliderHandleColor = Hex("#FFF4DCFF");

        private const float BoxProcFalloff = 1f;
        private const float BoxCornerRadius = 14f;   // UniformModifier

        // Native placement (selector row): label left, rounded box right, arrow inside box.
        internal const float LabelX = 266f, LabelW = 500f;
        internal const float BoxX = 966f, BoxW = 868f, BoxH = 40f;
        internal const float ArrowInsetRight = 15f, ArrowSize = 20f;
        // Native placement (slider row).
        internal const float SLabelX = 141f, SLabelW = 250f;
        internal const float SValueX = 307f, SValueW = 50f;
        internal const float SliderX = 598f, SliderW = 500f, SliderH = 24f;

        // ---- resolved-once assets ----
        private const string ProcMaterialName = "UI/Procedural UI Image";

        private static TMP_FontAsset? _font;
        private static Sprite? _boxSprite;
        private static Sprite? _arrowSprite;
        private static Material? _procMat;
        private static bool _assetsResolved;

        internal static void EnsureAssets()
        {
            if (_assetsResolved) return;
            _font     = FindByName<TMP_FontAsset>(FontName);
            _boxSprite   = FindByName<Sprite>(BoxSpriteName);
            _arrowSprite = FindByName<Sprite>(ArrowSpriteName);
            // ProceduralImage needs its procedural shader material at runtime (editor-only Reset()
            // won't assign it, and the default UI material samples the near-blank procedural sprite
            // → invisible). The deterministic source is a LIVE native ProceduralImage instance (the
            // options menu is full of them); steal its shared material. Fall back to by-name /
            // Shader.Find only if no live instance exists.
            _procMat = ResolveProcMaterialFromLive() ?? FindByName<Material>(ProcMaterialName);
            if (_procMat == null)
            {
                var sh = Shader.Find(ProcMaterialName);
                if (sh != null) _procMat = new Material(sh) { name = "GC_ProcUIImage" };
            }
            _assetsResolved = _font != null; // require at least the font; rest is best-effort
            if (_font == null || _boxSprite == null || _procMat == null)
                Log.Warn($"NativeRowStyle: missing assets — font={(_font != null)} box={(_boxSprite != null)} "
                    + $"arrow={(_arrowSprite != null)} procMat={(_procMat != null)}");
        }

        // Read the procedural shader material off a live native ProceduralImage. Guaranteed present
        // while the options menu is open; deterministic (same shared material the game uses).
        private static Material? ResolveProcMaterialFromLive()
        {
            EnsureTypes();
            if (_procImgT == null) return null;
            Material? anyProc = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(_procImgT))
            {
                if (o is Image img && img.material != null && img.material.shader != null)
                {
                    var sn = img.material.shader.name ?? "";
                    if (sn.IndexOf("Procedural", StringComparison.OrdinalIgnoreCase) >= 0)
                        return img.material;            // exact: procedural shader
                    anyProc ??= img.material;           // fallback: whatever a live one uses
                }
            }
            return anyProc;
        }

        private static T? FindByName<T>(string name) where T : UnityEngine.Object
        {
            foreach (var o in Resources.FindObjectsOfTypeAll<T>())
                if (o != null && o.name == name) return o;
            Log.Warn($"NativeRowStyle: asset '{name}' ({typeof(T).Name}) not found.");
            return null;
        }

        private static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.white;

        // ---- reflective game types (ProceduralImage + modifiers + TrueShadow) ----
        private static Type? _procImgT, _uniformModT, _roundModT, _oneEdgeModT, _shadowT;
        private static bool _typesResolved;
        private static void EnsureTypes()
        {
            if (_typesResolved) return;
            _typesResolved = true;
            _procImgT    = FindType("UnityEngine.UI.ProceduralImage.ProceduralImage");
            _uniformModT = FindType("UnityEngine.UI.ProceduralImage.UniformModifier") ?? FindType("UniformModifier");
            _roundModT   = FindType("UnityEngine.UI.ProceduralImage.RoundModifier") ?? FindType("RoundModifier");
            _oneEdgeModT = FindType("UnityEngine.UI.ProceduralImage.OnlyOneEdgeModifier") ?? FindType("OnlyOneEdgeModifier");
            _shadowT     = FindType("LeTai.TrueShadow.TrueShadow");
            if (_procImgT == null) Log.Warn("NativeRowStyle: ProceduralImage type not found — corners will be square.");
        }

        private static Type? FindType(string full)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { var t = asm.GetType(full, false); if (t != null) return t; }
                catch { }
                // fall back to simple-name scan for the modifier types (namespace uncertain)
                if (!full.Contains('.'))
                {
                    try { foreach (var t in asm.GetTypes()) if (t.Name == full) return t; }
                    catch { }
                }
            }
            return null;
        }

        // ---- factory helpers ----

        internal static TextMeshProUGUI MakeLabel(RectTransform parent, string name, string text,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            EnsureAssets();
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            // Do NOT override fontSharedMaterial with the game's "…Atlas Material Shadow" preset —
            // it garbles glyphs when its atlas doesn't match this SDF font's atlas. The native text
            // drop-shadow is instead reproduced via a TMP underlay on a per-label instance (below).
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.text = text;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            // Native text carries a subtle drop shadow (the "…Atlas Material Shadow" font material).
            // Replicate it with a TMP UNDERLAY on THIS label's own material instance — tmp.fontMaterial
            // derives from the font's correct atlas, so glyphs stay crisp (the mismatched shared shadow
            // material garbled them). Per-label instance also plays nicely with RectMask2D clipping.
            try
            {
                var m = tmp.fontMaterial;
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.5f));
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
                m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.1f);
                m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
            }
            catch (Exception e) { Log.Debug_($"MakeLabel underlay: {e.Message}"); }
            return tmp;
        }

        // Native row background (medium-blue rounded quad spanning the whole row). Native option
        // rows carry a ProceduralImage bg (color ~0.32,0.73,1.00); the lighter value box sits on it
        // for contrast. Placed as first sibling so it renders behind the label/value box.
        internal static readonly Color RowBgColor = new Color(0.322f, 0.729f, 1f, 1f);

        internal static Graphic MakeRowBackground(RectTransform row)
        {
            EnsureAssets(); EnsureTypes();
            var go = new GameObject("RowBg", typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(row, false);
            rt.SetAsFirstSibling();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var g = AddProcImage(go, _boxSprite, RowBgColor, _uniformModT, radius: BoxCornerRadius);
            g.raycastTarget = false;
            AddShadow(go, size: 8f, angle: 90f, dist: 3f, color: Hex("#00000099"), inset: false);
            return g;
        }

        // Native value box: ProceduralImage rounded fill (radius ~15), light-blue. Renders correctly
        // now the inner clipper is a RectMask2D — the previous nested stencil Mask required stencil==3
        // (its 2nd bit written by a null-sprite/near-zero-alpha mask graphic) and clipped the fill away.
        internal static Graphic MakeBox(RectTransform parent, string name)
        {
            EnsureAssets(); EnsureTypes();
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var g = AddProcImage(go, _boxSprite, BoxColor, _uniformModT, radius: BoxCornerRadius);
            g.raycastTarget = false;
            AddShadow(go, size: 8f, angle: 90f, dist: 3f, color: Hex("#00000099"), inset: false);
            return g;
        }

        internal static Image MakeArrow(RectTransform parent, string name)
        {
            EnsureAssets();
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _arrowSprite; img.color = ArrowColor; img.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = ArrowShadowColor; sh.effectDistance = new Vector2(1f, 0.77f);
            return img;
        }

        // Add a ProceduralImage with the given sprite/color and corner modifier; returns it as Graphic.
        // Falls back to a plain Image (square corners) if the ProceduralImage type is unavailable.
        internal static Graphic AddProcImage(GameObject go, Sprite? sprite, Color color, Type? modifierType,
            float radius = 0f, string? side = null)
        {
            EnsureTypes();
            Graphic g;
            if (_procImgT != null)
            {
                var comp = go.AddComponent(_procImgT);
                var img = comp as Image;
                if (img != null)
                {
                    if (sprite != null) img.sprite = sprite;
                    if (_procMat != null) img.material = _procMat; // procedural shader — required to render
                    img.color = color; img.type = Image.Type.Simple;
                }
                SetProp(comp, "FalloffDistance", BoxProcFalloff);
                SetProp(comp, "BorderWidth", 0f);
                SetProp(comp, "pixelsPerUnitMultiplier", 1f);
                // Assign the corner modifier and its params.
                if (modifierType != null)
                {
                    try { SetProp(comp, "ModifierType", modifierType); } catch { }
                    var mod = go.GetComponent(modifierType) ?? go.AddComponent(modifierType);
                    if (radius > 0f) SetProp(mod, "Radius", radius);
                    if (side != null) SetEnumProp(mod, "Side", side);
                }
                g = (img as Graphic) ?? go.AddComponent<Image>();
            }
            else
            {
                var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
                if (sprite != null) img.sprite = sprite;
                img.color = color;
                g = img;
            }
            g.raycastTarget = false;
            return g;
        }

        private static RectTransform NewChild(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        // Full UnityEngine.UI.Slider mirroring Unity's default prefab layout, skinned native
        // (pill track, one-edge-rounded orange fill, round light handle) with TrueShadow.
        internal static Slider MakeSlider(RectTransform parent, string name, float width, float height)
        {
            EnsureAssets(); EnsureTypes();
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var slider = go.AddComponent<Slider>();

            // Background: vertically centred band.
            var bg = NewChild(rt, "Background");
            bg.anchorMin = new Vector2(0f, 0.25f); bg.anchorMax = new Vector2(1f, 0.75f);
            bg.offsetMin = Vector2.zero; bg.offsetMax = Vector2.zero;
            AddProcImage(bg.gameObject, _boxSprite, SliderBgColor, _roundModT);
            AddShadow(bg.gameObject, 5f, 90f, 3f, Hex("#000000FF"), true);

            // Fill Area / Fill.
            var fillArea = NewChild(rt, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.25f); fillArea.anchorMax = new Vector2(1f, 0.75f);
            fillArea.offsetMin = new Vector2(height * 0.5f, 0f); fillArea.offsetMax = new Vector2(-height * 0.5f, 0f);
            var fill = NewChild(fillArea, "Fill");
            fill.anchorMin = new Vector2(0f, 0f); fill.anchorMax = new Vector2(1f, 1f);
            fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            fill.sizeDelta = new Vector2(height, 0f);
            AddProcImage(fill.gameObject, _boxSprite, SliderFillColor, _oneEdgeModT, radius: 1024f, side: "Left");

            // Handle Slide Area / Handle.
            var handleArea = NewChild(rt, "Handle Slide Area");
            handleArea.anchorMin = new Vector2(0f, 0f); handleArea.anchorMax = new Vector2(1f, 1f);
            handleArea.offsetMin = new Vector2(height * 0.5f, 0f); handleArea.offsetMax = new Vector2(-height * 0.5f, 0f);
            var handle = NewChild(handleArea, "Handle");
            handle.sizeDelta = new Vector2(height, 0f);
            var handleG = AddProcImage(handle.gameObject, _boxSprite, SliderHandleColor, _roundModT);
            var hsh = handle.gameObject.AddComponent<Shadow>();
            hsh.effectColor = Hex("#CABCB0FF"); hsh.effectDistance = new Vector2(2f, 0f);

            slider.fillRect = fill; slider.handleRect = handle;
            slider.targetGraphic = handleG;
            slider.direction = Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        internal static void AddShadow(GameObject go, float size, float angle, float dist, Color color, bool inset)
        {
            EnsureTypes();
            if (_shadowT == null) return;
            try
            {
                var sh = go.GetComponent(_shadowT) ?? go.AddComponent(_shadowT);
                SetProp(sh, "Size", size);
                SetProp(sh, "Spread", 0f);
                SetProp(sh, "OffsetAngle", angle);
                SetProp(sh, "OffsetDistance", dist);
                SetProp(sh, "Color", color);
                SetProp(sh, "Inset", inset);
                // Native TrueShadow spawns a separate shadow-renderer sibling and does NOT hide the
                // fill (its Cutout only trims the shadow to the caster silhouette). The earlier
                // invisibility was the nested stencil mask, not this — now fixed via RectMask2D.
            }
            catch (Exception e) { Log.Debug_($"AddShadow: {e.Message}"); }
        }

        private static void SetProp(object? o, string name, object value)
        {
            if (o == null) return;
            var t = o.GetType();
            var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            if (p != null && p.CanWrite) { try { p.SetValue(o, value); return; } catch { } }
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null) { try { f.SetValue(o, value); } catch { } }
        }

        private static void SetEnumProp(object? o, string name, string enumValue)
        {
            if (o == null) return;
            var t = o.GetType();
            var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            var et = p?.PropertyType ?? t.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.FieldType;
            if (et == null || !et.IsEnum) return;
            try { SetProp(o, name, Enum.Parse(et, enumValue)); } catch { }
        }
    }
}
