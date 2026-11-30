using System.Collections.Generic;
using LightMMORPG.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LightMMORPG.Menu
{
    // The LOADOUT screen (overhaul T5, docs/OVERHAUL_PLAN.md): what the fighter brings into a match. Frameless like Customize so the
    // menu fighter stays in view, holding the first weapon. Left: the slots (2 weapons, 2 styles, 3 items, 1 outfit); pick one and
    // the right shows the pool of that kind as a grid (locked gear dimmed with "Lv N"), the focused piece's description under it.
    // Choosing a tile puts it in the slot (a piece already in the other slot of its kind swaps over). Every change is saved at once
    // (AccountStore.SetLoadout: on the account, or for this run for a guest), validated by Core/Gear.cs's rules; the server checks
    // it again at spawn. Training unlocks everything in the match, not here.
    public sealed partial class MainMenuUI
    {
        private const int PoolTiles = 9, PoolColumns = 3;
        private const float LoTileW = 200f, LoTileH = 112f, LoTileGap = 16f;

        private CanvasGroup _loDlg;
        private Text _loLevel, _loPoolTitle, _loDescName, _loDescTags, _loDescBody, _loDescUnlock, _loPoolNote;
        private GlowSelectable _loDone;
        private readonly List<LoSlot> _loSlots = new();
        private readonly List<LoTile> _loTiles = new();
        private GearKind _loKind = GearKind.Weapon;
        private int _loSlot;
        private Loadout _loadout;
        private GameObject _loLastFocus;

        private sealed class LoSlot
        {
            public GearKind Kind;
            public int Index;
            public GlowSelectable Sel;
            public Text Name, Tag;
            public Image Mark;
        }

        private sealed class LoTile
        {
            public GlowSelectable Sel;
            public RectTransform Rt;
            public CanvasGroup Group;
            public Text Name, Foot;
            /// <summary>Null = the "Empty" tile (clears the slot).</summary>
            public GearData Gear;
        }

        private int LoLevel => Store.GearLevel;

        // ---------------- build ----------------

        private void BuildLoadoutDialog(RectTransform parent)
        {
            _loDlg = Group("Loadout", parent);
            var root = (RectTransform)_loDlg.transform;

            // ---- left: the slots ----
            const float leftW = 540f, colH = 870f;
            var left = Panel(root, "Slots", new Vector2(leftW, colH), 30, p => A(p.dialog, 0.92f), p => A(p.accent, 0.6f), 2f).rectTransform;
            left.Place(new Vector2(T.edgeMargin, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(leftW, colH));
            left.GetComponent<Image>().raycastTarget = true;
            var title = MenuUi.Label(left, "Title", "Loadout", T.lightFont, 52, Color.white, TextAnchor.MiddleLeft, 0.03f);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -24f), new Vector2(leftW - 64f, 60f));
            _loLevel = MenuUi.Label(left, "Level", "", T.bodyFont, 22, A(Color.white, 0.7f), TextAnchor.MiddleLeft);
            _loLevel.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -86f), new Vector2(leftW - 64f, 30f));

            float y = -136f;
            foreach (var kind in Loadout.Kinds)
            {
                var head = MenuUi.Label(left, "Head_" + kind, Gear.KindName(kind).ToUpperInvariant(), T.boldFont, 20, Color.white, TextAnchor.MiddleLeft, 0.2f);
                head.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, y), new Vector2(leftW - 64f, 30f));
                Bind(p => head.color = A(p.accent, 0.95f));
                y -= 34f;
                for (int i = 0; i < Gear.Slots(kind); i++)
                {
                    _loSlots.Add(BuildSlot(left, kind, i, y, leftW - 64f));
                    y -= 64f;
                }
                y -= 6f;
            }

            // ---- right: the pool, the description, Done ----
            const float rightW = 700f;
            var right = Panel(root, "Pool", new Vector2(rightW, colH), 30, p => A(p.dialog, 0.92f), p => A(p.accent, 0.6f), 2f).rectTransform;
            right.Place(new Vector2(1f - T.edgeMargin, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(rightW, colH));
            right.GetComponent<Image>().raycastTarget = true;
            _loPoolTitle = MenuUi.Label(right, "Title", "", T.lightFont, 40, Color.white, TextAnchor.MiddleLeft, 0.03f);
            _loPoolTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -28f), new Vector2(rightW - 68f, 50f));

            float gridW = PoolColumns * LoTileW + (PoolColumns - 1) * LoTileGap;
            var grid = MenuUi.Rect("Grid", right).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(gridW, 3 * LoTileH + 2 * LoTileGap));
            for (int i = 0; i < PoolTiles; i++) _loTiles.Add(BuildTile(grid, i));
            _loPoolNote = MenuUi.Label(right, "Note", "", T.bodyFont, 20, A(Color.white, 0.6f), TextAnchor.MiddleLeft);
            _loPoolNote.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -96f - 3 * LoTileH - 2 * LoTileGap - 14f), new Vector2(rightW - 68f, 28f));

            // the description panel
            float dy = -96f - 3 * LoTileH - 2 * LoTileGap - 56f;
            var desc = Panel(right, "Description", new Vector2(rightW - 68f, 250f), 20, _ => new Color(0f, 0f, 0f, 0.22f), p => A(p.accent, 0.35f), 2f).rectTransform;
            desc.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, dy), new Vector2(rightW - 68f, 250f));
            float dw = rightW - 68f - 48f;
            _loDescName = MenuUi.Label(desc, "Name", "", T.boldFont, 32, Color.white, TextAnchor.MiddleLeft);
            _loDescName.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(dw, 40f));
            _loDescTags = MenuUi.Label(desc, "Tags", "", T.boldFont, 18, Color.white, TextAnchor.MiddleLeft, 0.12f);
            _loDescTags.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -60f), new Vector2(dw, 26f));
            Bind(p => _loDescTags.color = p.accent);
            _loDescBody = MenuUi.Label(desc, "Body", "", T.bodyFont, 22, A(Color.white, 0.85f), TextAnchor.UpperLeft);
            _loDescBody.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -94f), new Vector2(dw, 110f));
            _loDescBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _loDescBody.verticalOverflow = VerticalWrapMode.Truncate;
            _loDescUnlock = MenuUi.Label(desc, "Unlock", "", T.bodyFont, 20, A(Color.white, 0.6f), TextAnchor.MiddleLeft);
            _loDescUnlock.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -212f), new Vector2(dw, 28f));

            _loDone = DialogButton(right, "Done", null, -colH + 16f + 68f, rightW - 68f, 68f, CloseLoadout, 0f, centred: true);

            Store.Changed += OnStoreChangedLoadout;
        }

        private LoSlot BuildSlot(RectTransform panel, GearKind kind, int index, float y, float width)
        {
            var bg = Panel(panel, "Slot_" + kind + index, new Vector2(width, 56f), 16, _ => Color.white, p => p.accent, 2f);
            bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, y), new Vector2(width, 56f));
            var num = MenuUi.Label(bg.transform, "Num", (index + 1).ToString(), T.boldFont, 22, Color.white, TextAnchor.MiddleCenter);
            num.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(36f, 40f));
            var name = MenuUi.Label(bg.transform, "Name", "", T.boldFont, 26, Color.white, TextAnchor.MiddleLeft);
            name.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(width - 200f, 40f));
            var tag = MenuUi.Label(bg.transform, "Tag", "", T.bodyFont, 18, Color.white, TextAnchor.MiddleRight);
            tag.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(150f, 30f));
            // the slot being edited keeps an accent bar on its left edge
            var mark = MenuUi.Img(bg.transform, "Mark", MenuUi.RoundedRect(3), Color.white, true);
            mark.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-12f, 0f), new Vector2(6f, 40f));
            Bind(p => mark.color = p.accent);
            var sel = AddSelectable(bg.gameObject);
            var slot = new LoSlot { Kind = kind, Index = index, Sel = sel, Name = name, Tag = tag, Mark = mark };
            sel.OnClick = () => PickSlot(kind, index, focusPool: true);
            sel.OnGlow = g =>
            {
                var p = _sky.Preset;
                bool editing = _loKind == kind && _loSlot == index;
                bg.color = Color.Lerp(new Color(1f, 1f, 1f, editing ? 0.16f : 0.07f), p.accent, g);
                var dark = p.dialog; dark.a = 1f;
                Color ink = Color.Lerp(Color.white, dark, g);
                name.color = A(ink, slot.Name.text == "Empty" ? 0.55f : 1f);
                num.color = A(ink, 0.6f);
                tag.color = A(ink, 0.65f);
            };
            return slot;
        }

        private LoTile BuildTile(RectTransform grid, int i)
        {
            int col = i % PoolColumns, row = i / PoolColumns;
            var bg = Panel(grid, "Tile_" + i, new Vector2(LoTileW, LoTileH), 18, _ => Color.white, p => p.accent, 2f);
            bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(col * (LoTileW + LoTileGap), -row * (LoTileH + LoTileGap)), new Vector2(LoTileW, LoTileH));
            var group = bg.gameObject.AddComponent<CanvasGroup>();
            var name = MenuUi.Label(bg.transform, "Name", "", T.boldFont, 26, Color.white, TextAnchor.MiddleCenter);
            name.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(LoTileW - 20f, 40f));
            var foot = MenuUi.Label(bg.transform, "Foot", "", T.bodyFont, 18, Color.white, TextAnchor.MiddleCenter, 0.1f);
            foot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(LoTileW - 20f, 26f));
            var sel = AddSelectable(bg.gameObject);
            var tile = new LoTile { Sel = sel, Rt = bg.rectTransform, Group = group, Name = name, Foot = foot };
            sel.OnClick = () => ChooseTile(tile);
            sel.OnGlow = g =>
            {
                var p = _sky.Preset;
                bool equipped = tile.Gear != null && _loadout != null && _loadout.Get(_loKind, _loSlot) == tile.Gear.Id;
                bg.color = Color.Lerp(new Color(1f, 1f, 1f, equipped ? 0.2f : 0.07f), p.accent, g);
                var dark = p.dialog; dark.a = 1f;
                Color ink = Color.Lerp(Color.white, dark, g);
                name.color = ink;
                foot.color = A(ink, 0.7f);
            };
            return tile;
        }

        // ---------------- open / close ----------------

        private void OpenLoadout()
        {
            _loadout = Store.Loadout;
            _loKind = GearKind.Weapon;
            _loSlot = 0;
            RefreshLoadout();
            SetState(State.Loadout);
        }

        private void CloseLoadout()
        {
            SetState(State.Main);
        }

        private GameObject LoadoutFirstSelection() => _loSlots.Count > 0 ? _loSlots[0].Sel.gameObject : null;

        private void OnStoreChangedLoadout()
        {
            // signed in / out or the cloud profile arrived: show that account's loadout (and its first weapon on the fighter)
            var l = Store.Loadout;
            if (_loadout != null && l.SameAs(_loadout)) return;
            _loadout = l;
            if (Current == State.Loadout) RefreshLoadout();
            ShowLoadoutWeapon();
        }

        private void OnDestroyLoadout() => Store.Changed -= OnStoreChangedLoadout;

        /// <summary>The menu fighter holds the loadout's first weapon (nothing in hand for the fists) and wears its outfit.</summary>
        private void ShowLoadoutWeapon()
        {
            if (_fighter == null) return;
            var l = _loadout ?? Store.Loadout;
            _fighter.SetWeapon(l.GearAt(GearKind.Weapon, 0));
            _fighter.SetOutfit(l.GearAt(GearKind.Outfit, 0));
        }

        // ---------------- choosing ----------------

        private void PickSlot(GearKind kind, int index, bool focusPool)
        {
            _loKind = kind;
            _loSlot = index;
            RefreshLoadout();
            if (!focusPool) return;
            // focus the tile of what's in the slot now (or the first one)
            var es = EventSystem.current;
            if (es == null) return;
            string id = _loadout.Get(kind, index);
            foreach (var t in _loTiles)
                if (t.Rt.gameObject.activeSelf && (t.Gear != null ? t.Gear.Id == id : id.Length == 0)) { es.SetSelectedGameObject(t.Sel.gameObject); return; }
            if (_loTiles[0].Rt.gameObject.activeSelf) es.SetSelectedGameObject(_loTiles[0].Sel.gameObject);
        }

        private void ChooseTile(LoTile tile)
        {
            if (tile.Gear != null && !tile.Gear.IsUnlocked(LoLevel))
            {
                ShowToast(tile.Gear.Name + " unlocks at level " + tile.Gear.UnlockLevel + " · Training lets you try everything");
                return;
            }
            var want = _loadout.With(_loKind, _loSlot, tile.Gear != null ? tile.Gear.Id : "");
            var kept = Store.SetLoadout(want);
            if (tile.Gear == null && kept.Get(_loKind, _loSlot).Length > 0)
                ShowToast("This slot always holds something: " + kept.GearAt(_loKind, _loSlot).Name + " fills it");
            _loadout = kept;
            RefreshLoadout();
            ShowLoadoutWeapon();
            // back to the slot that was just filled
            var es = EventSystem.current;
            if (es != null)
                foreach (var s in _loSlots)
                    if (s.Kind == _loKind && s.Index == _loSlot) { es.SetSelectedGameObject(s.Sel.gameObject); break; }
        }

        // ---------------- refresh ----------------

        private void RefreshLoadout()
        {
            if (_loLevel == null) return;
            _loadout ??= Store.Loadout;
            int level = LoLevel;
            _loLevel.text = Store.SignedIn ? "Level " + level + " · more gear unlocks as you level up" : "Guest · Level 1 · sign in to keep your loadout";

            foreach (var s in _loSlots)
            {
                var g = _loadout.GearAt(s.Kind, s.Index);
                s.Name.text = g != null ? g.Name : "Empty";
                s.Tag.text = s.Index == 0 && (s.Kind == GearKind.Weapon || s.Kind == GearKind.Style) ? "starts with" : "";
                s.Mark.enabled = s.Kind == _loKind && s.Index == _loSlot;
                s.Sel.OnGlow?.Invoke(s.Sel.Glow);
            }

            _loPoolTitle.text = Gear.KindName(_loKind) + (Gear.Slots(_loKind) > 1 ? " · slot " + (_loSlot + 1) : "");
            var pool = new List<GearData>(Gear.OfKind(_loKind));
            bool canEmpty = _loKind is GearKind.Style or GearKind.Item;
            int n = 0;
            for (int i = 0; i < _loTiles.Count; i++)
            {
                var t = _loTiles[i];
                GearData g = null;
                bool show;
                if (i < pool.Count) { g = pool[i]; show = true; }
                else show = canEmpty && i == pool.Count;
                t.Rt.gameObject.SetActive(show);
                if (!show) continue;
                n++;
                t.Gear = g;
                bool unlocked = g == null || g.IsUnlocked(level);
                t.Name.text = g != null ? g.Name : "Empty";
                string slotOf = g != null ? SlotLabel(g) : "";
                t.Foot.text = !unlocked ? "Lv " + g.UnlockLevel : slotOf;
                t.Group.alpha = unlocked ? 1f : 0.45f;
                t.Sel.OnGlow?.Invoke(t.Sel.Glow);
            }
            _loPoolNote.text = _loKind == GearKind.Item ? "No battle items yet: they come with the in-match hotbar."
                : _loKind == GearKind.Outfit ? "Each outfit is a full set: top, pants and shoes · more come later"
                : "Locked gear unlocks by level · in Training everything is unlocked";
            WireLoadoutNavigation(n);
            UpdateLoadoutDescription(true);
        }

        /// <summary>"Slot 1" / "Slot 2" when this gear is in the loadout ("Equipped" for a one-slot kind).</summary>
        private string SlotLabel(GearData g)
        {
            for (int i = 0; i < Gear.Slots(g.Kind); i++)
                if (_loadout.Get(g.Kind, i) == g.Id) return Gear.Slots(g.Kind) > 1 ? "Slot " + (i + 1) : "Equipped";
            return "";
        }

        private void WireLoadoutNavigation(int tiles)
        {
            // slots: a column, wrapping to Done; right goes into the pool
            var editing = _loSlots.Find(s => s.Kind == _loKind && s.Index == _loSlot);
            for (int i = 0; i < _loSlots.Count; i++)
            {
                var nav = _loSlots[i].Sel.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i > 0 ? _loSlots[i - 1].Sel : _loDone;
                nav.selectOnDown = i < _loSlots.Count - 1 ? _loSlots[i + 1].Sel : _loDone;
                nav.selectOnRight = tiles > 0 ? _loTiles[0].Sel : _loDone;
                nav.selectOnLeft = null;
                _loSlots[i].Sel.navigation = nav;
            }
            // tiles: a grid; left from the first column back to the slot being edited, down from the last row to Done
            for (int i = 0; i < tiles; i++)
            {
                int col = i % PoolColumns;
                var nav = _loTiles[i].Sel.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnLeft = col > 0 ? _loTiles[i - 1].Sel : editing?.Sel;
                nav.selectOnRight = col < PoolColumns - 1 && i + 1 < tiles ? _loTiles[i + 1].Sel : null;
                nav.selectOnUp = i - PoolColumns >= 0 ? _loTiles[i - PoolColumns].Sel : null;
                nav.selectOnDown = i + PoolColumns < tiles ? _loTiles[i + PoolColumns].Sel : _loDone;
                _loTiles[i].Sel.navigation = nav;
            }
            var d = _loDone.navigation;
            d.mode = Navigation.Mode.Explicit;
            d.selectOnUp = tiles > 0 ? _loTiles[Mathf.Max(0, tiles - 1) / PoolColumns * PoolColumns].Sel : _loSlots[_loSlots.Count - 1].Sel;
            d.selectOnLeft = editing?.Sel;
            d.selectOnDown = _loSlots.Count > 0 ? _loSlots[0].Sel : null;
            _loDone.navigation = d;
        }

        /// <summary>Every frame on the screen: the description follows the focused tile or slot.</summary>
        private void UpdateLoadout()
        {
            if (Current != State.Loadout) return;
            UpdateLoadoutDescription(false);
        }

        private void UpdateLoadoutDescription(bool force)
        {
            var es = EventSystem.current;
            var focus = es != null ? es.currentSelectedGameObject : null;
            if (!force && focus == _loLastFocus) return;
            _loLastFocus = focus;
            GearData g = null;
            bool known = false;
            foreach (var t in _loTiles)
                if (t.Sel.gameObject == focus) { g = t.Gear; known = true; break; }
            if (!known)
                foreach (var s in _loSlots)
                    if (s.Sel.gameObject == focus) { g = _loadout.GearAt(s.Kind, s.Index); known = true; break; }
            if (!known) g = _loadout.GearAt(_loKind, _loSlot);

            if (g == null)
            {
                _loDescName.text = "Empty";
                _loDescTags.text = "";
                _loDescBody.text = _loKind == GearKind.Style ? "No second style: the style key does nothing in a match."
                    : "An empty slot.";
                _loDescUnlock.text = "";
                return;
            }
            _loDescName.text = g.Name;
            _loDescTags.text = (Gear.KindSingular(g.Kind) + (g.Tags.Length > 0 ? " · " + string.Join(" · ", g.Tags) : "")).ToUpperInvariant();
            _loDescBody.text = g.Description;
            _loDescUnlock.text = g.IsUnlocked(LoLevel)
                ? (g.UnlockLevel > 1 ? "Unlocked at level " + g.UnlockLevel : "Unlocked from the start")
                : "Locked · unlocks at level " + g.UnlockLevel + " (you're level " + LoLevel + ")";
        }
    }
}
