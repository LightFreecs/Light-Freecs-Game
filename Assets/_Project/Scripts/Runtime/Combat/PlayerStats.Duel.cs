using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace LightMMORPG.Combat
{
    /// <summary>
    /// The duel link (duel plane plan D1, docs/DUEL_PLANE_PLAN.md). Two fighters who trade a blow are linked 1v1: the camera
    /// goes side-on to the line through them and their movement runs along it. The server owns the link (<see cref="DuelPartnerObject"/>,
    /// synced on both): it starts when a blow lands on someone or meets their guard (hitting someone else moves the duel to them),
    /// and ends on a KO, when the pair is over <see cref="DuelBreakRange"/> apart for <see cref="DuelBreakTime"/>, or after
    /// <see cref="DuelIdleTime"/> with no blow while over <see cref="DuelIdleRange"/> apart. The owner predicts the start the moment
    /// its own attack goes out (<see cref="OwnerPredictDuel"/>), so the camera doesn't wait for the round trip.
    /// </summary>
    public sealed partial class PlayerStats
    {
        public const float DuelBreakRange = 20f, DuelBreakTime = 2f, DuelIdleTime = 4f, DuelIdleRange = 8f;
        /// <summary>How long an unconfirmed owner prediction holds (a blow that whiffs never links).</summary>
        public const float DuelPredictTime = 1f;

        /// <summary>The fighter this one is dueling (server-owned), or null.</summary>
        public readonly SyncVar<NetworkObject> DuelPartnerObject = new(null, new SyncTypeSettings(0f));

        private PlayerStats _predictedPartner;
        private float _predictedUntil;
        private double _duelLastBlow, _duelFarSince = -1.0;

        /// <summary>The synced duel partner, or null.</summary>
        public PlayerStats DuelPartner
        {
            get
            {
                var o = DuelPartnerObject.Value;
                return o != null ? o.GetComponent<PlayerStats>() : null;
            }
        }

        /// <summary>
        /// Who this fighter is dueling right now as its own machine sees it: the owner's fresh prediction, else the synced partner;
        /// null when either side is down or gone. The side camera, the motor's axis and the attack aim all use this.
        /// </summary>
        public PlayerStats DuelOpponent
        {
            get
            {
                if (IsDown.Value) return null;
                PlayerStats p = Time.time < _predictedUntil ? _predictedPartner : null;
                if (!DuelUsable(p)) p = DuelPartner;
                return DuelUsable(p) ? p : null;
            }
        }

        public bool InDuel => DuelOpponent != null;

        private static bool DuelUsable(PlayerStats p) => p != null && p.isActiveAndEnabled && p.IsSpawned && !p.IsDown.Value;

        /// <summary>Owner: an attack of ours just went out at <paramref name="target"/>; frame the duel now, the server confirms on contact.</summary>
        public void OwnerPredictDuel(PlayerStats target)
        {
            if (target == null || target == this || target.IsDown.Value) return;
            _predictedPartner = target;
            _predictedUntil = Time.time + DuelPredictTime;
        }

        // ---------------- server ----------------

        /// <summary>Server: <paramref name="attacker"/>'s blow landed on this fighter or met its guard: link the pair (1v1, moves any old duel).</summary>
        [Server]
        private void ServerDuelLink(PlayerStats attacker)
        {
            if (attacker == null || attacker == this || !attacker.IsSpawned) return;
            double now = Time.timeAsDouble;
            if (DuelPartner == attacker && attacker.DuelPartner == this)
            {
                _duelLastBlow = attacker._duelLastBlow = now;
                return;
            }
            ServerDuelEnd();
            attacker.ServerDuelEnd();
            DuelPartnerObject.Value = attacker.NetworkObject;
            attacker.DuelPartnerObject.Value = NetworkObject;
            _duelLastBlow = attacker._duelLastBlow = now;
            _duelFarSince = attacker._duelFarSince = -1.0;
            Debug.Log("[Duel] " + attacker.DisplayName + " vs " + DisplayName);
        }

        /// <summary>Server: a blow between the pair that didn't land (a dodge) still keeps the duel alive.</summary>
        [Server]
        private void ServerDuelRefresh(PlayerStats attacker)
        {
            if (attacker != null && DuelPartner == attacker) _duelLastBlow = attacker._duelLastBlow = Time.timeAsDouble;
        }

        /// <summary>Server: end this fighter's duel (both sides).</summary>
        [Server]
        private void ServerDuelEnd()
        {
            var p = DuelPartner;
            if (DuelPartnerObject.Value != null) DuelPartnerObject.Value = null;
            if (p != null && p.DuelPartner == this) p.DuelPartnerObject.Value = null;
            if (p != null) Debug.Log("[Duel] ended: " + DisplayName + " / " + p.DisplayName);
        }

        /// <summary>Server, every tick: the end rules (gone, too far for too long, idle and apart).</summary>
        private void ServerDuelTick()
        {
            if (DuelPartnerObject.Value == null) return;
            var p = DuelPartner;
            if (p == null || !p.IsSpawned || p.DuelPartner != this)
            {
                DuelPartnerObject.Value = null;
                return;
            }
            double now = Time.timeAsDouble;
            float d = Vector3.Distance(transform.position, p.transform.position);
            if (d > DuelBreakRange)
            {
                if (_duelFarSince < 0.0) _duelFarSince = now;
                else if (now - _duelFarSince >= DuelBreakTime) { ServerDuelEnd(); return; }
            }
            else _duelFarSince = -1.0;
            if (d > DuelIdleRange && now - _duelLastBlow > DuelIdleTime) ServerDuelEnd();
        }
    }
}
