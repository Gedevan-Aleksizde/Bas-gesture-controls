using System;
using System.Collections.Generic;
using System.Linq;
using ThunderRoad;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PointerEventData = UnityEngine.EventSystems.PointerEventData;
using PointerInputModule = ThunderRoad.PointerInputModule;

namespace ImmersiveGestures
{
    internal static class SpellText
    {
        internal static string Get(string id)
        {
            var manager = LocalizationManager.Instance;
            return manager != null ? manager.GetLocalizedString("ImmersiveGesturesUI", id, true) ?? id : id;
        }
    }

    internal static class SpellUI
    {
        private static TMP_FontAsset panelFont;

        internal static void SelectFont()
        {
            var localization = LocalizationManager.Instance;
            panelFont = TMP_Settings.defaultFontAsset;
            if (localization && !localization.isLatinLanguage)
            {
                if (localization.NonLatinFont) panelFont = localization.NonLatinFont;
                return;
            }
            var menu = UIPlayerMenu.instance;
            if (!menu) return;
            // Live labels may already use a replacement font and a temporary material.
            foreach (var button in menu.GetComponentsInChildren<UICustomisableButton>(true))
            {
                var font = button.defaultFontAsset;
                if (!font || font == button.outlineFontAsset || font == menu.outlineFontAsset) continue;
                var material = font.material;
                if (!material ||
                    !font.atlasTexture || material.mainTexture != font.atlasTexture ||
                    !font.HasCharacter('A') || !font.HasCharacter('a') ||
                    (material.HasProperty("_OutlineWidth") && material.GetFloat("_OutlineWidth") > 0f) ||
                    (material.HasProperty("_FaceColor") && material.GetColor("_FaceColor").a < .99f) ||
                    material.IsKeywordEnabled("UNDERLAY_ON") || material.IsKeywordEnabled("UNDERLAY_INNER")) continue;
                panelFont = font;
                break;
            }
        }

        internal static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }
        internal static TextMeshProUGUI Text(Transform parent, string text, Vector2 position, Vector2 size, float fontSize = 24)
        {
            var label = Rect("Label", parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            if (panelFont) label.font = panelFont;
            label.overrideColorTags = true;
            label.text = text; label.fontSize = fontSize; label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true; label.fontSizeMin = Mathf.Max(12, fontSize * .6f); label.fontSizeMax = fontSize;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = new Color(.035f, .065f, .09f); label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }
        internal static Button Button(Transform parent, string label, Vector2 position, Vector2 size, Action pressed)
        {
            var rect = Rect("Button", parent, position, size);
            var image = rect.gameObject.AddComponent<Image>(); image.color = Color.white;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.highlightedColor = new Color(.5f, .9f, 1);
            colors.pressedColor = new Color(.58f, .81f, .92f); button.colors = colors;
            Text(rect, label, Vector2.zero, size - new Vector2(12, 6));
            button.onClick.AddListener(() => pressed());
            return button;
        }
        internal static GestureIconGraphic Icon(Transform parent, Vector2 position, Vector2 size)
        {
            var icon = Rect("Gesture icon", parent, position, size).gameObject.AddComponent<GestureIconGraphic>();
            icon.raycastTarget = false; return icon;
        }
    }

    // These handlers also record nodes crossed while holding a ray-pointer click.
    internal sealed class PatternNode : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
    {
        internal Action Visit;
        public void OnPointerEnter(PointerEventData data) { if (data.pointerPress != null) Visit?.Invoke(); }
        public void OnPointerDown(PointerEventData data) => Visit?.Invoke();
    }

