using LightMMORPG.Cameras;
using LightMMORPG.Combat;
using LightMMORPG.Config;
using LightMMORPG.Core;
using LightMMORPG.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightMMORPG.VFX
{
    /// <summary>
    /// Visual-only combat effects built from primitives + the GameConfig glow materials (nothing here affects gameplay).
    /// Also hooks <see cref="PlayerStats.OnHitFeedback"/> once to play impact flash, hit-stop, recoil and camera shake, and
    /// <see cref="PlayerStats.OnDodge"/> for the dodge's afterimage.
    /// </summary>
    public static class CombatFx
    {
        private static bool _hooked;
        private static bool Headless => Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            PlayerStats.OnHitFeedback += OnHit;
            PlayerStats.OnDodge += OnDodge;
            PlayerStats.OnParry += OnParry;
            PlayerStats.OnCounterHit += OnCounterHit;
            PlayerStats.OnArmor += OnArmor;
            PlayerStats.OnStyleChanged += OnStyleChanged;
            PlayerStats.OnAngleHit += OnAngleHit;
            PlayerStats.OnZoneHit += OnZoneHit;
            PlayerStats.OnDuck += OnDuck;
        }

        private static readonly Color LowGlow = new(0.5f, 0.85f, 1f), OverheadGlow = new(1f, 0.8f, 0.35f), DuckGlow = new(0.7f, 1f, 0.7f);

        /// <summary>
        /// Targeted combat T1: a blow that beat the guard by its height (a low under a standing guard, an overhead over a down
        /// guard): a callout for both, so the mixup reads while the zone reactions are still the old flinches.
        /// </summary>
        private static void OnZoneHit(PlayerStats victim, PlayerStats attacker, Vector3 point, HitZone zone, AttackHeight height, bool wrongGuard)
        {
            if (Headless || !wrongGuard) return;
            bool low = height == AttackHeight.Low;
            string text = low ? "Low" : height == AttackHeight.Overhead ? "Overhead" : null;
            if (text == null) return;
            if ((attacker != null && attacker.IsOwner) || (victim != null && victim.IsOwner))
                AnimeScreenFx.Callout(text, low ? LowGlow : OverheadGlow);
        }

        /// <summary>Targeted combat T1: a head strike passed over a crouch: the croucher sees "Duck", the attacker "Whiff".</summary>
        private static void OnDuck(PlayerStats croucher, PlayerStats attacker, Vector3 point)
        {
            if (Headless || croucher == null) return;
            if (croucher.IsOwner) AnimeScreenFx.Callout("Duck", DuckGlow);
            else if (attacker != null && attacker.IsOwner) AnimeScreenFx.Callout("Whiff", DuckGlow);
        }

        private static readonly Color FlankGlow = new(1f, 0.7f, 0.35f), BackGlow = new(1f, 0.35f, 0.3f);

        /// <summary>
        /// Duel plane D4: a blow from the flank or from behind. A second flash where it landed; for the attacker a callout
        /// ("Flank" / "Back attack"), for the victim theirs ("Flanked" / "From behind") and a small shake.
        /// </summary>
        private static void OnAngleHit(PlayerStats victim, PlayerStats attacker, Vector3 point, HitAngle angle, bool blocked)
        {
            if (Headless || angle == HitAngle.Front) return;
            bool back = angle == HitAngle.Back;
            Color glow = back ? BackGlow : FlankGlow;
            SpawnFlash(point, back ? 1.8f : 1.3f, GameConfig.Load().impactMaterial, 0.18f);
            if (attacker != null && attacker.IsOwner)
                AnimeScreenFx.Callout(back ? "Back attack" : "Flank", glow);
            else if (victim != null && victim.IsOwner)
            {
                AnimeScreenFx.Callout(back ? "From behind" : blocked ? "Guard turned" : "Flanked", glow);
                ThirdPersonCamera.Shake(back ? 0.14f : 0.08f, 0.12f);
            }
        }

        // ---------------- fighting styles (overhaul T4) ----------------

        private static readonly Color ParryGlow = new(0.55f, 0.9f, 1f), CounterGlow = new(1f, 0.85f, 0.3f), ArmorGlow = new(1f, 0.5f, 0.25f),
            DodgeGlow = new(0.75f, 0.95f, 1f);

        /// <summary>
        /// Counter's parry: the parrier deflects (the keyed <c>Technique.parry</c>), the attacker is thrown open (<c>Hit.stagger</c>), both
        /// freeze for a light hit-stop; a bright ring where the blow met the guard; for the fighters in it a callout and a punch-in.
        /// </summary>
        private static void OnParry(PlayerStats parrier, PlayerStats attacker, Vector3 point)
        {
            float stop = CombatMath.HitStopLight;
            var pa = parrier != null ? parrier.GetComponent<PlayerProceduralAnimator>() : null;
            var aa = attacker != null ? attacker.GetComponent<PlayerProceduralAnimator>() : null;
            if (pa != null)
            {
                pa.HitStop(stop);
                pa.PlayTechnique(Characters.TechniquePoses.Get("parry"));
            }
            if (aa != null && attacker != null)
            {
                Vector3 dir = parrier != null ? attacker.transform.position - parrier.transform.position : -attacker.transform.forward;
                aa.HitStop(stop);
                aa.PlayHitReaction(point, dir, 1.2f, true, HitReaction.Stagger);
            }
            if (Headless) return;
            var cfg = GameConfig.Load();
            AttackFx.SpawnSpark(point, true);
            SpawnFlash(point, 1.5f, cfg.auraMaterial, 0.2f);
            bool mine = parrier != null && parrier.IsOwner, theirs = attacker != null && attacker.IsOwner;
            if (mine || theirs)
            {
                AnimeScreenFx.ImpactFrame(0.2f);
                ThirdPersonCamera.Punch(-3f, 0.15f);
                ThirdPersonCamera.Shake(0.15f, 0.15f);
            }
            if (mine) AnimeScreenFx.Callout("Parry", ParryGlow);
            else if (theirs) AnimeScreenFx.Callout("Parried", ParryGlow);
        }

        /// <summary>A counter hit (the blow after a parry, x1.5): a second, golden flash and a callout for the fighters in it.</summary>
        private static void OnCounterHit(PlayerStats victim, PlayerStats attacker, Vector3 point)
        {
            if (Headless) return;
            SpawnFlash(point, 2f, GameConfig.Load().impactMaterial, 0.22f);
            if ((attacker != null && attacker.IsOwner) || (victim != null && victim.IsOwner))
            {
                AnimeScreenFx.Callout("Counter", CounterGlow);
                AnimeScreenFx.ImpactFrame(0.25f);
            }
        }

        /// <summary>Breaker's armor soaked a light blow: no reaction, a dull orange flash on the body and a small shake.</summary>
        private static void OnArmor(PlayerStats armored, PlayerStats attacker, Vector3 point)
        {
            var anim = armored != null ? armored.GetComponent<PlayerProceduralAnimator>() : null;
            if (anim != null) anim.PlayRecoil(attacker != null ? armored.transform.position - attacker.transform.position : -armored.transform.forward, 0.25f);
            if (Headless) return;
            SpawnFlash(point, 1.1f, GameConfig.Load().auraMaterial, 0.18f);
            if (armored != null && armored.IsOwner) { ThirdPersonCamera.Shake(0.08f, 0.1f); AnimeScreenFx.Callout("Armor", ArmorGlow); }
            else if (attacker != null && attacker.IsOwner) { ThirdPersonCamera.Shake(0.05f, 0.08f); AnimeScreenFx.Callout("Armored", ArmorGlow); }
        }

        /// <summary>A fighter changed style: a short flash of aura round them, and their name of it for the player.</summary>
        private static void OnStyleChanged(PlayerStats who, FightingStyle prev, FightingStyle next)
        {
            if (who == null) return;
            // the stance flourish (overhaul T6): the owner played it when it pressed the key; everyone else sees it now
            if (!who.IsOwner && who.TryGetComponent(out PlayerProceduralAnimator anim)) anim.PlayStrike(Characters.TechniquePoses.Get("flourish"));
            if (Headless) return;
            SpawnFlash(who.transform.position + Vector3.up * 1.2f, 2.2f, GameConfig.Load().auraMaterial, 0.25f);
            if (who.IsOwner) AnimeScreenFx.Callout(FightingStyles.Get(next).Name, new Color(1f, 0.85f, 0.5f));
        }

        private static readonly Color DraughtGlow = new(0.45f, 1f, 0.75f);

        /// <summary>A battle item took effect (overhaul T6; the Stamina Draught): a green flash round the drinker, a callout for the player.</summary>
        public static void OnItemUsed(PlayerStats who, Core.GearData item)
        {
            if (Headless || who == null || item == null) return;
            SpawnFlash(who.transform.position + Vector3.up * 1.4f, 2.4f, GameConfig.Load().auraMaterial, 0.3f);
            if (who.IsOwner)
                AnimeScreenFx.Callout(item.Name, DraughtGlow);
        }

        /// <summary>Struck before the swallow: the item is spilled (the charge is lost).</summary>
        public static void OnItemSpilled(PlayerStats who)
        {
            if (Headless || who == null || !who.IsOwner) return;
            AnimeScreenFx.Callout("Spilled", new Color(0.7f, 0.7f, 0.7f));
        }

        /// <summary>
        /// Slipped past a blow in a dash's first moments: a bright afterimage of the dodger, a puff of glow where the blow
        /// would have landed, and for the dodger a whoosh of speed lines.
        /// </summary>
        private static void OnDodge(PlayerStats dodger, PlayerStats attacker, Vector3 point)
        {
            if (Headless || dodger == null) return;
            Afterimage.Spawn(Afterimage.RigOf(dodger), 0.45f, 1.6f);
            SpawnFlash(point, 0.7f, GameConfig.Load().auraMaterial, 0.16f);
            if (dodger.IsOwner)
            {
                AnimeScreenFx.SpeedBurst(0.6f, 0.3f);
                ThirdPersonCamera.Punch(3f, 0.18f);
                AnimeScreenFx.Callout("Dodge", DodgeGlow);   // duel plane D3: a sidestep's (or a dash's) slip, and a counter is on
            }
        }

        private static void OnHit(PlayerStats victim, PlayerStats attacker, Vector3 point, float damage, bool blocked, bool guardBreak, HitKind kind, float impact,
            HitReaction reaction)
        {
            bool big = HitKinds.IsBig(kind, guardBreak);
            // a charged heavy (impact = its charge) hits harder everywhere: longer freeze, bigger shake, a shockwave, and it
            // sends the victim flying
            float charged = kind == HitKind.Heavy ? Mathf.Clamp01(impact) : 0f;
            // the same hit-stop the server holds the victim's body still for (its knockback starts after it)
            float stop = HitKinds.HitStop(kind, impact, guardBreak);
            var victimAnim = victim != null ? victim.GetComponent<PlayerProceduralAnimator>() : null;
            var attackerAnim = attacker != null ? attacker.GetComponent<PlayerProceduralAnimator>() : null;
            if (victimAnim != null)
            {
                victimAnim.HitStop(stop);
                Vector3 dir = attacker != null ? victim.transform.position - attacker.transform.position : -victim.transform.forward;
                victimAnim.PlayRecoil(dir, blocked ? 0.4f + 0.4f * charged : (big ? 1.4f + 0.6f * charged : 0.8f));
                // the body reacts where the fist / foot / blast landed (the server reports the struck spot)
                float react = blocked ? 0.3f : kind == HitKind.Beam ? 1.8f : big ? 1.6f + 0.4f * charged : kind == HitKind.Blast ? 1.2f : 1f;
                victimAnim.PlayHitReaction(point, dir, react, big && !blocked, reaction);
                if (kind == HitKind.Heavy && !blocked) victimAnim.PlayLaunch(dir, charged);
            }
            if (attackerAnim != null && kind != HitKind.Blast && kind != HitKind.Beam) attackerAnim.HitStop(stop);

            bool localVictim = victim != null && victim.IsOwner;
            bool localAttacker = attacker != null && attacker.IsOwner;
            if (localVictim) ThirdPersonCamera.Shake(big ? 0.35f + 0.35f * charged : 0.16f, big ? 0.3f + 0.25f * charged : 0.15f);
            else if (localAttacker) ThirdPersonCamera.Shake(big ? 0.18f + 0.22f * charged : 0.07f, 0.12f + 0.12f * charged);
            // anime impact: the camera punches in, a white impact frame, speed lines burst out from the blow
            if ((localVictim || localAttacker) && !blocked)
            {
                if (big)
                {
                    ThirdPersonCamera.Punch(-(4f + 6f * charged), 0.22f + 0.15f * charged);
                    AnimeScreenFx.ImpactFrame(0.22f + 0.28f * charged);
                    AnimeScreenFx.SpeedBurst(0.55f + 0.45f * charged, 0.3f + 0.2f * charged);
                }
                else ThirdPersonCamera.Punch(-1.2f, 0.1f);
            }

            var cfg = GameConfig.Load();
            bool melee = HitKinds.IsMelee(kind);
            if (melee && !blocked) AttackFx.SpawnSpark(point, big);   // yellow spark burst (Attack Bench)
            else SpawnFlash(point, big ? 1.6f : (blocked ? 0.6f : 0.9f), blocked ? cfg.auraMaterial : cfg.impactMaterial, big ? 0.22f : 0.14f);
            // the shockwave of a charged heavy: a bright burst that grows with the charge
            if (charged > 0.2f) SpawnFlash(point, 1.2f + 2.4f * charged, blocked ? cfg.auraMaterial : cfg.impactMaterial, 0.18f + 0.14f * charged);
        }

        /// <summary>
        /// Two blows met (overhaul T3, <c>PlayerCombat</c>'s clash): both fighters freeze for the clash's hit-stop and bounce off (the
        /// keyed <c>Hit.clash</c>, turned away from each other), sparks and a flash where the blows met; for the fighters in it, the
        /// white impact frame, a punch-in and a shake (big: heavy on heavy, longer and brighter, like DBZ 0:04.20).
        /// </summary>
        public static void PlayClash(PlayerStats a, PlayerStats b, Vector3 point, bool big)
        {
            float stop = big ? Core.CombatConstants.ClashStopBig : Core.CombatConstants.ClashStop;
            foreach (var (self, other) in new[] { (a, b), (b, a) })
            {
                if (self == null) continue;
                var anim = self.GetComponent<PlayerProceduralAnimator>();
                if (anim == null) continue;
                Vector3 dir = other != null ? self.transform.position - other.transform.position : -self.transform.forward;
                anim.HitStop(stop);
                anim.PlayHitReaction(point, dir, 1f, big, HitReaction.Clash);
            }
            if (Headless) return;
            var cfg = GameConfig.Load();
            AttackFx.SpawnSpark(point, true);
            SpawnFlash(point, big ? 2.4f : 1.3f, cfg.impactMaterial, big ? 0.3f : 0.18f);
            if (big) SpawnFlash(point, 3.4f, cfg.auraMaterial, 0.35f);
            bool local = (a != null && a.IsOwner) || (b != null && b.IsOwner);
            if (local)
            {
                AnimeScreenFx.ImpactFrame(big ? 0.45f : 0.2f);
                AnimeScreenFx.SpeedBurst(big ? 0.8f : 0.45f, big ? 0.35f : 0.2f);
                ThirdPersonCamera.Punch(-(big ? 7f : 3f), big ? 0.3f : 0.15f);
                ThirdPersonCamera.Shake(big ? 0.4f : 0.18f, big ? 0.35f : 0.15f);
            }
            else ThirdPersonCamera.ShakeNear(point, big ? 0.2f : 0.08f, 0.2f);
        }

        /// <summary>Expanding/fading sphere flash.</summary>
        public static void SpawnFlash(Vector3 position, float size, Material mat, float life)
        {
            if (Headless) return;
            var go = MakeGlow(PrimitiveType.Sphere, "ImpactFlash", mat != null ? mat : GameConfig.Load().impactMaterial);
            go.transform.position = position;
            go.AddComponent<FxFlash>().Init(size, life);
        }

        public static void SpawnBlastVisual(PlayerCombat shooter, Vector3 origin, Vector3 dir, float speed, float life, float radius)
        {
            if (Headless) return;
            var go = MakeGlow(PrimitiveType.Sphere, "BlastVisual", GameConfig.Load().projectileMaterial);
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * radius * 2.4f;
            go.AddComponent<ProjectileVisual>().Init(shooter != null ? shooter.transform : null, dir, speed, life, radius);
        }

        public static void SpawnBeamVisual(Vector3 origin, Vector3 dir, float length, float charge01)
        {
            if (Headless) return;
            var cfg = GameConfig.Load();
            var go = MakeGlow(PrimitiveType.Cylinder, "BeamVisual", cfg.beamMaterial);
            var core = MakeGlow(PrimitiveType.Cylinder, "Core", cfg.impactMaterial);
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = new Vector3(0.45f, 1f, 0.45f);
            float width = Mathf.Lerp(0.7f, 1.8f, charge01);
            go.transform.SetPositionAndRotation(origin + dir * (length * 0.5f), Quaternion.FromToRotation(Vector3.up, dir));
            go.transform.localScale = new Vector3(width, length * 0.5f, width);
            go.AddComponent<BeamVisual>().Init(width, length, 0.4f);
            SpawnFlash(origin + dir * length, width * 1.6f, cfg.impactMaterial, 0.35f);
            ThirdPersonCamera.ShakeNear(origin, 0.12f + 0.15f * charge01, 0.3f);
        }

        public static GameObject MakeGlow(PrimitiveType type, string name, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }
    }

    public sealed class FxFlash : MonoBehaviour
    {
        private float _size, _life, _t;

        public void Init(float size, float life)
        {
            _size = size;
            _life = Mathf.Max(0.01f, life);
            transform.localScale = Vector3.one * size * 0.3f;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float k = _t / _life;
            if (k >= 1f) { Destroy(gameObject); return; }
            // pop out fast, then shrink away
            float s = k < 0.3f ? Mathf.Lerp(0.3f, 1f, k / 0.3f) : Mathf.Lerp(1f, 0f, (k - 0.3f) / 0.7f);
            transform.localScale = Vector3.one * _size * s;
        }
    }

    /// <summary>Client visual copy of an Energy Blast. Stops on the first world/player collider (not the shooter).</summary>
    public sealed class ProjectileVisual : MonoBehaviour
    {
        private Transform _shooter;
        private Vector3 _dir;
        private float _speed, _life, _radius;

        public void Init(Transform shooter, Vector3 dir, float speed, float life, float radius)
        {
            _shooter = shooter;
            _dir = dir.normalized;
            _speed = speed;
            _life = life;
            _radius = radius;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float step = _speed * dt;
            var hits = Physics.SphereCastAll(transform.position, _radius, _dir, step, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 bestPoint = default;
            foreach (var h in hits)
            {
                if (_shooter != null && h.collider.transform.IsChildOf(_shooter)) continue;
                if (h.distance < best) { best = h.distance; bestPoint = h.distance > 0f ? h.point : transform.position; }
            }
            if (best < float.MaxValue)
            {
                CombatFx.SpawnFlash(bestPoint, 0.9f, GameConfig.Load().projectileMaterial, 0.15f);
                Destroy(gameObject);
                return;
            }
            transform.position += _dir * step;
            _life -= dt;
            if (_life <= 0f) Destroy(gameObject);
        }
    }

    /// <summary>Beam cylinder that flares then thins out over its lifetime.</summary>
    public sealed class BeamVisual : MonoBehaviour
    {
        private float _width, _halfLength, _life, _t;

        public void Init(float width, float length, float life)
        {
            _width = width;
            _halfLength = length * 0.5f;
            _life = life;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float k = _t / _life;
            if (k >= 1f) { Destroy(gameObject); return; }
            float w = _width * (k < 0.15f ? Mathf.Lerp(0.4f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 0.05f, (k - 0.15f) / 0.85f));
            w *= 1f + Mathf.Sin(Time.time * 70f) * 0.06f;
            transform.localScale = new Vector3(w, _halfLength, w);
        }
    }

    /// <summary>Growing glow ball in front of the chest while the Charged Beam is held.</summary>
    public sealed class BeamChargeVisual : MonoBehaviour
    {
        private PlayerCombat _owner;
        private Transform _follow;
        private bool _active;
        private float _start;
        private float _maxCharge = 1.5f;

        public static BeamChargeVisual Create(PlayerCombat owner)
        {
            var cfg = GameConfig.Load();
            var go = CombatFx.MakeGlow(PrimitiveType.Sphere, "BeamCharge", cfg.beamMaterial);
            var v = go.AddComponent<BeamChargeVisual>();
            v._owner = owner;
            var gfx = owner.transform.Find("Graphics");
            v._follow = gfx != null ? gfx : owner.transform;
            if (cfg.chargedBeam != null && cfg.chargedBeam.maxChargeTime > 0f) v._maxCharge = cfg.chargedBeam.maxChargeTime;
            go.SetActive(false);
            return v;
        }

        public void Begin()
        {
            _active = true;
            _start = Time.time;
            gameObject.SetActive(!Application.isBatchMode);
        }

        public void End()
        {
            _active = false;
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!_active || _owner == null || _follow == null) { End(); if (_owner == null) Destroy(gameObject); return; }
            float c = Mathf.Clamp01((Time.time - _start) / _maxCharge);
            float pulse = 1f + Mathf.Sin(Time.time * (c >= 1f ? 40f : 18f)) * 0.12f;
            transform.position = _follow.position + Vector3.up * 1.35f + _follow.forward * 0.85f;
            transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.95f, c) * pulse;
        }
    }
}
