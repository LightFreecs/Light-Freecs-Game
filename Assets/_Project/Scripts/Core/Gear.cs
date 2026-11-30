using System;
using System.Collections.Generic;
using System.Text;

namespace LightMMORPG.Core
{
    /// <summary>What a piece of gear is (overhaul T5, docs/OVERHAUL_PLAN.md): which loadout slots it goes in.</summary>
    public enum GearKind : byte { Weapon = 0, Style = 1, Item = 2, Outfit = 3 }

    /// <summary>
    /// One piece of gear in the catalog. Everything but <see cref="Id"/> is display or tuning; the id is what is saved on the
    /// account and sent to the server, so never rename one.
    /// </summary>
    public sealed class GearData
    {
        public string Id;
        public GearKind Kind;
        public string Name;
        /// <summary>A line or two for the LOADOUT screen's description panel.</summary>
        public string Description;
        /// <summary>The level it unlocks at (1 = from the start). Training unlocks everything.</summary>
        public int UnlockLevel = 1;
        /// <summary>Fills an empty slot of its kind when a loadout is validated (only level-1 gear should be a default).</summary>
        public bool IsDefault;
        /// <summary>Short tags for the screen ("Blade", "Blunt", ...).</summary>
        public string[] Tags = Array.Empty<string>();

        // ---- weapons ----
        /// <summary>Weapons: the byte that goes over the wire (<c>PlayerCombat</c>'s weapon SyncVar). Don't renumber.</summary>
        public byte WeaponCode;
        /// <summary>Weapons: held in the right fist and swung with the sword moveset (reach, sword skills). False = bare fists.</summary>
        public bool Blade;
        /// <summary>Weapons: light / technique damage multiplier.</summary>
        public float Damage = 1f;
        /// <summary>Weapons: guard damage multiplier (on top of the style's).</summary>
        public float GuardDamage = 1f;
        /// <summary>Weapons: the blade's model (Resources/Weapons/&lt;Model&gt;.bytes, built in Blender); null = the placeholder blade.
        /// Outfits: the clothes (Resources/Outfits/&lt;Model&gt;.bytes, built in Blender); null = the fighter's own trunks.</summary>
        public string Model;
        /// <summary>Outfits: the pieces it's made of, by their real names (shown on the LOADOUT screen).</summary>
        public string[] Pieces = Array.Empty<string>();

        // ---- styles ----
        /// <summary>Styles: which fighting style it is.</summary>
        public FightingStyle Style;

        // ---- battle items (overhaul T6; used from the hotbar, see ItemBelt) ----
        /// <summary>Items: uses per life (refilled at every respawn).</summary>
        public int Charges;
        /// <summary>Items: seconds after a use before the next one.</summary>
        public float Cooldown;
        /// <summary>Items: the use animation (a <c>TechniquePoses</c> key, keyed in Blender: Technique.&lt;UseMove&gt;).</summary>
        public string UseMove;
        /// <summary>Items: how long the use holds the fighter (planted, no guard, no attacks), in seconds.</summary>
        public float UseTime;
        /// <summary>Items: when the effect lands, seconds into the use (the swallow). Struck before then: it's spilled, the charge lost.</summary>
        public float EffectAt;
        /// <summary>Items: the prop shown in the left hand during the use (Resources/Props/&lt;Prop&gt;.bytes, built in Blender), and when.</summary>
        public string Prop;
        public float PropFrom, PropTo;

        public bool IsUnlocked(int level) => level >= UnlockLevel;
    }

    /// <summary>
    /// The gear catalog (overhaul T5). The owner's T5 scope (2026-11-29): only what already exists (Fists, Sword, T4's four styles,
    /// the default outfit) plus one test piece, the Bokken. T6 built the battle-item system; its one item, the Stamina
    /// Draught, went with stamina (owner, 2026-11-29), so there are no items yet. T7's first outfit: the turtleneck and kung fu
    /// pants; more weapons in T8.
    /// </summary>
    public static class Gear
    {
        public const string Fists = "fists", Sword = "sword", Bokken = "bokken";
        public const string Freestyle = "freestyle", Rushdown = "rushdown", Counter = "counter", Breaker = "breaker";
        public const string DefaultOutfit = "outfit.default", KungFuOutfit = "outfit.kungfu";

        public const byte FistsCode = 0, SwordCode = 1, BokkenCode = 2;