    internal sealed class SpellGesturePanel : IDisposable
    {
        internal Transform TouchRoot => root ? root.transform : null;
        private readonly GestureRuntime runtime;
        private readonly FixedGridTrace[] traces = { new FixedGridTrace(), new FixedGridTrace() };
        private readonly float[,] tkPracticeTime=new float[2,4];
        private readonly HashSet<string> practiceMatches=new HashSet<string>();
        private readonly HashSet<string> tkNextMatches=new HashSet<string>();
        private readonly SwipeTrail[] practiceTrails = new SwipeTrail[2];
        private readonly HandSignGesture[] signs = { new HandSignGesture(), new HandSignGesture() };
        private GameObject root, grid;
        private readonly PanelGrab grab = new PanelGrab();
        private CanvasGroup panelInput;
        private Image upperBar, lowerBar;
        private TextMeshProUGUI status, selectedName;
        private Button confirm, save, reset, clear;
        private bool checking;
        private ScrollRect scroll;
        private SpellBindings preview;
        private SpellBindings DisplayBindings => preview ?? (preview = runtime.Bindings.Preview(null));
        private string trackingWarning;
        private GestureIconGraphic handDiagram;
        private const float PatternColumn = 125, SignColumn = 200;
        private Button leftPalm, rightPalm;
        private Vector2 palmOrigin;
        private Button patternTab, signTab;
        private readonly List<Button> rows = new List<Button>();
        private readonly List<GestureIconGraphic> rowPatterns = new List<GestureIconGraphic>();
        private readonly List<GestureIconGraphic> rowSigns = new List<GestureIconGraphic>();
        private readonly List<Button> fingerButtons = new List<Button>();
        private readonly List<Button> nodes = new List<Button>();
        private readonly List<Image> links = new List<Image>();
        private readonly List<RectTransform[]> arrowheads = new List<RectTransform[]>();
        private List<AvailableSpell> available = new List<AvailableSpell>();
        private SpellBinding draft;
        private int selected;
        private bool signMode, telekinesis;
        private bool waitingForOpeningInput;
        private float openedAt;
        private Player owner;
        internal bool IsOpen => root && root.activeSelf;
        internal SpellGesturePanel(GestureRuntime runtime) { this.runtime = runtime; }

