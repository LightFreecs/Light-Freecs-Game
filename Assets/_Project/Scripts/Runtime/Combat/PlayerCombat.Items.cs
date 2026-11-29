using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightMMORPG.Characters;
using LightMMORPG.Core;
using LightMMORPG.Input;
using LightMMORPG.VFX;
using UnityEngine;

namespace LightMMORPG.Combat
{
    /// <summary>
    /// The in-match quick inventory (overhaul T6, docs/OVERHAUL_PLAN.md; the rest of PlayerCombat is in PlayerCombat.cs / .Movement.cs /
    /// .Techniques.cs / .Styles.cs). The hotbar is the loadout (<see cref="PlayerStats.Loadout"/>): weapons 1 / 2, styles 1 / 2, items 1-3.
    /// <list type="bullet">
    /// <item>Inputs: X or the mouse wheel = the other weapon, V = the other style, 4 / 5 / 6 = the items; gamepad Select tap = the other
    /// weapon, Select held = a radial picked with the right stick (styles and items), let go to use; touch: the hotbar buttons.</item>
    /// <item>Weapon swap = a <see cref="Hotbar.DrawTime"/> draw: no attacks, no guard (you're open); not mid-attack or stunned.</item>
    /// <item>Style swap: <see cref="FightingStyles.SwitchCooldown"/> (4 s) between swaps, a stance flourish (Technique.flourish) that holds
    /// attacks for <see cref="Hotbar.FlourishLock"/>.</item>
    /// <item>Items (<see cref="ItemBelt"/>): charges per life and a cooldown each; the use plants the fighter for the item's UseTime with
    /// no guard, its effect lands at EffectAt (the swallow); struck before then, it's spilled (the charge is gone).</item>
    /// </list>
    /// Everything is decided on the server; the owner predicts it (cooldowns, charges, the draw) and is corrected when refused.
    /// </summary>
    public sealed partial class PlayerCombat
    {
        // ---- owner ----
        private readonly ItemBelt _beltLocal = new();
        private float _drawUntilLocal = -10f, _quickPressAt = -10f, _itemUseEnd = -10f;
        private bool _quickHeld;
        private int _itemUseSlot = -1;
        // ---- server ----
        private readonly ItemBelt _belt = new();
        /// <summary>Items' charges left this life (<see cref="ItemBelt.Pack"/>), set by the server.</summary>
        private readonly SyncVar<int> _itemCharges = new(0, new SyncTypeSettings(0f));
        private bool _itemPending;
        private int _itemSlot;
        private double _itemAt;

        /// <summary>Owner: the gamepad radial is open (Select held).</summary>
        public bool RadialOpen { get; private set; }
        /// <summary>Owner: the radial entry the right stick points at (0 / 1 = style 1 / 2, 2-4 = item 1-3), -1 = none (letting go does nothing).</summary>
        public int RadialChoice { get; private set; } = -1;

        private void InitHotbar() => _itemCharges.OnChange += OnItemChargesChanged;

        /// <summary>Owner, at client start: the charges the server already set.</summary>
        private void StartHotbarClient() => SyncBelt(_itemCharges.Value);

        // ---------------- HUD queries (owner) ----------------

        /// <summary>The weapon in hand as the HUD shows it (the owner's prediction).</summary>
        public GearData WeaponInHand => ShownWeapon;
        /// <summary>The weapon draw still running, 1 (just swapped) to 0.</summary>
        public float Draw01 => Mathf.Clamp01((_drawUntilLocal - Time.time) / Hotbar.DrawTime);
        /// <summary>The style swap's cooldown, 1 (just swapped) to 0 (ready).</summary>
        public float StyleCooldown01 => Mathf.Clamp01((_styleReadyLocal - Time.time) / FightingStyles.SwitchCooldown);
        /// <summary>Charges left in an item slot (the owner's prediction; the server's number elsewhere).</summary>
        public int ItemCharges(int slot) => IsOwner ? _beltLocal.Charges(slot) : ItemBelt.Unpack(_itemCharges.Value, slot);
        /// <summary>An item slot's cooldown, 1 (just used) to 0 (ready).</summary>
        public float ItemCooldown01(int slot) => _beltLocal.Cooldown01(slot, Time.time);
        /// <summary>The item in this slot is being used right now.</summary>
        public bool ItemInUse(int slot) => _itemUseSlot == slot;