        public static readonly GearData[] All =
        {
            // ---- weapons ----
            new()
            {
                Id = Fists, Kind = GearKind.Weapon, Name = "Fists", WeaponCode = FistsCode, IsDefault = true,
                Description = "Bare hands: fast strings, the barrage, sweep kicks and the axe-handle spike.",
                Tags = new[] { "Unarmed" },
            },
            new()
            {
                Id = Sword, Kind = GearKind.Weapon, Name = "Sword", WeaponCode = SwordCode, IsDefault = true, Blade = true, Damage = 1.1f,
                Description = "Longer reach, +10 % damage, and Heavy charges the sword skills.",
                Tags = new[] { "Blade", "Reach" },
            },
            // the T5 test piece (owner, 2026-11-29: "just make 1 so i can test it")
            new()
            {
                Id = Bokken, Kind = GearKind.Weapon, Name = "Bokken", WeaponCode = BokkenCode, UnlockLevel = 2, Blade = true,
                Damage = 0.85f, GuardDamage = 1.4f, Model = "Bokken",
                Description = "A wooden practice sword. The sword's moves and skills; softer blows (-15 %) that batter the guard (+40 %).",
                Tags = new[] { "Blade", "Blunt", "Guard breaker" },
            },

            // ---- styles (Core/FightingStyles.cs) ----
            StyleGear(Freestyle, FightingStyle.Freestyle, 1, true),
            StyleGear(Rushdown, FightingStyle.Rushdown, 3, false),
            StyleGear(Counter, FightingStyle.Counter, 5, false),
            StyleGear(Breaker, FightingStyle.Breaker, 7, false),

            // ---- battle items (overhaul T6): none since stamina was removed (the Stamina Draught went with it) ----

            // ---- outfits ----
            new()
            {
                Id = DefaultOutfit, Kind = GearKind.Outfit, Name = "Default", IsDefault = true,
                Description = "The fighter's own clothes: training trunks.",
            },
            // overhaul T7's first outfit (owner's reference, 2026-11-29), modelled in Blender (tools/outfit_blender.py)
            new()
            {
                Id = KungFuOutfit, Kind = GearKind.Outfit, Name = "Turtleneck & Kung Fu Pants", Model = "KungFu",
                Pieces = new[] { "Turtleneck", "Kung Fu Pants", "Kung Fu Shoes" },
                Description = "A navy turtleneck, baggy white kung fu pants tied with a black cloth sash, and black kung fu shoes. "
                    + "The sash tails and the loose pant legs swing as you move.",
                Tags = new[] { "Turtleneck", "Kung fu pants", "Kung fu shoes" },
            },
        };

        private static GearData StyleGear(string id, FightingStyle style, int level, bool isDefault)
        {
            var s = FightingStyles.Get(style);
            return new GearData
            {
                Id = id, Kind = GearKind.Style, Name = s.Name, Style = style, UnlockLevel = level, IsDefault = isDefault,
                Description = s.Blurb + " Signature: " + s.Signature + ".",
                Tags = new[] { "Style" },
            };
        }

        private static Dictionary<string, GearData> _byId;

