using LightMMORPG.Combat;
using LightMMORPG.Core;
using LightMMORPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LightMMORPG.UI
{
    /// <summary>
    /// The in-match quick inventory on the HUD (overhaul T6): a hotbar of the loadout (weapons 1 / 2, styles 1 / 2, items 1-3) above the
    /// ability icons, with what's in hand / in use lit, the weapon draw, the style swap's cooldown and each item's cooldown as a sweep,
    /// items' charges left, and the keys (the player's own bindings). Not shown in touch mode: the touch buttons carry the same.
    /// While the gamepad's Select is held, the radial in the middle of the screen: styles and items round a ring, the one the right stick
    /// points at lit; let go to use it. Built by <see cref="GameHud"/> under its safe area (hidden with it).
    /// </summary>
    public sealed class HotbarHud : MonoBehaviour
    {
        private const float SlotW = 78f, SlotH = 74f, Gap = 6f, GroupGap = 22f, RadialRadius = 170f, RadialTile = 120f;
        private static readonly Color Back = new(0.12f, 0.16f, 0.28f, 0.85f), Lit = new(0.95f, 0.7f, 0.25f, 0.95f),
            Empty = new(0.06f, 0.07f, 0.1f, 0.5f), Using = new(0.35f, 0.9f, 0.6f, 0.95f);

        private sealed class Slot
        {
            public GearKind Kind;
            public int Index;
            public GameAction Key;
            public Image Bg;
            public RectTransform Sweep;
            public Text Name, KeyText, Count;
        }

        private RectTransform _bar, _radial;
        private Text _padHint;
        private readonly Slot[] _slots = new Slot[7];
        private readonly Slot[] _ring = new Slot[Hotbar.RadialEntries];
        private bool _keysDirty = true;

        public void Build(RectTransform parent)
        {
            var bc = new Vector2(0.5f, 0f);
            float width = 7 * SlotW + 4 * Gap + 2 * GroupGap;
            _bar = UiKit.Rect("Hotbar", parent, bc, bc, new Vector2(0f, 130f), new Vector2(width, SlotH));
            float x = 0f;
            int n = 0;
            void Add(GearKind kind, int index, GameAction key)
            {
                _slots[n++] = MakeSlot(_bar, kind, index, key, new Vector2(x, 0f), new Vector2(SlotW, SlotH), 15);
                x += SlotW + Gap;
            }
            Add(GearKind.Weapon, 0, GameAction.Sword); Add(GearKind.Weapon, 1, GameAction.Sword);
            x += GroupGap - Gap;
            Add(GearKind.Style, 0, GameAction.Style); Add(GearKind.Style, 1, GameAction.Style);
            x += GroupGap - Gap;
            Add(GearKind.Item, 0, GameAction.Item1); Add(GearKind.Item, 1, GameAction.Item2); Add(GearKind.Item, 2, GameAction.Item3);
            _padHint = HudBar.Label(_bar, "PadHint", new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(width, 20f), 14,
                TextAnchor.LowerCenter);
            _padHint.text = "SELECT: tap = other weapon, hold = styles / items";

            var c = new Vector2(0.5f, 0.5f);
            _radial = UiKit.Rect("Radial", parent, c, c, Vector2.zero, new Vector2(2f * RadialRadius + RadialTile, 2f * RadialRadius + RadialTile));
            var disc = UiKit.Rect("Disc", _radial, c, c, Vector2.zero, new Vector2(2f * RadialRadius + RadialTile + 20f, 2f * RadialRadius + RadialTile + 20f));
            RingShape.Create(disc, "Ring", 0.45f, 1f, new Color(0.02f, 0.03f, 0.08f, 0.55f));
            for (int i = 0; i < Hotbar.RadialEntries; i++)
            {
                var kind = i < 2 ? GearKind.Style : GearKind.Item;
                Vector2 at = PlayerCombat.RadialDir(i) * RadialRadius - new Vector2(RadialTile, RadialTile) * 0.5f;
                var s = MakeSlot(_radial, kind, i < 2 ? i : i - 2, GameAction.QuickMenu, at, new Vector2(RadialTile, RadialTile), 18, centred: true);
                s.KeyText.text = i < 2 ? "STYLE " + (i + 1) : "ITEM " + (i - 1);
                _ring[i] = s;
            }
            _radial.gameObject.SetActive(false);
            Settings.GameSettings.Changed += MarkKeys;
        }

        private void OnDestroy() => Settings.GameSettings.Changed -= MarkKeys;

        private void MarkKeys() => _keysDirty = true;

        private static Slot MakeSlot(RectTransform parent, GearKind kind, int index, GameAction key, Vector2 pos, Vector2 size, int font,
                                     bool centred = false)
        {
            var anchor = centred ? new Vector2(0.5f, 0.5f) : Vector2.zero;
            var rt = UiKit.Rect(kind + "" + index, parent, anchor, Vector2.zero, pos, size);
            var s = new Slot { Kind = kind, Index = index, Key = key, Bg = UiKit.Image(rt, Back) };
            s.Sweep = UiKit.Rect("Cooldown", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            s.Sweep.anchorMin = Vector2.zero;
            s.Sweep.anchorMax = new Vector2(1f, 0f);
            s.Sweep.offsetMin = s.Sweep.offsetMax = Vector2.zero;
            UiKit.Image(s.Sweep, new Color(0f, 0f, 0f, 0.65f));
            s.Name = UiKit.Text(rt, "", font, TextAnchor.MiddleCenter, Color.white);
            s.Name.rectTransform.offsetMin = new Vector2(4f, 14f);
            s.Name.rectTransform.offsetMax = new Vector2(-4f, -12f);
            s.KeyText = UiKit.Text(rt, "", 13, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.7f));
            s.KeyText.rectTransform.offsetMin = new Vector2(5f, 3f);
            s.Count = UiKit.Text(rt, "", 15, TextAnchor.UpperRight, Color.white);
            s.Count.rectTransform.offsetMax = new Vector2(-5f, -3f);
            return s;
        }

        private void LateUpdate()
        {
            var me = PlayerStats.Local;
            var combat = PlayerCombat.Local;
            bool show = me != null && combat != null;
            _bar.gameObject.SetActive(show && !PlayerInputReader.TouchMode);
            _radial.gameObject.SetActive(show && combat.RadialOpen);
            if (!show) return;
            _padHint.enabled = Gamepad.current != null;
            if (_keysDirty)
            {
                _keysDirty = false;
                foreach (var s in _slots)
                {
                    string k = GameInputBindings.Get(s.Key).GetBindingDisplayString(0);
                    s.KeyText.text = string.IsNullOrEmpty(k) ? "" : k.ToUpperInvariant();
                }
            }
            foreach (var s in _slots) Fill(s, me, combat, false);
            if (combat.RadialOpen)
                for (int i = 0; i < _ring.Length; i++) Fill(_ring[i], me, combat, combat.RadialChoice == i);
        }

        /// <summary>One slot from the loadout: its gear's name, lit when in hand / in use / picked, its sweep and charges.</summary>
        private static void Fill(Slot s, PlayerStats me, PlayerCombat combat, bool picked)
        {
            var g = me.Loadout.GearAt(s.Kind, s.Index);
            float sweep = 0f;
            Color bg = Back;
            string count = "";
            if (g == null)
            {
                s.Name.text = s.Kind == GearKind.Item ? "—" : "";
                s.Name.color = new Color(1f, 1f, 1f, 0.3f);
                bg = Empty;
            }
            else
            {
                s.Name.text = g.Name;
                bool ready = true;
                switch (s.Kind)
                {
                    case GearKind.Weapon:
                        if (combat.WeaponInHand == g) { bg = Lit; sweep = combat.Draw01; }
                        break;
                    case GearKind.Style:
                        if (me.FightingStyle == g.Style) bg = Lit;
                        else { sweep = combat.StyleCooldown01; ready = sweep <= 0f; }
                        break;
                    case GearKind.Item:
                        int charges = combat.ItemCharges(s.Index);
                        count = "x" + charges;
                        sweep = combat.ItemCooldown01(s.Index);
                        ready = charges > 0 && sweep <= 0f;
                        if (combat.ItemInUse(s.Index)) bg = Using;
                        else if (charges <= 0) bg = Empty;
                        break;
                }
                s.Name.color = ready || bg == Lit ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            }
            if (picked) bg = Color.Lerp(bg, Color.white, 0.45f);
            s.Bg.color = bg;
            s.Count.text = count;
            s.Sweep.anchorMax = new Vector2(1f, sweep);
        }
    }
}
