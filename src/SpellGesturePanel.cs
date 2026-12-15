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
        private readonly HashSet<string> tkPracticeMatches=new HashSet<string>();
        private readonly HashSet<string> tkNextMatches=new HashSet<string>();
        private readonly SwipeTrail[] practiceTrails = new SwipeTrail[2];
        private readonly HandSignGesture[] signs = { new HandSignGesture(), new HandSignGesture() };
        private GameObject root, grid;
        private TextMeshProUGUI status, selectedName;
        private Button setupTab, practiceTab, save, reset, clear;
        private ScrollRect scroll;
        private Vector2 editScroll;
        private int editIndex;
        private bool editSignMode;
        private SpellBinding editDraft;
        private SpellBindings preview;
        private SpellBindings DisplayBindings => preview ?? runtime.Bindings;
        private string trackingWarning;
        private GestureIconGraphic handDiagram;
        private const float PatternColumn = 125, SignColumn = 200;
        private PalmTab patternHands, signHands;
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
        private bool practice, signMode, telekinesis;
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
            practice = false;
            signMode = telekinesis = tk; selected = 0; owner = Player.local;
            preview = null; editDraft = null; scroll = null;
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
            var background = root.AddComponent<Image>(); background.color = new Color(.86f, .90f, .92f, 1);
            var collider = root.AddComponent<BoxCollider>(); collider.size = new Vector3(1100, 760, 10);
            collider.center = new Vector3(0, 0, 20); // Behind graphics, so the UGUI button wins the event raycast.
            collider.isTrigger = Physics.queriesHitTriggers;
            Transform head = Player.local && Player.local.head ? Player.local.head.transform : Camera.main ? Camera.main.transform : null;
            Vector3 forward = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            root.transform.SetPositionAndRotation((head ? head.position : Vector3.zero) + forward * .65f, Quaternion.LookRotation(forward));
            root.transform.localScale = Vector3.one * .0007f;
            PointerInputModule.SetupCanvasWithUICamera(canvas);
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            SpellUI.Text(rect, SpellText.Get(tk ? "Telekinesis" : "Category"), new Vector2(-285, 335), new Vector2(480, 55), 30);
            setupTab = SpellUI.Button(rect, SpellText.Get("Setup"), new Vector2(100, 335), new Vector2(205, 55), () => SwitchPractice(rect, false));
            practiceTab = SpellUI.Button(rect, SpellText.Get("Practice"), new Vector2(325, 335), new Vector2(215, 55), () => SwitchPractice(rect, true));
            waitingForOpeningInput = true;
            practiceTab.interactable = false;
            SpellUI.Button(rect, "×", new Vector2(495, 335), new Vector2(65, 55), Close);
            float rowHeight = tk ? 78 : 74;
            float viewportHeight = VisibleRows(available.Count, tk) * rowHeight;
            float listTop = tk ? 269 : 221;
            var viewport = SpellUI.Rect("Spell list", rect, new Vector2(-285, listTop - viewportHeight / 2), new Vector2(480, viewportHeight));
            if (available.Count == 0) viewport.gameObject.SetActive(false);
            if (!tk && available.Count > 0)
            {
                patternHands = HandTab(rect, viewport, PatternColumn);
                signHands = HandTab(rect, viewport, SignColumn);
                RefreshHandTabs();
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
            clear = SpellUI.Button(rect, SpellText.Get("Clear"), new Vector2(285, -205), new Vector2(230, 48), Clear);
            save = SpellUI.Button(rect, SpellText.Get("Save"), new Vector2(155, -265), new Vector2(170, 48), Save);
            reset = SpellUI.Button(rect, SpellText.Get("Defaults"), new Vector2(365, -265), new Vector2(240, 48), () =>
            { if (draft != null && !practice) { ResetRecognition(); draft = SpellBindings.Default(draft.SpellId); RefreshDraft(); ShowHint(); } });
            if (tk || available.Count == 0) patternHands = signHands = null;
            status = SpellUI.Text(rect, "", new Vector2(80, -340), new Vector2(850, 65), 21);
            status.enableAutoSizing = true; status.fontSizeMin = 12; status.fontSizeMax = 21;
            draft = available.Count == 0 ? null : runtime.Bindings.Get(available[0].Id).Copy();
            RefreshMode();
            openedAt = Time.unscaledTime;
        }

        private static bool OpeningInputCleared(float elapsed, bool touching)
            => elapsed >= .2f && !touching;

        private void SwitchPractice(RectTransform source, bool test)
        {
            if (!IsOpen || !source || source.gameObject != root || waitingForOpeningInput || practice == test) return;
            if (scroll) scroll.StopMovement();
            if (test)
            {
                editIndex = selected;
                editSignMode = signMode;
                editDraft = draft;
                if (scroll) editScroll = scroll.content.anchoredPosition;
                preview = runtime.Bindings.Preview(draft);
                draft = draft?.Copy();
            }
            else
            {
                selected = editIndex;
                signMode = editSignMode;
                draft = editDraft;
                editDraft = null;
                preview = null;
                if (scroll) scroll.content.anchoredPosition = editScroll;
            }
            practice = test;
            RefreshMode();
        }

        private void RefreshMode()
        {
            var active = new Color(.47f, .88f, .76f);
            setupTab.image.color = practice ? Color.white : active;
            practiceTab.image.color = practice ? active : Color.white;
            bool editable = !practice && draft != null;
            SetEditable(clear, editable);
            SetEditable(save, editable);
            SetEditable(reset, editable);
            SetMode(signMode);
            RefreshRows();
        }

        private void Select(int index)
        {
            if (index < 0 || index >= available.Count) { draft = null; return; }
            selected = index; draft = DisplayBindings.Get(available[index].Id).Copy();
            ResetRecognition(); RefreshDraft(); RefreshRows(); ShowHint();
        }
        private void SetMode(bool sign)
        {
            signMode = telekinesis || sign; ResetRecognition(); RefreshDraft();
            if (patternTab) patternTab.GetComponent<Image>().color = !signMode ? new Color(.47f, .88f, .76f) : Color.white;
            signTab.GetComponent<Image>().color = signMode ? new Color(.47f, .88f, .76f) : Color.white;
            ShowHint();
        }
        private void Visit(int number)
        {
            if (practice || draft == null) return;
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
            RefreshDraft();
            ShowHint();
        }
        private void Clear()
        {
            if (practice || draft == null) return;
            if (signMode) { draft.Sign = -1; draft.ExtendedSign=0; } else draft.Pattern = "";
            ResetRecognition(); RefreshDraft(); ShowHint();
        }
        private void RefreshRows()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                int index = i;
                var spell = available[index]; var binding = DisplayBindings.Get(spell.Id);
                rows[i].GetComponentInChildren<TextMeshProUGUI>().text = spell.Name;
                rows[i].GetComponent<Image>().color = telekinesis && practice && tkPracticeMatches.Contains(available[index].Id) ? new Color(.58f,.91f,.65f) : index == selected ? new Color(.48f, .84f, .94f) : Color.white;
                rowPatterns[i].gameObject.SetActive(!telekinesis); rowPatterns[i].Pattern(binding.Pattern);
                if(telekinesis)rowSigns[i].HandRules(binding.Sign,binding.ExtendedSign);else rowSigns[i].Hand(binding.Sign);
            }
        }
        private void RefreshDraft()
        {
            if (draft == null)
            {
                handDiagram.gameObject.SetActive(false);
                foreach (var button in fingerButtons.Concat(nodes)) button.gameObject.SetActive(false);
                PaintPattern(""); return;
            }
            selectedName.text = available[selected].Name;
            handDiagram.gameObject.SetActive(signMode);
            if(telekinesis)handDiagram.HandRules(draft.Sign,draft.ExtendedSign);else handDiagram.Hand(draft.Sign);
            foreach (var button in fingerButtons) { button.gameObject.SetActive(signMode); button.interactable = !practice; }
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].gameObject.SetActive(!signMode);
                nodes[i].interactable = !practice;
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
            if (practice || draft == null) return;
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
        private void ShowStatus(string message) { if (status) status.text = message; }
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
        private static string HintKey(bool practice, bool signMode, bool emptyPattern)
            => practice ? (signMode ? "MakeSign" : "TraceDots") : emptyPattern && !signMode ? "TapDots" : null;
        private void ShowHint()
        {
            if (draft == null) { ShowStatus(SpellText.Get("NoSpells")); return; }
            if (practice && !PracticeInputAllowed) { ShowTrackingRequired(); return; }
            string key = HintKey(practice, signMode, string.IsNullOrEmpty(draft.Pattern));
            ShowStatus(key == null ? "" : SpellText.Get(key));
        }
        private void ShowTrackingRequired() => ShowStatus(trackingWarning);
        private void ResetRecognition()
        {
            Array.Clear(tkPracticeTime,0,tkPracticeTime.Length);tkPracticeMatches.Clear();tkNextMatches.Clear();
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
            if(tkPracticeMatches.SetEquals(tkNextMatches))return;
            tkPracticeMatches.Clear();foreach(var id in tkNextMatches)tkPracticeMatches.Add(id);
            RefreshRows();
            string text=string.Join(" / ",available.Where(a=>tkPracticeMatches.Contains(a.Id)).Select(a=>a.Name).ToArray());
            ShowStatus(text.Length==0?SpellText.Get("NoMatch"):text);
        }
        internal void Tick()
        {
            if (!IsOpen) return;
            if (owner != Player.local) { Close(); return; }
            if (waitingForOpeningInput && OpeningInputCleared(Time.unscaledTime - openedAt, MenubookTouch.HasContact))
            {
                waitingForOpeningInput = false;
                practiceTab.interactable = true;
            }
            if (!practice || draft == null) return;
            if (!GestureRuntime.CanRun) { ResetRecognition(); return; }
            if (!PracticeInputAllowed)
            { ResetRecognition(); ShowTrackingRequired(); return; }
            if(telekinesis && practice){TickTelekinesisPractice();return;}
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
                    string stroke = traces[i].Step(new V3(p.x, p.y, p.z), GestureRuntime.PatternPointing(sample, side), Time.unscaledDeltaTime);
                    if (traces[i].Accepting)
                    {
                        if (practiceTrails[i] == null) practiceTrails[i] = new SwipeTrail(runtime.transform, "Practice gesture line", true);
                        // Trace coordinates are panel-local metres; its transform
                        // uses millimetres, so convert through the grid explicitly.
                        practiceTrails[i].Show(traces[i].Points, grid.transform, Mathf.Max(.1f, Player.local.transform.lossyScale.x), 1000);
                    }
                    else practiceTrails[i]?.Hide();
                    if (stroke == null) continue;
                    string id = DisplayBindings.Match(stroke, -1, available.Select(s => s.Id));
                    ShowRecognition(id);
                }
            }
        }
        private static GestureIconGraphic DecorateModeButton(Button button)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.rectTransform.anchoredPosition = new Vector2(-25, 0); label.rectTransform.sizeDelta = new Vector2(160, 39);
            return SpellUI.Icon(button.transform, new Vector2(85, 0), new Vector2(36, 36));
        }
        private sealed class PalmTab
        {
            internal RectTransform Root;
            internal GestureIconGraphic Left, Right;
        }
        private static PalmTab HandTab(RectTransform parent, RectTransform viewport, float column)
        {
            var center = viewport.anchoredPosition + new Vector2(column, viewport.sizeDelta.y / 2 + 21);
            var tab = SpellUI.Rect("Assigned hands", parent, center, new Vector2(68, 42));
            var image = tab.gameObject.AddComponent<Image>();
            image.color = new Color(.47f, .88f, .76f);
            image.raycastTarget = false;
            var left = SpellUI.Icon(tab, Vector2.zero, new Vector2(38, 38));
            var right = SpellUI.Icon(tab, Vector2.zero, new Vector2(38, 38));
            // Palms face the player, with the thumbs pointing inward.
            left.Hand(0, true);
            right.Hand(0, false);
            return new PalmTab { Root = tab, Left = left, Right = right };
        }
        private void RefreshHandTabs()
        {
            SetHandTab(patternHands, 3);
            SetHandTab(signHands, 4);
        }
        private static void SetHandTab(PalmTab tab, int mode)
        {
            var hands = AssignedHands(mode, GestureScript.LeftWheel, GestureScript.RightWheel, GestureScript.DirectEnabled(mode));
            tab.Root.gameObject.SetActive(hands.left || hands.right);
            tab.Left.gameObject.SetActive(hands.left);
            tab.Right.gameObject.SetActive(hands.right);
            bool both = hands.left && hands.right;
            float offset = both ? 17 : 0;
            tab.Left.rectTransform.anchoredPosition = new Vector2(-offset, 0);
            tab.Right.rectTransform.anchoredPosition = new Vector2(offset, 0);
            tab.Left.rectTransform.sizeDelta = tab.Right.rectTransform.sizeDelta = Vector2.one * (both ? 34 : 40);
        }
        private static (bool left, bool right) AssignedHands(int mode, int left, int right, bool enabled)
            => (enabled && left == mode, enabled && right == mode);
        private void ShowMatch(string pattern, int sign)
        {
            string id = DisplayBindings.Match(pattern, sign, available.Select(s => s.Id));
            ShowRecognition(id);
        }
        private void ShowRecognition(string id)
        {
            ShowStatus(id == null ? SpellText.Get("NoMatch") : SpellText.Get("Matched") + "  " + available.Find(s => s.Id == id).Name);
            if (id == null) return;
            selected = available.FindIndex(spell => spell.Id == id);
            draft = DisplayBindings.Get(id).Copy(); RefreshDraft(); RefreshRows();
        }
        internal void Close() { if (root) root.SetActive(false); ResetRecognition(); }
        public void Dispose() { ResetRecognition(); foreach (var trail in practiceTrails) trail?.Dispose(); if (root) UnityEngine.Object.Destroy(root); }
    }
}
