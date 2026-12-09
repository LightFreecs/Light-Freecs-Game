using LightMMORPG.Combat;
using LightMMORPG.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LightMMORPG.UI
{
    /// <summary>
    /// On-screen touch controls writing into <see cref="TouchInputState"/>: floating virtual joystick (left third),
    /// drag-to-look (right half, behind the buttons), and action buttons (hold = Press/Release, so held actions like
    /// block, charge, beam and fly-up work). Shown when <see cref="PlayerInputReader.TouchMode"/> (mobile, touchscreen,
    /// or <c>-touchui</c>) and a local player exists. Laid out inside the safe area.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        private Canvas _canvas;
        private RectTransform _safe;
        private static Sprite _buttonSprite;

        /// <summary>The ink-brush enso button (Resources/UI/TouchButton = ArtSource/UI/TouchButtons/ink_a_enso.png, made by
        /// tools/touch_buttons.py). Grayscale, so each button's colour comes from the Image tint.</summary>
        private static Sprite ButtonSprite => _buttonSprite != null ? _buttonSprite : (_buttonSprite = LoadSprite("UI/TouchButton"));

        /// <summary>A Resources texture as a centred full-rect sprite (null if missing).</summary>
        internal static Sprite LoadSprite(string path)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // deep-blue palette (owner: no orange): attacks deep blue, ki moves azure, movement teal-blue, utility pale steel
        private static readonly Color DeepBlue = new Color(0.12f, 0.32f, 1f);
        private static readonly Color Indigo = new Color(0.30f, 0.26f, 1f);
        private static readonly Color Azure = new Color(0.22f, 0.62f, 1f);
        private static readonly Color Cyan = new Color(0.30f, 0.82f, 1f);
        private static readonly Color Teal = new Color(0.20f, 0.78f, 0.92f);
        private static readonly Color Steel = new Color(0.55f, 0.68f, 1f);

        private void Awake()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            _canvas = UiKit.CreateCanvas("TouchCanvas", 20);
            _canvas.transform.SetParent(transform, false);
            _safe = UiKit.Rect("SafeArea", _canvas.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Stretch(_safe);
            _safe.gameObject.AddComponent<SafeAreaFitter>();

            // look area: right half (added first so buttons sit on top of it)
            var look = UiKit.Rect("LookArea", _safe, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            look.anchorMin = new Vector2(0.4f, 0f);
            look.anchorMax = new Vector2(1f, 1f);
            look.offsetMin = look.offsetMax = Vector2.zero;
            UiKit.Image(look, new Color(1f, 1f, 1f, 0f), true);
            look.gameObject.AddComponent<TouchLookArea>();

            // joystick zone: left 40%, lower 70%
            var zone = UiKit.Rect("JoystickZone", _safe, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            zone.anchorMin = Vector2.zero;
            zone.anchorMax = new Vector2(0.4f, 0.7f);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            UiKit.Image(zone, new Color(1f, 1f, 1f, 0f), true);
            var stick = zone.gameObject.AddComponent<TouchJoystick>();
            stick.Build(zone);

            // action cluster bottom-right: big light/heavy, ring of others
            var br = new Vector2(1f, 0f);
            Button(GameAction.Light, "LIGHT", br, new Vector2(-150f, 120f), 150f, DeepBlue, null);
            Button(GameAction.Heavy, "HEAVY\n(hold)", br, new Vector2(-320f, 70f), 110f, Indigo, AttackKind.Heavy);
            Button(GameAction.Block, "BLOCK", br, new Vector2(-300f, 220f), 100f, Steel, null);
            // targeted combat T2: crouch in every mode, next to Block (both = the down guard; so is Block + joystick down)
            Button(GameAction.Crouch, "CROUCH", br, new Vector2(-300f, 330f), 90f, Steel, null);
            Button(GameAction.Jump, "JUMP", br, new Vector2(-150f, 290f), 110f, Cyan, null);
            Button(GameAction.Dash, "DASH", br, new Vector2(-440f, 60f), 90f, Teal, null);
            Button(GameAction.FlashStep, "FLASH", br, new Vector2(-440f, 170f), 90f, Teal, null);
            // the hotbar (overhaul T6): the other weapon (its name and the draw), the other style (its cooldown), items 1-3 (charges, cooldown)
            var weapon = Button(GameAction.Sword, "WEAPON", br, new Vector2(-440f, 280f), 90f, Steel, null);
            weapon.LabelFn = () => PlayerCombat.Local != null ? "WEAPON\n<size=13>" + PlayerCombat.Local.WeaponInHand.Name + "</size>" : "WEAPON";
            weapon.CooldownFn = () => PlayerCombat.Local != null ? PlayerCombat.Local.Draw01 : 0f;

            // powers column above
            Button(GameAction.Blast, "BLAST", br, new Vector2(-60f, 440f), 96f, Azure, AttackKind.Blast);
            Button(GameAction.Beam, "BEAM\n(hold)", br, new Vector2(-170f, 440f), 96f, DeepBlue, AttackKind.Beam);
            Button(GameAction.Surge, "SURGE", br, new Vector2(-280f, 440f), 96f, Indigo, AttackKind.Surge);
            Button(GameAction.Charge, "CHARGE", br, new Vector2(-390f, 440f), 96f, Cyan, null);

            // utility, top-right / left
            var tr = new Vector2(1f, 1f);
            Button(GameAction.Step, "STEP", tr, new Vector2(-70f, -260f), 90f, Steel, null);
            Button(GameAction.ToggleFlight, "FLY", tr, new Vector2(-180f, -260f), 90f, Azure, null);
            Button(GameAction.FlyDown, "DOWN", tr, new Vector2(-290f, -260f), 90f, Azure, null);
            var style = Button(GameAction.Style, "STYLE", tr, new Vector2(-400f, -260f), 90f, Indigo, null);
            style.LabelFn = () => PlayerStats.Local != null ? "STYLE\n<size=13>" + PlayerStats.Local.StyleInfo.Name + "</size>" : "STYLE";
            style.CooldownFn = () => PlayerCombat.Local != null ? PlayerCombat.Local.StyleCooldown01 : 0f;
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                var item = Button(GameAction.Item1 + i, "ITEM " + (i + 1), tr, new Vector2(-70f - 110f * i, -370f), 90f, Teal, null);
                item.LabelFn = () =>
                {
                    var g = PlayerStats.Local != null ? PlayerStats.Local.Loadout.GearAt(Core.GearKind.Item, slot) : null;
                    return g == null ? "—" : g.Name.Replace(' ', '\n') + "\n<size=13>x" + PlayerCombat.Local?.ItemCharges(slot) + "</size>";
                };
                item.CooldownFn = () => PlayerCombat.Local != null ? PlayerCombat.Local.ItemCooldown01(slot) : 0f;
                item.ReadyFn = () => PlayerCombat.Local != null && PlayerStats.Local != null
                                     && PlayerStats.Local.Loadout.GearAt(Core.GearKind.Item, slot) != null && PlayerCombat.Local.ItemCharges(slot) > 0;
            }
            Button(GameAction.Sprint, "RUN", new Vector2(0f, 0f), new Vector2(90f, 330f), 90f, Steel, null);

            _canvas.gameObject.SetActive(false);
        }

        private TouchActionButton Button(GameAction action, string label, Vector2 anchor, Vector2 pos, float size, Color color, AttackKind? cooldownKind)
        {
            var rt = UiKit.Rect(action.ToString(), _safe, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var bg = UiKit.Image(rt, new Color(color.r, color.g, color.b, 0.9f), true);
            bg.sprite = ButtonSprite;
            var b = rt.gameObject.AddComponent<TouchActionButton>();
            b.Action = action;
            b.Background = bg;
            b.BaseColor = color;
            b.CooldownKind = cooldownKind;
            var sweep = UiKit.Rect("Cooldown", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Stretch(sweep);
            var sweepImg = UiKit.Image(sweep, new Color(0f, 0f, 0f, 0.6f));
            sweepImg.sprite = ButtonSprite;
            sweepImg.type = Image.Type.Filled;
            sweepImg.fillMethod = Image.FillMethod.Vertical;
            sweepImg.fillAmount = 0f;
            b.Sweep = sweepImg;
            b.Label = UiKit.Text(rt, label, size > 120f ? 26 : 17, TextAnchor.MiddleCenter, Color.white);
            return b;
        }

        private void Update()
        {
            bool show = PlayerInputReader.TouchMode && PlayerInputReader.Local != null && !PlayerInputReader.MenuOpen;
            if (_canvas.gameObject.activeSelf != show)
            {
                _canvas.gameObject.SetActive(show);
                if (!show) TouchInputState.Clear();
            }
        }
    }

    public sealed class TouchActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public GameAction Action;
        public Image Background;
        public Color BaseColor;
        public AttackKind? CooldownKind;
        public Image Sweep;
        public Text Label;
        /// <summary>Hotbar buttons (overhaul T6): a live label, a cooldown sweep 1 -> 0, and whether it can be used (dimmed otherwise).</summary>
        public System.Func<string> LabelFn;
        public System.Func<float> CooldownFn;
        public System.Func<bool> ReadyFn;
        private int _pointer = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer != int.MinValue) return;
            _pointer = e.pointerId;
            TouchInputState.Press(Action);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            _pointer = int.MinValue;
            TouchInputState.Release(Action);
        }

        private void OnDisable()
        {
            if (_pointer != int.MinValue) TouchInputState.Release(Action);
            _pointer = int.MinValue;
        }

        private void Update()
        {
            bool held = _pointer != int.MinValue;
            var combat = PlayerCombat.Local;
            float cd = 0f;
            bool afford = true;
            if (combat != null && CooldownKind.HasValue)
            {
                cd = combat.Cooldown01(CooldownKind.Value);
                afford = combat.CanAfford(CooldownKind.Value);
            }
            if (CooldownFn != null) cd = CooldownFn();
            if (ReadyFn != null) afford = ReadyFn();
            if (LabelFn != null && Label != null) Label.text = LabelFn();
            // the sweep is the enso shape filled from the bottom: dark part = cooldown left
            Sweep.fillOrigin = (int)Image.OriginVertical.Bottom;
            Sweep.fillAmount = cd;
            if (CooldownKind == AttackKind.Heavy && combat != null && combat.IsChargingHeavy)
            {
                // held heavy: the button fills up from the bottom with the charge (dark = not charged yet)
                Sweep.fillOrigin = (int)Image.OriginVertical.Top;
                Sweep.fillAmount = 1f - combat.HeavyCharge01;
            }
            float a = held ? 1f : (afford ? 0.9f : 0.4f);
            var c = held ? Color.Lerp(BaseColor, Color.white, 0.35f) : BaseColor;
            Background.color = new Color(c.r, c.g, c.b, a);
            transform.localScale = Vector3.one * (held ? 0.93f : 1f);
        }
    }

    /// <summary>
    /// Floating joystick: appears where the thumb lands inside its zone. "Ki core" look (Resources/UI/Joystick*.png,
    /// made by tools/touch_joystick.py): a glowing ring with chevrons, a glossy orb knob, and a glow arc that turns
    /// toward the push and brightens with how far the stick is pushed. Dimmed a little while idle.
    /// </summary>
    public sealed class TouchJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float Radius = 110f;
        private const float RingFrac = 0.86f;  // ring radius / base texture half-size (tools/touch_joystick.py RING)
        private const float KnobFrac = 0.80f;  // knob body radius / knob texture half-size (KNOB)
        private const float KnobBody = 100f;   // knob diameter on screen
        private static readonly Vector2 Rest = new Vector2(220f, 220f);
        private static Sprite _baseSprite, _knobSprite, _glowSprite;
        private RectTransform _zone, _base, _knob, _glow;
        private Image _baseImg, _knobImg, _glowImg;
        private int _pointer = int.MinValue;
        private Vector2 _origin;

        public void Build(RectTransform zone)
        {
            _zone = zone;
            if (_baseSprite == null) _baseSprite = TouchControls.LoadSprite("UI/JoystickBase");
            if (_knobSprite == null) _knobSprite = TouchControls.LoadSprite("UI/JoystickKnob");
            if (_glowSprite == null) _glowSprite = TouchControls.LoadSprite("UI/JoystickGlow");
            var c = new Vector2(0.5f, 0.5f);
            float bs = Radius * 2f / RingFrac;
            _base = UiKit.Rect("Base", zone, Vector2.zero, c, Rest, new Vector2(bs, bs));
            _baseImg = UiKit.Image(_base, Color.white);
            _baseImg.sprite = _baseSprite;
            _glow = UiKit.Rect("Glow", _base, c, c, Vector2.zero, new Vector2(bs, bs));
            _glowImg = UiKit.Image(_glow, Color.clear);
            _glowImg.sprite = _glowSprite;
            float ks = KnobBody / KnobFrac;
            _knob = UiKit.Rect("Knob", _base, c, c, Vector2.zero, new Vector2(ks, ks));
            _knobImg = UiKit.Image(_knob, Color.white);
            _knobImg.sprite = _knobSprite;
            Show(Vector2.zero, false);
        }

        /// <summary>Knob offset, glow direction/strength and idle dimming for a stick value d (pixels, |d| &lt;= Radius).</summary>
        private void Show(Vector2 d, bool active)
        {
            _knob.anchoredPosition = d;
            _knob.localScale = Vector3.one * (active ? 1.06f : 1f);
            float m = d.magnitude / Radius;
            if (m > 0.01f) _glow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _glowImg.color = new Color(1f, 1f, 1f, Mathf.Clamp01(m * 1.2f));
            _baseImg.color = new Color(1f, 1f, 1f, active ? 1f : 0.7f);
            _knobImg.color = new Color(1f, 1f, 1f, active ? 1f : 0.85f);
        }

        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_zone, e.position, e.pressEventCamera, out var p);
            return p - _zone.rect.min; // bottom-left origin, matching the base's anchor
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer != int.MinValue) return;
            _pointer = e.pointerId;
            _origin = Local(e);
            _base.anchoredPosition = _origin;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            Vector2 d = Vector2.ClampMagnitude(Local(e) - _origin, Radius);
            Show(d, true);
            TouchInputState.Move = d / Radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            _pointer = int.MinValue;
            _base.anchoredPosition = Rest;
            Show(Vector2.zero, false);
            TouchInputState.Move = Vector2.zero;
        }

        private void OnDisable()
        {
            _pointer = int.MinValue;
            TouchInputState.Move = Vector2.zero;
            if (_base != null) { _base.anchoredPosition = Rest; Show(Vector2.zero, false); }
        }
    }

    /// <summary>Drag anywhere in the right half to rotate the camera.</summary>
    public sealed class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int _pointer = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer == int.MinValue) _pointer = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == _pointer) TouchInputState.LookDelta += e.delta;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == _pointer) _pointer = int.MinValue;
        }
    }
}