        /// <summary>The radial's entry <paramref name="i"/> sits this way from its centre (clockwise from the top, 72 deg apart).</summary>
        public static Vector2 RadialDir(int i)
        {
            float a = i * (360f / Hotbar.RadialEntries) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        private static int RadialIndex(Vector2 stick)
        {
            float a = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;
            if (a < 0f) a += 360f;
            return Mathf.RoundToInt(a / (360f / Hotbar.RadialEntries)) % Hotbar.RadialEntries;
        }

        // ---------------- owner input ----------------

        /// <summary>Owner, every frame (before the attack inputs): the hotbar's keys, the gamepad radial, an item in use.</summary>
        private void UpdateHotbar(float now, bool canAct)
        {
            UpdateItemUseOwner(now, canAct);
            UpdateQuickMenu(now, canAct);
            if (_input.Pressed(GameAction.Sword) || _input.Pressed(GameAction.NextWeapon)) TrySwapWeapon(now, canAct);
            if (_input.Pressed(GameAction.Style)) TrySwapStyle(_stats.NextStyle(), now, canAct);
            if (_input.Pressed(GameAction.Item1)) TryUseItem(0, now, canAct);
            if (_input.Pressed(GameAction.Item2)) TryUseItem(1, now, canAct);
            if (_input.Pressed(GameAction.Item3)) TryUseItem(2, now, canAct);
        }

        /// <summary>Gamepad Select: a tap swaps the weapon; held past <see cref="Hotbar.RadialHold"/> it opens the radial until let go.</summary>
        private void UpdateQuickMenu(float now, bool canAct)
        {
            if (PlayerInputReader.MenuOpen) { _quickHeld = false; CloseRadial(); return; }
            if (_input.Pressed(GameAction.QuickMenu)) { _quickPressAt = now; _quickHeld = true; }
            if (!_quickHeld) return;
            if (!_input.Held(GameAction.QuickMenu))
            {
                _quickHeld = false;
                if (RadialOpen)
                {
                    int pick = RadialChoice;
                    CloseRadial();
                    if (pick >= 0) UseRadial(pick, now, canAct);
                }
                else TrySwapWeapon(now, canAct);
                return;
            }
            if (!RadialOpen && now - _quickPressAt >= Hotbar.RadialHold)
            {
                RadialOpen = true;
                RadialChoice = -1;
                PlayerInputReader.StickLookBlocked = true;   // the right stick picks instead of looking
            }
            if (RadialOpen)
            {
                Vector2 s = GameInputBindings.StickLook.ReadValue<Vector2>();
                if (s.magnitude >= Hotbar.RadialDeadzone) RadialChoice = RadialIndex(s);
            }
        }

        private void CloseRadial()
        {
            if (!RadialOpen) return;
            RadialOpen = false;
            RadialChoice = -1;
            PlayerInputReader.StickLookBlocked = false;
        }

        private void UseRadial(int entry, float now, bool canAct)
        {
            if (entry < 2)
            {
                var g = _stats.Loadout.GearAt(GearKind.Style, entry);
                if (g != null) TrySwapStyle(g.Style, now, canAct);
            }
            else TryUseItem(entry - 2, now, canAct);
        }

        /// <summary>Owner: a blow of ours is still on its way (a light's swing, a heavy's release), so nothing may be swapped in.</summary>
        private bool AttackingLocal(float now) =>
            now < _nextLightLocal || (_heavyReadyLocal > now && now < _heavyReadyLocal - _heavyCdDurLocal + 0.6f);

        /// <summary>The owner may start a hotbar action now: able to act, nothing wound up, nothing of ours on its way, not planted.</summary>
        private bool HotbarFree(float now, bool canAct) =>
            canAct && !_heavyCharging && !_beamCharging && !_barrageLocal && now >= _busyUntilLocal && now >= _motor.OwnerFrozenUntil
            && _itemUseSlot < 0 && !AttackingLocal(now);

        /// <summary>Owner: the other weapon (the loadout's; training: the next of all), drawn for <see cref="Hotbar.DrawTime"/>.</summary>
        private void TrySwapWeapon(float now, bool canAct)
        {
            if (!HotbarFree(now, canAct)) return;
            var next = _stats.NextWeapon(Gear.WeaponByCode(_weaponLocal));
            if (next == null || next.WeaponCode == _weaponLocal) return;
            _weaponLocal = next.WeaponCode;
            _weaponSwapAt = now;
            ShowWeapon(_weaponLocal);
            _drawUntilLocal = now + Hotbar.DrawTime;
            _busyUntilLocal = Mathf.Max(_busyUntilLocal, _drawUntilLocal);
            _motor.OwnerOpenUntil = Mathf.Max(_motor.OwnerOpenUntil, _drawUntilLocal);   // drawing: no guard
            _lightBufferedAt = _heavyBufferedAt = -10f;
            CmdSetWeapon(_weaponLocal);
        }

        /// <summary>Owner: switch to a style (4 s cooldown), playing the stance flourish at once.</summary>
        private void TrySwapStyle(FightingStyle style, float now, bool canAct)
        {
            if (style == _stats.FightingStyle || now < _styleReadyLocal || !HotbarFree(now, canAct)) return;
            _styleReadyLocal = now + FightingStyles.SwitchCooldown;
            _busyUntilLocal = Mathf.Max(_busyUntilLocal, now + Hotbar.FlourishLock);
            _lightBufferedAt = _heavyBufferedAt = -10f;
            if (_anim != null) _anim.PlayStrike(TechniquePoses.Get("flourish"));
            _stats.CmdSetStyle((byte)style);
        }

        /// <summary>Owner: use the item in a slot (a charge left, off cooldown, free to act): planted and open while it's used.</summary>
        private void TryUseItem(int slot, float now, bool canAct)
        {
            var l = _stats.Loadout;
            var g = l.GearAt(GearKind.Item, slot);
            if (g == null || !HotbarFree(now, canAct) || !_beltLocal.TryUse(l, slot, now)) return;
            _itemUseSlot = slot;
            _itemUseEnd = now + g.UseTime;
            _busyUntilLocal = Mathf.Max(_busyUntilLocal, _itemUseEnd);
            _motor.OwnerFrozenUntil = Mathf.Max(_motor.OwnerFrozenUntil, _itemUseEnd);
            _motor.OwnerOpenUntil = Mathf.Max(_motor.OwnerOpenUntil, _itemUseEnd);
            _lightBufferedAt = _heavyBufferedAt = -10f;
            PlayItemUse(g);
            CmdUseItem((byte)slot);
        }

        /// <summary>Owner: the item in use ends, or is knocked out of the hands by a blow (the server spills it too).</summary>
        private void UpdateItemUseOwner(float now, bool canAct)
        {
            if (_itemUseSlot < 0) return;
            if (!canAct) { EndItemUseLocal(now); PropVisual.For(this).Hide(); return; }
            if (now >= _itemUseEnd) _itemUseSlot = -1;
        }

        private void EndItemUseLocal(float now)
        {
            _itemUseSlot = -1;
            _busyUntilLocal = Mathf.Min(_busyUntilLocal, now);
            _motor.OwnerFrozenUntil = Mathf.Min(_motor.OwnerFrozenUntil, now);
            _motor.OwnerOpenUntil = Mathf.Min(_motor.OwnerOpenUntil, now);
        }

        /// <summary>Every machine: the use animation and the prop in the left hand.</summary>
        private void PlayItemUse(GearData g)
        {
            if (_anim != null) _anim.PlayTechnique(TechniquePoses.Get(g.UseMove));
            if (!string.IsNullOrEmpty(g.Prop)) PropVisual.For(this).Show(g.Prop, Time.time + g.PropFrom, Time.time + g.PropTo);
        }

        /// <summary>Owner: the server's item charges changed: a respawn refills them (cooldowns cleared); otherwise take its word.</summary>
        private void OnItemChargesChanged(int prev, int next, bool asServer) => SyncBelt(next);

        /// <summary>
        /// Owner: take the server's charges (idempotent, so it may run on both the host's server and client callbacks, and at client
        /// start for a value that was already synced).
        /// </summary>
        private void SyncBelt(int packed)
        {
            if (!IsOwner) return;
            for (int i = 0; i < ItemBelt.Slots; i++)
            {
                int server = ItemBelt.Unpack(packed, i), mine = _beltLocal.Charges(i);
                if (server != mine) _beltLocal.Set(i, server, clearCooldown: server > mine);
            }
        }

        private void OnDisableHotbar()
        {
            if (IsOwner) PlayerInputReader.StickLookBlocked = false;
            RadialOpen = false;
        }

        // ---------------- server ----------------

        /// <summary>Server: nothing of this fighter's hotbar is running (a weapon draw, a flourish, an item in use) and no move holds it.</summary>
        public bool ServerHotbarFree => Now >= _serverBusyUntil && !_itemPending && !ServerStrikeIncoming && !_serverHeavyCharging
                                        && !_serverBeamCharging;

        /// <summary>Server: a new life (spawn, respawn, a new loadout): every item's charges back, no cooldowns, nothing in use.</summary>
        [Server]
        public void ServerResetItems()
        {
            _belt.Reset(_stats.Loadout);
            _itemPending = false;
            _itemCharges.Value = _belt.Pack();
        }

        /// <summary>Server: the style changed from the hotbar: attacks wait for the flourish.</summary>
        [Server]
        public void ServerStyleSwapped() => _serverBusyUntil = System.Math.Max(_serverBusyUntil, Now + Hotbar.FlourishLock * 0.8f);

        /// <summary>Server: a style swap was refused: the owner's cooldown is cleared.</summary>
        [Server]
        public void ServerStyleRefused()
        {
            if (Owner.IsValid) TargetStyleRefused(Owner);
        }

        [ServerRpc] private void CmdUseItem(byte slot) => ServerUseItem(slot);

        /// <summary>
        /// Server: use the item in a loadout slot. Refused (the owner is told) without the item, a charge, the cooldown done, or when the
        /// fighter can't act or has something running. The effect lands at the item's EffectAt (<see cref="ServerItemTick"/>).
        /// </summary>
        [Server]
        public bool ServerUseItem(int slot)
        {
            var l = _stats.Loadout;
            var g = l.GearAt(GearKind.Item, slot);
            bool ok = g != null && _stats.ServerAllows(g) && _stats.ServerCanAct() && ServerHotbarFree && _belt.TryUse(l, slot, Now, 0.2);
            if (!ok)
            {
                if (Owner.IsValid) TargetItemRefused(Owner, (byte)Mathf.Clamp(slot, 0, 255), _belt.Charges(slot));
                return false;
            }
            _itemPending = true;
            _itemSlot = slot;
            _itemAt = Now + g.EffectAt;
            _serverBusyUntil = System.Math.Max(_serverBusyUntil, Now + g.UseTime * 0.8f);
            _itemCharges.Value = _belt.Pack();
            Debug.Log("[Combat] " + _stats.DisplayName + " uses " + g.Name + " (" + _belt.Charges(slot) + " left)");
            RpcUseItem((byte)slot);
            return true;
        }

        /// <summary>Server tick: the item in use takes effect at its swallow, or is spilled when the fighter is struck (stunned) first.</summary>
        private void ServerItemTick()
        {
            if (!_stats.ServerCanAct())
            {
                _itemPending = false;
                _serverBusyUntil = Now;
                Debug.Log("[Combat] " + _stats.DisplayName + " spilled the item (struck)");
                RpcItemSpilled();
                return;
            }
            if (Now < _itemAt) return;
            _itemPending = false;
            var g = _stats.Loadout.GearAt(GearKind.Item, _itemSlot);
            if (g == null) return;
            if (g.StaminaRestore > 0f) _motor.ServerRestoreStamina(g.StaminaRestore);
            RpcItemTookEffect((byte)_itemSlot);
        }

        /// <summary>
        /// Server: the weapon-swap rules (overhaul T6) on top of T5's loadout check: not while a blow of ours is on its way, winding up,
        /// stunned or held by a move; the draw then holds attacks for <see cref="Hotbar.DrawTime"/>.
        /// </summary>
        private bool ServerCanDraw() => _stats.ServerCanAct() && ServerHotbarFree;

        // ---------------- owner-targeted answers ----------------

        /// <summary>The server refused our weapon swap: back to what it says is in hand.</summary>
        [TargetRpc]
        private void TargetWeaponRefused(NetworkConnection conn, byte code)
        {
            _weaponLocal = code;
            _weaponSwapAt = -10f;
            _drawUntilLocal = -10f;
            ShowWeapon(code);
        }

        [TargetRpc]
        private void TargetStyleRefused(NetworkConnection conn) => _styleReadyLocal = 0f;

        [TargetRpc]
        private void TargetItemRefused(NetworkConnection conn, byte slot, int charges)
        {
            _beltLocal.Set(slot, charges, clearCooldown: true);
            if (_itemUseSlot == slot)
            {
                EndItemUseLocal(Time.time);
                PropVisual.For(this).Hide();
            }
        }

        // ---------------- observers ----------------

        /// <summary>Everyone else: this fighter started using an item.</summary>
        [ObserversRpc(ExcludeOwner = true)]
        private void RpcUseItem(byte slot)
        {
            if (IsOwner) return;
            var g = _stats.Loadout.GearAt(GearKind.Item, slot);
            if (g != null) PlayItemUse(g);
        }

        /// <summary>Everyone: the item took effect (a flash; the player's callout).</summary>
        [ObserversRpc]
        private void RpcItemTookEffect(byte slot)
        {
            var g = _stats.Loadout.GearAt(GearKind.Item, slot);
            if (g != null) CombatFx.OnItemUsed(_stats, g);
        }

        /// <summary>Everyone: struck before the swallow: the prop is gone, the player told.</summary>
        [ObserversRpc]
        private void RpcItemSpilled()
        {
            PropVisual.For(this).Hide();
            CombatFx.OnItemSpilled(_stats);
        }
    }
}