        /// <summary>The gear with this id, or null.</summary>
        public static GearData Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null)
            {
                var d = new Dictionary<string, GearData>(StringComparer.Ordinal);
                foreach (var g in All) d[g.Id] = g;
                _byId = d;
            }
            return _byId.TryGetValue(id, out var r) ? r : null;
        }

        /// <summary>Every piece of this kind, in catalog order.</summary>
        public static IEnumerable<GearData> OfKind(GearKind kind)
        {
            foreach (var g in All)
                if (g.Kind == kind) yield return g;
        }

        /// <summary>The weapon with this wire code (Fists for an unknown one).</summary>
        public static GearData WeaponByCode(byte code)
        {
            foreach (var g in All)
                if (g.Kind == GearKind.Weapon && g.WeaponCode == code) return g;
            return Get(Fists);
        }

        /// <summary>The catalog entry of a fighting style.</summary>
        public static GearData ForStyle(FightingStyle style)
        {
            foreach (var g in All)
                if (g.Kind == GearKind.Style && g.Style == style) return g;
            return Get(Freestyle);
        }

        /// <summary>How many loadout slots a kind has: 2 weapons, 2 styles, 3 items, 1 outfit.</summary>
        public static int Slots(GearKind kind) => kind switch
        {
            GearKind.Weapon => 2,
            GearKind.Style => 2,
            GearKind.Item => 3,
            _ => 1,
        };

        public static string KindName(GearKind kind) => kind switch
        {
            GearKind.Weapon => "Weapons",
            GearKind.Style => "Styles",
            GearKind.Item => "Items",
            _ => "Outfit",
        };

        public static string KindSingular(GearKind kind) => kind switch
        {
            GearKind.Weapon => "Weapon",
            GearKind.Style => "Style",
            GearKind.Item => "Item",
            _ => "Outfit",
        };
    }

    /// <summary>
    /// What a fighter brings into a match (overhaul T5): 2 weapons, 2 styles, 3 battle items and 1 outfit, as gear ids ("" = an
    /// empty slot). Saved on the account (JsonUtility: public fields only) and sent to the server at spawn, which validates it
    /// against the account level (<see cref="Validated"/>). Slot 1 of weapons and styles is what the fighter starts the match with.
    /// </summary>
    [Serializable]
    public sealed class Loadout
    {
        public string[] weapons = { "", "" };
        public string[] styles = { "", "" };
        public string[] items = { "", "", "" };
        public string outfit = "";

        public string[] SlotsOf(GearKind kind) => kind switch
        {
            GearKind.Weapon => weapons,
            GearKind.Style => styles,
            GearKind.Item => items,
            _ => null,
        };

        /// <summary>The id in a slot ("" = empty).</summary>
        public string Get(GearKind kind, int slot)
        {
            if (kind == GearKind.Outfit) return slot == 0 ? outfit ?? "" : "";
            var a = SlotsOf(kind);
            return a != null && slot >= 0 && slot < a.Length ? a[slot] ?? "" : "";
        }

        /// <summary>The gear in a slot, or null when it's empty.</summary>
        public GearData GearAt(GearKind kind, int slot) => Gear.Get(Get(kind, slot));

        public bool Contains(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var k in Kinds)
                for (int i = 0; i < Gear.Slots(k); i++)
                    if (Get(k, i) == id) return true;
            return false;
        }

        /// <summary>A copy with <paramref name="id"/> put in a slot (moved there if it was in another slot of its kind).</summary>
        public Loadout With(GearKind kind, int slot, string id)
        {
            var l = Clone();
            id ??= "";
            if (kind == GearKind.Outfit) { l.outfit = id; return l; }
            var a = l.SlotsOf(kind);
            if (slot < 0 || slot >= a.Length) return l;
            if (id.Length > 0)
                for (int i = 0; i < a.Length; i++)
                    if (a[i] == id) a[i] = a[slot];   // already in another slot: the two swap
            a[slot] = id;
            return l;
        }

        public Loadout Clone() => new()
        {
            weapons = Copy(weapons, 2),
            styles = Copy(styles, 2),
            items = Copy(items, 3),
            outfit = outfit ?? "",
        };

        public static readonly GearKind[] Kinds = { GearKind.Weapon, GearKind.Style, GearKind.Item, GearKind.Outfit };

        /// <summary>The starting loadout: the default gear in every slot it fills (Fists + Sword, Freestyle, the default outfit).</summary>
        public static Loadout Default(int level) => Validated(null, level);

        /// <summary>
        /// The loadout as it may be used at <paramref name="level"/>: per kind, every id that is real gear of that kind, unlocked
        /// and not already in an earlier slot keeps its slot; anything else empties it; then the empty slots are filled with the
        /// kind's default gear (unlocked, not already in). Null = the default loadout. Never returns null.
        /// </summary>
        public static Loadout Validated(Loadout l, int level)
        {
            var r = new Loadout();
            foreach (var kind in Kinds)
            {
                int n = Gear.Slots(kind);
                var picked = new string[n];
                var used = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < n; i++)
                {
                    string id = l?.Get(kind, i) ?? "";
                    var g = Gear.Get(id);
                    picked[i] = g != null && g.Kind == kind && g.IsUnlocked(level) && used.Add(id) ? id : "";
                }
                foreach (var g in Gear.OfKind(kind))
                {
                    if (!g.IsDefault || !g.IsUnlocked(level) || used.Contains(g.Id)) continue;
                    int empty = Array.IndexOf(picked, "");
                    if (empty < 0) break;
                    picked[empty] = g.Id;
                    used.Add(g.Id);
                }
                if (kind == GearKind.Outfit) r.outfit = picked[0];
                else Array.Copy(picked, r.SlotsOf(kind), n);
            }
            return r;
        }

        public bool SameAs(Loadout o)
        {
            if (o == null) return false;
            foreach (var k in Kinds)
                for (int i = 0; i < Gear.Slots(k); i++)
                    if (Get(k, i) != o.Get(k, i)) return false;
            return true;
        }

        /// <summary>
        /// Compact text for the network: "w=fists,sword;s=freestyle,;i=,,;o=outfit.default". Ids are [a-z0-9._] so nothing needs
        /// escaping; <see cref="Decode"/> drops anything else.
        /// </summary>
        public string Encode()
        {
            var sb = new StringBuilder(96);
            sb.Append("w=").Append(string.Join(",", Copy(weapons, 2)));
            sb.Append(";s=").Append(string.Join(",", Copy(styles, 2)));
            sb.Append(";i=").Append(string.Join(",", Copy(items, 3)));
            sb.Append(";o=").Append(outfit ?? "");
            return sb.ToString();
        }

        /// <summary>Reads <see cref="Encode"/>'s text (anything malformed = empty slots; validate it afterwards).</summary>
        public static Loadout Decode(string s)
        {
            var l = new Loadout();
            if (string.IsNullOrEmpty(s) || s.Length > 512) return l;
            foreach (var part in s.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq != 1) continue;
                string[] ids = part.Substring(2).Split(',');
                for (int i = 0; i < ids.Length; i++) if (!CleanId(ids[i])) ids[i] = "";
                switch (part[0])
                {
                    case 'w': l.weapons = Copy(ids, 2); break;
                    case 's': l.styles = Copy(ids, 2); break;
                    case 'i': l.items = Copy(ids, 3); break;
                    case 'o': l.outfit = ids.Length > 0 ? ids[0] : ""; break;
                }
            }
            return l;
        }

        private static bool CleanId(string id)
        {
            if (id == null || id.Length > 32) return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '.' || c == '_')) return false;
            return true;
        }

        private static string[] Copy(string[] a, int n)
        {
            var r = new string[n];
            for (int i = 0; i < n; i++) r[i] = a != null && i < a.Length && a[i] != null ? a[i] : "";
            return r;
        }

        public override string ToString() => Encode();
    }
}