        internal void Open(bool tk)
        {
            if (root)
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            }
            grab.Reset();
            signMode = telekinesis = tk; selected = 0; owner = Player.local;
            checking = false;
            preview = null; scroll = null;
            SpellUI.SelectFont();
            trackingWarning = SpellText.Get("HandSign") + " · " + SpellText.Get("Disabled") + " (Valve Index / Steam Frame)";
            available = tk ? SpellBindings.TelekinesisIds.Select((id, i) => new AvailableSpell
            { Id = id, Name = SpellText.Get(new[] { "TKGrab", "TKSpin", "TKPull", "TKRepel" }[i]) }).ToList() : runtime.AvailableSpells();
            rows.Clear(); nodes.Clear(); links.Clear(); arrowheads.Clear(); rowPatterns.Clear(); rowSigns.Clear(); fingerButtons.Clear();
            var rect = SpellUI.Rect("Spell gesture configuration", runtime.transform, Vector2.zero, new Vector2(1100, 760));
            root = rect.gameObject; root.layer = LayerMask.NameToLayer("UI");
            Pointer pointer = Pointer.GetActive();
            if (pointer && (pointer.layerMask.value & (1 << root.layer)) == 0)
                for (int layer = 0; layer < 32; layer++) if ((pointer.layerMask.value & (1 << layer)) != 0) { root.layer = layer; break; }
            root.tag = "PointerActive";
            var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.sortingOrder = 200;
            root.AddComponent<GraphicRaycaster>();
            panelInput = root.AddComponent<CanvasGroup>();
            var background = root.AddComponent<Image>(); background.color = new Color(.86f, .90f, .92f, 1);
            var collider = root.AddComponent<BoxCollider>(); collider.size = new Vector3(1100, 760, 10);
            collider.center = new Vector3(0, 0, 20); // Behind graphics, so the UGUI button wins the event raycast.
            collider.isTrigger = Physics.queriesHitTriggers;
            Transform head = Player.local && Player.local.head ? Player.local.head.transform : Camera.main ? Camera.main.transform : null;
            Vector3 forward = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            root.transform.SetPositionAndRotation((head ? head.position : Vector3.zero) + forward * .55f + Vector3.down * .20f, Quaternion.LookRotation(forward));
            root.transform.localScale = Vector3.one * .0007f;
            upperBar = CreateGrabBar(rect, PanelGrab.BarY);
            lowerBar = CreateGrabBar(rect, -PanelGrab.BarY);
            PointerInputModule.SetupCanvasWithUICamera(canvas);
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            SpellUI.Text(rect, SpellText.Get(tk ? "Telekinesis" : "Category"), new Vector2(-285, 335), new Vector2(480, 55), 30);
            waitingForOpeningInput = true;
            SpellUI.Button(rect, "×", new Vector2(495, 335), new Vector2(65, 55), Close);
            float rowHeight = tk ? 78 : 74;
            float viewportHeight = VisibleRows(available.Count, tk) * rowHeight;
            float listTop = tk ? 269 : 221;
            var viewport = SpellUI.Rect("Spell list", rect, new Vector2(-285, listTop - viewportHeight / 2), new Vector2(480, viewportHeight));
            if (available.Count == 0) viewport.gameObject.SetActive(false);
            if (!tk && available.Count > 0)
            {
                palmOrigin = new Vector2(viewport.anchoredPosition.x, listTop + 28);
                leftPalm = CreatePalm(rect, Side.Left);
                rightPalm = CreatePalm(rect, Side.Right);
            }
            var listBackground = viewport.gameObject.AddComponent<Image>();
            listBackground.color = new Color(.06f, .10f, .13f, 1);
            viewport.gameObject.AddComponent<RectMask2D>();
            float contentHeight = Mathf.Max(viewportHeight, available.Count * rowHeight);
            var content = SpellUI.Rect("Spell rows", viewport, Vector2.zero, new Vector2(480, contentHeight));
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1);
            content.pivot = new Vector2(.5f, 1);
            if (contentHeight > viewportHeight)
            {
                scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.content = content;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 36;
            }
            for (int i = 0; i < available.Count; i++)
            {
                int slot = i;
                var row = SpellUI.Button(content, "", new Vector2(0, contentHeight * .5f - (i + .5f) * rowHeight), new Vector2(480, tk ? 72 : 70), () => Select(slot));
                rows.Add(row);
                var label = row.GetComponentInChildren<TextMeshProUGUI>();
                label.rectTransform.anchoredPosition = new Vector2(tk ? -35 : -70, 0);
                label.rectTransform.sizeDelta = new Vector2(tk ? 360 : 300, 60); label.alignment = TextAlignmentOptions.MidlineLeft;
                rowPatterns.Add(SpellUI.Icon(row.transform, new Vector2(PatternColumn, 0), new Vector2(64, 64)));
                rowSigns.Add(SpellUI.Icon(row.transform, new Vector2(SignColumn, 0), new Vector2(64, 64)));
            }
            selectedName = SpellUI.Text(rect, "", new Vector2(285, 265), new Vector2(460, 48), 27);
            patternTab = !tk ? SpellUI.Button(rect, SpellText.Get("Pattern"), new Vector2(165, 210), new Vector2(210, 48), () => SetMode(false)) : null;
            signTab = SpellUI.Button(rect, SpellText.Get("HandSign"), new Vector2(395, 210), new Vector2(210, 48), () => SetMode(true));
            if (patternTab) DecorateModeButton(patternTab).Pattern(SpellBindings.DefaultExamplePattern);
            DecorateModeButton(signTab).Hand(SpellBindings.DefaultExampleSign);
            grid = SpellUI.Rect("Input grid", rect, new Vector2(285, -20), new Vector2(330, 330)).gameObject;
            handDiagram = SpellUI.Icon(grid.transform, Vector2.zero, new Vector2(330, 330));
            for (int i = 0; i < 8; i++)
            {
                var link = SpellUI.Rect("Pattern segment", grid.transform, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
                link.color = new Color(.03f, .32f, .45f); link.raycastTarget = false; links.Add(link);
                var wings = new RectTransform[2];
                for (int wing = 0; wing < 2; wing++)
                {
                    wings[wing] = SpellUI.Rect("Direction arrowhead", link.transform, Vector2.zero, new Vector2(12, 3));
                    var image = wings[wing].gameObject.AddComponent<Image>(); image.color = link.color; image.raycastTarget = false;
                    wings[wing].localRotation = Quaternion.Euler(0, 0, wing == 0 ? -35 : 35);
                }
                arrowheads.Add(wings);
            }
            for (int n = 1; n <= 9; n++)
            {
                int number = n; V3 p = FixedGridTrace.Node(n);
                Button button = SpellUI.Button(grid.transform, n.ToString(), new Vector2(p.X, p.Y) * 1000, new Vector2(85, 85), () => Visit(number));
                button.gameObject.AddComponent<PatternNode>().Visit = () => { if (!signMode) Visit(number); };
                nodes.Add(button);
            }
            // The first shaft's left edge is its tail, including rotation and return-path offset.
            var startMarker = SpellUI.Icon(links[0].transform, Vector2.zero, new Vector2(18, 18));
            startMarker.rectTransform.anchorMin = startMarker.rectTransform.anchorMax = new Vector2(0, .5f);
            startMarker.rectTransform.anchoredPosition = Vector2.zero;
            startMarker.StartMarker();
            for (int n = 1; n <= 5; n++)
            {
                int number = n; V3 p = GestureIconGeometry.FingerCenter(n), size = GestureIconGeometry.FingerSize(n);
                var button = SpellUI.Button(grid.transform, "", new Vector2(p.X, p.Y) * 330, new Vector2(size.X, size.Y) * 330, () => Visit(number));
                button.gameObject.name = "Toggle finger " + n;
                button.GetComponent<Image>().color = Color.white;
                var colors = button.colors; colors.normalColor = colors.disabledColor = new Color(1, 1, 1, 0);
                colors.highlightedColor = new Color(.3f, .9f, 1, .18f); colors.pressedColor = new Color(.3f, .9f, 1, .35f); button.colors = colors;
                fingerButtons.Add(button);
            }
            clear = SpellUI.Button(rect, SpellText.Get("Clear"), new Vector2(155, -205), new Vector2(170, 48), Clear);
            confirm = SpellUI.Button(rect, SpellText.Get("Practice"), new Vector2(365, -205), new Vector2(240, 48), ToggleCheck);
            save = SpellUI.Button(rect, SpellText.Get("Save"), new Vector2(155, -265), new Vector2(170, 48), Save);
            reset = SpellUI.Button(rect, SpellText.Get("Defaults"), new Vector2(365, -265), new Vector2(240, 48), () =>
            { if (!checking && draft != null) { ResetRecognition(); draft = SpellBindings.Default(draft.SpellId); RefreshDraft(); ShowHint(); } });
            if (tk || available.Count == 0) leftPalm = rightPalm = null;
            status = SpellUI.Text(rect, "", new Vector2(80, -340), new Vector2(850, 65), 21);
            status.enableAutoSizing = true; status.fontSizeMin = 12; status.fontSizeMax = 21;
            draft = available.Count == 0 ? null : runtime.Bindings.Get(available[0].Id).Copy();
            RefreshMode();
            openedAt = Time.unscaledTime;
        }

        private static bool OpeningInputCleared(float elapsed, bool touching)
            => elapsed >= .2f && !touching;

        private void RefreshMode()
        {
            bool editable = !checking && draft != null;
            confirm.GetComponentInChildren<TextMeshProUGUI>().text = SpellText.Get(checking ? "Setup" : "Practice");
            foreach (var node in nodes) node.interactable = editable;
            foreach (var finger in fingerButtons) finger.interactable = editable;
            if (patternTab) patternTab.interactable = draft != null;
            signTab.interactable = draft != null;
            if (leftPalm) leftPalm.interactable = editable;
            if (rightPalm) rightPalm.interactable = editable;
            SetEditable(clear, editable);
            SetEditable(save, editable);
            SetEditable(reset, editable);
            SetMode(signMode);
            RefreshRows();
        }

        private static bool MatchesSaved(SpellBinding edit, SpellBinding saved)
            => edit != null && saved != null && edit.SpellId == saved.SpellId
                && edit.Pattern == saved.Pattern && edit.Sign == saved.Sign && edit.ExtendedSign == saved.ExtendedSign;

        private bool CanCheck => draft != null && MatchesSaved(draft, runtime.Bindings.Get(draft.SpellId));

        private void ToggleCheck()
        {
            if (!IsOpen || waitingForOpeningInput || grab.Owner >= 0 || (!checking && !CanCheck)) return;
            checking = !checking;
            RefreshMode();
        }

        private void Select(int index)
        {
            if (index < 0 || index >= available.Count) { draft = null; return; }
            selected = index; draft = runtime.Bindings.Get(available[index].Id).Copy();
            if (!checking) ResetRecognition();
            RefreshDraft(); RefreshRows();
            if (!checking) ShowHint();
        }
        private void SetMode(bool sign)
        {
            signMode = telekinesis || sign; ResetRecognition(); RefreshDraft();
            RefreshHandTabs();
            if (patternTab) patternTab.GetComponent<Image>().color = !signMode ? new Color(.47f, .88f, .76f) : Color.white;
            signTab.GetComponent<Image>().color = signMode ? new Color(.47f, .88f, .76f) : Color.white;
            ShowHint();
        }
        private void Visit(int number)
        {
            if (checking || draft == null) return;
            if (signMode)
            {
                if (number > 5) return;
                int bit=1<<(number-1);
                if(telekinesis) {
                    draft.FingerRulesConfigured=true;
                    if((Math.Max(0,draft.Sign)&bit)!=0){draft.Sign&=~bit;draft.ExtendedSign|=bit;}
                    else if((draft.ExtendedSign&bit)!=0)draft.ExtendedSign&=~bit;
                    else draft.Sign=Math.Max(0,draft.Sign)|bit;
                } else draft.Sign = Math.Max(0, draft.Sign) ^ bit;
            }
            else
            {
                if (draft.Pattern.Length < 9 && !draft.Pattern.EndsWith(number.ToString(), StringComparison.Ordinal)) draft.Pattern += number.ToString();
            }
            ResetRecognition(); RefreshDraft();
            ShowHint();
        }
        private void Clear()
        {
            if (checking || draft == null) return;
            if (signMode) { draft.Sign = -1; draft.ExtendedSign=0; } else draft.Pattern = "";
            ResetRecognition(); RefreshDraft(); ShowHint();
        }
        private void RefreshRows()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                int index = i;
                var spell = available[index]; var binding = runtime.Bindings.Get(spell.Id);
                rows[i].GetComponentInChildren<TextMeshProUGUI>().text = spell.Name;
                rows[i].GetComponent<Image>().color = practiceMatches.Contains(spell.Id) ? new Color(.58f,.91f,.65f) : index == selected ? new Color(.48f, .84f, .94f) : Color.white;
                rowPatterns[i].gameObject.SetActive(!telekinesis); rowPatterns[i].Pattern(binding.Pattern);
                if(telekinesis)rowSigns[i].HandRules(binding.Sign,binding.ExtendedSign);else rowSigns[i].Hand(binding.Sign);
            }
        }
        private void RefreshDraft()
        {
            SetEditable(confirm, checking || CanCheck);
            if (draft == null)
            {
                handDiagram.gameObject.SetActive(false);
                foreach (var button in fingerButtons.Concat(nodes)) button.gameObject.SetActive(false);
                PaintPattern(""); return;
            }
            selectedName.text = available[selected].Name;
            handDiagram.gameObject.SetActive(signMode);
            if(telekinesis)handDiagram.HandRules(draft.Sign,draft.ExtendedSign);else handDiagram.Hand(draft.Sign);
            foreach (var button in fingerButtons) { button.gameObject.SetActive(signMode); }
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].gameObject.SetActive(!signMode);
                var rect = (RectTransform)nodes[i].transform;
                V3 p = FixedGridTrace.Node(i + 1);
                rect.anchoredPosition = new Vector2(p.X, p.Y) * 1000;
                rect.sizeDelta = new Vector2(64, 64);
            }
            PaintPattern(draft.Pattern);
        }
        private void PaintPattern(string pattern)
        {
            if (!signMode)
                for (int i = 0; i < nodes.Count; i++) nodes[i].GetComponent<Image>().color = pattern.Contains((i + 1).ToString())
                    ? new Color(.47f, .88f, .76f) : Color.white;
            for (int i = 0; i < links.Count; i++)
            {
                links[i].gameObject.SetActive(!signMode && i + 1 < pattern.Length);
                if (signMode || i + 1 >= pattern.Length) continue;
                V3 a = FixedGridTrace.Node(pattern[i] - '0'), b = FixedGridTrace.Node(pattern[i + 1] - '0');
                Vector2 from = new Vector2(a.X, a.Y) * 1000, to = new Vector2(b.X, b.Y) * 1000;
                Vector2 direction = (to - from).normalized;
                // Keep the tip outside the square buttons so it cannot be
                // hidden underneath the destination node or its number.
                float trim = 36 / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                from += direction * (i == 0 ? trim + 10 : trim); to -= direction * trim;
                Vector2 offset = Vector2.zero;
                string reverse = new string(new[] { pattern[i + 1], pattern[i] });
                if (pattern.IndexOf(reverse, StringComparison.Ordinal) >= 0)
                    offset = new Vector2(-direction.y, direction.x) * 6;
                var rect = (RectTransform)links[i].transform;
                float length = (to - from).magnitude;
                rect.anchoredPosition = (from + to) * .5f + offset; rect.sizeDelta = new Vector2(length, 3);
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                for (int wing = 0; wing < 2; wing++)
                    arrowheads[i][wing].anchoredPosition = new Vector2(length * .5f - Mathf.Cos(35 * Mathf.Deg2Rad) * 6,
                        (wing == 0 ? 1 : -1) * Mathf.Sin(35 * Mathf.Deg2Rad) * 6);
            }
        }
        private bool CurrentMethodApplied => signMode ? GestureScript.UseSigns && (GestureScript.LeftWheel == 4 || GestureScript.RightWheel == 4)
            : GestureScript.UsePatterns && (GestureScript.LeftWheel == 3 || GestureScript.RightWheel == 3);
        private void Save()
        {
            if (checking || draft == null) return;
            if (draft.Pattern.Length > 0 && GestureShape.Template(draft.Pattern).Length == 0)
            { ShowStatus(SpellText.Get("NoMatch")); return; }
            var old = runtime.Bindings.Get(draft.SpellId).Copy();
            if (telekinesis)
            {
                // Restoring finger defaults must not change the existing controller settings.
                draft.BlockNormalInput = old.BlockNormalInput;
                draft.NormalInputConfigured = old.NormalInputConfigured;
                draft.FingerRulesConfigured = true;
            }
            if (!runtime.Bindings.Assign(draft, available.Select(s => s.Id))) { ShowStatus(SpellText.Get(telekinesis ? "SaveFailed" : "Conflict")); return; }
            try
            {
                runtime.Bindings.Save(runtime.BindingsPath);
                if (telekinesis) runtime.ApplyTelekinesisBindings();
                ShowStatus(SpellText.Get(!telekinesis && !CurrentMethodApplied ? "ApplyNeeded" : "Saved"));
                SetEditable(confirm, CanCheck);
                RefreshRows();
            }
            catch (Exception error)
            {
                var binding = runtime.Bindings.Get(old.SpellId); binding.Pattern = old.Pattern; binding.Sign = old.Sign;
                binding.ExtendedSign=old.ExtendedSign;binding.FingerRulesConfigured=old.FingerRulesConfigured;
                binding.BlockNormalInput = old.BlockNormalInput; binding.NormalInputConfigured = old.NormalInputConfigured;
                ShowStatus(SpellText.Get("SaveFailed")); Debug.LogError("[ImmersiveGestures] Could not save spell bindings: " + error);
                return;
            }
        }
        private void ShowStatus(string message)
        {
            if (status) status.text = message;
        }
        private static int VisibleRows(int count, bool tk) => Math.Min(count, tk ? 5 : 7);
        private static void SetEditable(Button button, bool editable)
        {
            var colors = button.colors;
            colors.disabledColor = new Color(.58f, .58f, .58f, 1);
            button.colors = colors;
            button.interactable = editable;
            button.GetComponentInChildren<TextMeshProUGUI>().color = editable
                ? new Color(.035f, .065f, .09f) : new Color(.21f, .21f, .21f);
        }
        private static string HintKey(bool signMode, bool emptyPattern)
            => emptyPattern && !signMode ? "TapDots" : null;
        private void ShowHint()
        {
            if (draft == null) { ShowStatus(SpellText.Get("NoSpells")); return; }
            if (checking) { ShowStatus(SpellText.Get("CheckHint").Replace("{0}", SpellText.Get("Setup"))); return; }
            string key = HintKey(signMode, string.IsNullOrEmpty(draft.Pattern));
            ShowStatus(key == null ? "" : SpellText.Get(key));
        }
        private void ResetRecognition()
        {
            preview = null;
            bool highlighted = practiceMatches.Count > 0;
            Array.Clear(tkPracticeTime,0,tkPracticeTime.Length);practiceMatches.Clear();tkNextMatches.Clear();
            if (highlighted && IsOpen) RefreshRows();
            tkPracticeRules=null;
            foreach (var trace in traces) trace.Reset(); foreach (var sign in signs) sign.Reset();
            foreach (var trail in practiceTrails) trail?.Hide();
        }
        private bool PracticeInputAllowed => GestureScript.DirectInputAllowed(signMode ? 4 : 3,
            PlayerControl.SupportsFingerTracking(), PlayerControl.DisableFingerTracking);

        private SpellBinding[] tkPracticeRules;
        private void TickTelekinesisPractice()
        {
            if(tkPracticeRules==null)tkPracticeRules=available.Select(a=>DisplayBindings.Get(a.Id)).ToArray();
            tkNextMatches.Clear();float dt=Time.unscaledDeltaTime;
            for(int h=0;h<2;h++) {
                var hand=GestureRuntime.Sample(h==0?Side.Left:Side.Right);
                bool valid=dt>0&&dt<=.2f&&HandSignGesture.CanRecognize(hand,PlayerControl.SupportsFingerTracking()&&!PlayerControl.DisableFingerTracking);
                for(int action=0;action<available.Count;action++) {
                    var rule=tkPracticeRules[action];
                    tkPracticeTime[h,action]=valid&&TelekinesisFingerGesture.Matches(hand,rule)?tkPracticeTime[h,action]+dt:0;
                    if(tkPracticeTime[h,action]>=.5f)tkNextMatches.Add(rule.SpellId);
                }
            }
            if(practiceMatches.SetEquals(tkNextMatches))return;
            practiceMatches.Clear();foreach(var id in tkNextMatches)practiceMatches.Add(id);
            RefreshRows();
            string text=string.Join(" / ",available.Where(a=>practiceMatches.Contains(a.Id)).Select(a=>a.Name).ToArray());
            ShowStatus(text.Length==0?SpellText.Get("NoMatch"):text);
        }
        private static readonly Color BarColor = new Color(.03f, .32f, .45f);
        private static Image CreateGrabBar(RectTransform parent, float y)
        {
            var bar = SpellUI.Rect("Grip", parent, new Vector2(0, y), new Vector2(PanelGrab.BarWidth, 42));
            var image = bar.gameObject.AddComponent<Image>();
            image.color = BarColor;
            image.raycastTarget = false;
            for (int i = -1; i <= 1; i++)
            {
                var stripe = SpellUI.Rect("Grip line", bar, new Vector2(0, i * 8), new Vector2(90, 3)).gameObject.AddComponent<Image>();
                stripe.raycastTarget = false;
            }
            return image;
        }

        private void SetMoving(bool moving)
        {
            if (moving)
            {
                MenubookTouch.Release();
                if (scroll) scroll.StopMovement();
                ResetRecognition();
            }
            else grab.Reset();
            panelInput.blocksRaycasts = !moving;
            upperBar.color = grab.Bar == 1 ? new Color(.47f, .88f, .76f) : BarColor;
            lowerBar.color = grab.Bar == -1 ? new Color(.47f, .88f, .76f) : BarColor;
        }

        private static V3 Point(Vector3 p) => new V3(p.x, p.y, p.z);
        private bool MovePanel()
        {
            bool moving = grab.Owner >= 0;
            if (!GestureRuntime.CanRun || !PlayerControl.vrEnabled)
            {
                if (moving) SetMoving(false);
                else grab.Reset();
                return false;
            }
            for (int i = 0; i < 2; i++)
            {
                Side side = i == 0 ? Side.Left : Side.Right;
                var control = PlayerControl.GetHand(side);
                bool grip = control != null && control.gripPressed;
                bool pressed = grab.Pressed(i, grip);
                if (moving ? grab.Owner != i : !pressed) continue;
                var tracked = owner.GetHand(side);
                var hand = tracked ? tracked.ragdollHand : null;
                if (!grip || !hand || tracked.grip == null || hand.grabbedHandle || hand.climb.isGripping ||
                    hand.caster?.telekinesis?.catchedHandle != null)
                {
                    if (moving) { SetMoving(false); return true; }
                    continue;
                }
                Vector3 point = tracked.grip.transform.position;
                if (!moving)
                {
                    if (hand.nearestInteractable != null) continue;
                    grab.Begin(i, Point(root.transform.InverseTransformPoint(point)), Point(point), Point(root.transform.position));
                    if (grab.Owner < 0) continue;
                    SetMoving(true);
                }
                else if (grab.Move(i, Point(point)))
                {
                    var p = grab.Position;
                    root.transform.position = new Vector3(p.X, p.Y, p.Z);
                }
                else SetMoving(false);
                return true;
            }
            return false;
        }

        internal void Tick()
        {
            if (!IsOpen) return;
            if (owner != Player.local) { Close(); return; }
            if (MovePanel()) return;
            if (waitingForOpeningInput && OpeningInputCleared(Time.unscaledTime - openedAt, MenubookTouch.HasContact))
            {
                waitingForOpeningInput = false;
            }
            if (waitingForOpeningInput || draft == null) return;
            if (!checking) return;
            if (!GestureRuntime.CanRun) { ResetRecognition(); return; }
            if (!PracticeInputAllowed)
            {
                if (status.text != trackingWarning) { ResetRecognition(); ShowStatus(trackingWarning); }
                return;
            }
            if (status.text == trackingWarning) ShowStatus(SpellText.Get(signMode ? "MakeSign" : "TraceDots"));
            if (telekinesis) { TickTelekinesisPractice(); return; }
            for (int i = 0; i < 2; i++)
            {
                Side side = i == 0 ? Side.Left : Side.Right;
                if (signMode)
                {
                    int mask = signs[i].Step(GestureRuntime.Sample(side), PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking, Time.unscaledDeltaTime);
                    if (mask >= 0) ShowMatch(null, mask);
                }
                else
                {
                    var hand = Player.local.GetHand(side)?.ragdollHand;
                    HandSample sample = GestureRuntime.Sample(side, true);
                    Vector3 p = hand && hand.fingerIndex.tip ? grid.transform.InverseTransformPoint(hand.fingerIndex.tip.position) * .001f : Vector3.one * 10;
                    // Project onto the visible grid. Depth is in world metres, XY follows the scaled panel.
                    float depth = p.z * grid.transform.lossyScale.z * 1000f;
                    bool inside = InTestVolume(p.x, p.y, depth);
                    bool drawing = inside && GestureRuntime.PatternPointing(sample, side);
                    if (traces[i].Active && !traces[i].GuideReady)
                    {
                        traces[i].Reset();
                        practiceTrails[i]?.Hide();
                        continue;
                    }
                    string stroke = traces[i].Step(new V3(p.x, p.y, 0), drawing, Time.unscaledDeltaTime);
                    if (traces[i].Accepting)
                    {
                        if (practiceTrails[i] == null) practiceTrails[i] = new SwipeTrail(runtime.transform, "Practice gesture line", true);
                        // Trace coordinates are panel-local metres; its transform
                        // uses millimetres, so convert through the grid explicitly.
                        practiceTrails[i].Show(traces[i].Points, grid.transform, Mathf.Max(.1f, Player.local.transform.lossyScale.x), 1000);
                    }
                    else practiceTrails[i]?.Hide();
                    if (stroke == null) continue;
                    if (stroke.Length < 2) continue;
                    string id = DisplayBindings.Match(stroke, -1, available.Select(s => s.Id));
                    ShowRecognition(id);
                }
            }
        }
        private static bool InTestVolume(float x, float y, float z)
            => Math.Abs(x) <= .16f && Math.Abs(y) <= .16f && z >= -.18f && z <= .05f;

        private static GestureIconGraphic DecorateModeButton(Button button)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.rectTransform.anchoredPosition = new Vector2(-25, 0); label.rectTransform.sizeDelta = new Vector2(160, 39);
            return SpellUI.Icon(button.transform, new Vector2(85, 0), new Vector2(36, 36));
        }
        private Button CreatePalm(RectTransform parent, Side side)
        {
            var rect = SpellUI.Rect("Spell method " + side, parent, palmOrigin, new Vector2(34, 52));
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            SpellUI.Icon(rect, Vector2.zero, new Vector2(34, 34)).Hand(0, side == Side.Left);
            button.onClick.AddListener(() =>
            {
                if (parent && parent.gameObject == root) ToggleHand(side);
            });
            return button;
        }
        private void RefreshHandTabs()
        {
            if (!leftPalm || !rightPalm) return;
            int left = GestureScript.DirectEnabled(GestureScript.LeftWheel) ? GestureScript.LeftWheel : 0;
            int right = GestureScript.DirectEnabled(GestureScript.RightWheel) ? GestureScript.RightWheel : 0;
            PlacePalm(leftPalm, left, true);
            PlacePalm(rightPalm, right, false);
        }
        private static float PalmX(int mode, bool left, bool editingSign)
        {
            float column = mode == 4 || (mode == 0 && editingSign) ? SignColumn : PatternColumn;
            return column + (left ? -18 : 18);
        }
        private void PlacePalm(Button button, int mode, bool left)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = palmOrigin + new Vector2(PalmX(mode, left, signMode), 0);
            button.image.color = mode == 0 ? new Color(.68f, .68f, .68f) : new Color(.47f, .88f, .76f);
        }
        private static int NextMethod(int current, bool editingSign, bool patterns, bool signs)
        {
            if (current == 3 && patterns) return signs ? 4 : 0;
            if (current == 4 && signs) return patterns ? 3 : 0;
            if (editingSign && signs) return 4;
            return patterns ? 3 : signs ? 4 : 0;
        }
        private void ToggleHand(Side side)
        {
            if (!IsOpen || checking || telekinesis || waitingForOpeningInput || grab.Owner >= 0) return;
            bool left = side == Side.Left;
            int mode = NextMethod(left ? GestureScript.LeftWheel : GestureScript.RightWheel,
                signMode, GestureScript.UsePatterns, GestureScript.UseSigns);
            if (mode == 0) { ShowStatus(SpellText.Get("Disabled")); return; }
            if (GameManager.options == null || !ModManager.TryGetModData(typeof(GestureScript).Assembly, out ModManager.ModData mod))
            { ShowStatus(SpellText.Get("SaveFailed")); return; }
            GameManager.options.SetModOption(mod.folderName, left ? "Left spell selection" : "Right spell selection",
                GestureScript.SelectionIndex(mode), true);
            if (left) GestureScript.LeftWheel = mode;
            else GestureScript.RightWheel = mode;
            RefreshHandTabs();
            ShowStatus(mode == 4 && (!PlayerControl.SupportsFingerTracking() || PlayerControl.DisableFingerTracking)
                ? trackingWarning : SpellText.Get(mode == 4 ? "HandSign" : "Pattern"));
        }
        private void ShowMatch(string pattern, int sign)
        {
            string id = DisplayBindings.Match(pattern, sign, available.Select(s => s.Id));
            ShowRecognition(id);
        }
        private void ShowRecognition(string id)
        {
            practiceMatches.Clear();
            if (id != null) practiceMatches.Add(id);
            RefreshRows();
            ShowStatus(id == null ? SpellText.Get("NoMatch") : SpellText.Get("Matched") + "  " + available.Find(s => s.Id == id).Name);
        }
        internal void Close() { if (root) root.SetActive(false); ResetRecognition(); }
        public void Dispose() { ResetRecognition(); foreach (var trail in practiceTrails) trail?.Dispose(); if (root) UnityEngine.Object.Destroy(root); }
    }
}
