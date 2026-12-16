using System.Collections.Generic;
using EntityStates;
using KrisMod.Components;
using KrisMod.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace KrisMod.SkillStates
{
    /// <summary>
    /// YELLOW SOUL - the alternate special, after the SOUL of the Spamton NEO fight: the SOUL turns
    /// yellow and shoots. Taking it gives up ACT entirely; the special fires instead.
    ///
    /// As in DELTARUNE, a tap shoots and a hold charges. Pressing the special raises the yellow
    /// SOUL in Kris's hand; letting go fires. Held for <see cref="KrisTuning.BigShotChargeTime"/>
    /// (faster with attack speed) the SOUL flashes and the release is a BIG SHOT instead, which
    /// pierces. Every shot costs TP, paid on the release - a BIG SHOT only charges if the TP for
    /// it is there, and a release without it is a small shot.
    ///
    /// On "Weapon", like the SOUL's aim, so Kris keeps walking while charging. Only the authority
    /// reads the button and decides; what it decides is the <see cref="YellowSoulFire"/> state it
    /// moves to, which carries the choice to every client.
    /// </summary>
    public class YellowSoulCharge : BaseKrisState
    {
        private const float StartScale = 0.55f;
        private const float ChargedScale = 1.05f;
        private const float FlashTime = 0.2f;

        private SoulVisual soul;
        private Transform hand;
        private float chargeTime;
        private bool charged;
        private float chargedAt;
        private bool released;

        public override void OnEnter()
        {
            base.OnEnter();

            chargeTime = KrisTuning.BigShotChargeTime / Mathf.Max(0.1f, attackSpeedStat);
            hand = FindModelChild("HandL");

            // The SOUL's own aim pose: hand at the chest, upper body only so the legs keep walking.
            PlayGesture(KrisAnimations.SoulAim, 0.08f);
            var locomotion = GetComponent<KrisLocomotion>();
            if (locomotion != null) locomotion.Brace(true);

            soul = SoulVisual.Create(HandPosition(), 1f, StartScale, KrisAssets.YellowHeart);
        }

        public override void Update()
        {
            base.Update();
            if (soul == null) return;

            soul.transform.position = HandPosition();

            // Swells as it charges; once charged, it pops bigger for a moment and settles.
            float fill = Mathf.Clamp01(age / chargeTime);
            float scale = Mathf.Lerp(1f, ChargedScale / StartScale, fill * fill);
            if (charged) scale *= 1f + 0.5f * (1f - Mathf.Clamp01((age - chargedAt) / FlashTime));
            soul.transform.localScale = Vector3.one * scale;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();

            Ray aim = GetAimRay();
            StartAimMode(aim, 0.5f, false);

            // A charge that cannot be paid for never completes on the machine that pays. The
            // others cannot see the meter, so they go by time; the shot itself is the authority's call.
            if (!charged && fixedAge >= chargeTime && (!isAuthority || CanAffordBigShot()))
            {
                charged = true;
                chargedAt = age;
                Sounds.PlayAt(Sounds.YellowCharged, gameObject);
                if (KrisAssets.BuffEffect != null)
                {
                    // Local on every client, like the pop.
                    KrisEffects.Spawn(KrisAssets.BuffEffect, new EffectData
                    {
                        origin = HandPosition(),
                        scale = 0.6f,
                        color = KrisAssets.SoulYellow,
                    }, false);
                }
            }

            if (!isAuthority || released) return;

            // Charging stands Kris up out of a sprint, as aiming does.
            if (characterBody != null && characterBody.isSprinting) characterBody.isSprinting = false;

            if (IsKeyDownAuthority()) return;

            released = true;
            Release();
        }

        private bool CanAffordBigShot() => tension != null && tension.CanSpend(KrisTuning.BigShotCost);

        private void Release()
        {
            bool big = charged && tension != null && tension.TrySpend(KrisTuning.BigShotCost);
            if (!big && (tension == null || !tension.TrySpend(KrisTuning.YellowShotCost)))
            {
                // TensionSkillDef checked the small shot's price on the press, and TP only rises
                // between then and now, so this is a meter that went missing.
                Log.Warning("YELLOW SOUL released without the TP for a shot - nothing fired.");
                outer.SetNextStateToMain();
                return;
            }

            outer.SetNextState(new YellowSoulFire { big = big });
        }

        private Vector3 HandPosition() => hand != null ? hand.position : SoulOrigin();

        public override void OnExit()
        {
            if (soul != null) soul.Remove();
            soul = null;

            var locomotion = GetComponent<KrisLocomotion>();
            if (locomotion != null) locomotion.Brace(false);
            ReleaseGesture(0.1f);
            base.OnExit();
        }

        /// <summary>FIGHT cannot cut a charge short; DEFEND and the SOUL can, as they can the SOUL's aim.</summary>
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }

    /// <summary>
    /// The YELLOW SOUL's shot, small or BIG, already paid for by <see cref="YellowSoulCharge"/>.
    ///
    /// The hit is a hitscan from the aim, fired by the authority like Commando's pistol, so the
    /// hits pay TP to the player who owns Kris. The streak from the hand is drawn by every client
    /// (<see cref="YellowShotVfx"/>); <see cref="big"/> is serialized so they all draw the same shot.
    /// </summary>
    public class YellowSoulFire : BaseKrisState
    {
        private const float SmallRadius = 0.4f;
        private const float BigRadius = 1.5f;
        private const float SmallForce = 150f;
        private const float BigForce = 2500f;
        private const float SmallDuration = 0.1f;
        private const float BigDuration = 0.35f;

        /// <summary>A charged BIG SHOT rather than a small one. Set by the charge, sent to every client.</summary>
        public bool big;

        private float duration;

        public override void OnEnter()
        {
            base.OnEnter();

            duration = (big ? BigDuration : SmallDuration) / Mathf.Max(0.1f, attackSpeedStat);

            PlayGesture(KrisAnimations.SoulThrow, 0.03f, KrisAnimations.SoulAim);
            Sounds.PlayAt(big ? Sounds.BigShot : Sounds.YellowShot, gameObject);

            Ray aim = GetAimRay();
            StartAimMode(aim, 1f, false);

            float range = big ? KrisTuning.BigShotRange : KrisTuning.YellowShotRange;
            Transform hand = FindModelChild("HandL");
            Vector3 from = hand != null ? hand.position : SoulOrigin();
            YellowShotVfx.Spawn(from, ShotEnd(aim, range), big);

            if (big && characterBody != null && KrisAssets.BuffEffect != null)
            {
                // A yellow burst at the hand as the BIG SHOT leaves it; local on every client.
                KrisEffects.Spawn(KrisAssets.BuffEffect, new EffectData
                {
                    origin = from,
                    scale = 1.2f,
                    color = KrisAssets.SoulYellow,
                }, false);
            }

            if (isAuthority) Fire(aim, range);
        }

        /// <summary>Where the streak stops: the first thing the shot would stop at, or its full range.</summary>
        private Vector3 ShotEnd(Ray aim, float range)
        {
            // A BIG SHOT goes through enemies, so only the world ends it.
            int mask = big ? LayerIndex.world.mask : LayerIndex.world.mask | LayerIndex.entityPrecise.mask;
            RaycastHit hit;
            if (Util.CharacterRaycast(gameObject, aim, out hit, range, mask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return aim.GetPoint(range);
        }

        private void Fire(Ray aim, float range)
        {
            TeamIndex team = GetTeam();
            var struck = new HashSet<HealthComponent>();

            var attack = new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = aim.origin,
                aimVector = aim.direction,
                minSpread = 0f,
                maxSpread = 0f,
                bulletCount = 1u,
                damage = damageStat * (big ? KrisTuning.BigShotDamage : KrisTuning.YellowShotDamage),
                force = big ? BigForce : SmallForce,
                falloffModel = BulletAttack.FalloffModel.None,
                isCrit = RollCrit(),
                procCoefficient = 1f,
                radius = big ? BigRadius : SmallRadius,
                maxDistance = range,
                smartCollision = true,
                // The world always stops a shot; a small one also stops at the first body it hits.
                stopperMask = big ? (LayerMask)LayerIndex.world.mask
                                  : (LayerMask)(LayerIndex.world.mask | LayerIndex.entityPrecise.mask),
                hitEffectPrefab = KrisAssets.SoulLandEffect,
                damageType = KrisDamage.Of(DamageType.Generic, DamageSource.Special),
                damageColorIndex = DamageColorIndex.Default,
            };

            // The default callback deals the damage; this only counts the enemies it reached, once
            // each, for the TP every hit pays. A BIG SHOT can touch one body through several boxes.
            attack.hitCallback = (BulletAttack bullet, ref BulletAttack.BulletHit hit) =>
            {
                bool result = BulletAttack.DefaultHitCallback(bullet, ref hit);
                HurtBox box = hit.hitHurtBox;
                HealthComponent victim = box != null ? box.healthComponent : null;
                if (victim != null && victim.gameObject != gameObject && victim.body != null &&
                    victim.body.teamComponent != null && victim.body.teamComponent.teamIndex != team)
                {
                    struck.Add(victim);
                }
                return result;
            };

            attack.Fire();
            if (tension != null) tension.AddForHits(struck.Count);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            ReleaseGesture(0.15f);
            base.OnExit();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(big);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            big = reader.ReadBoolean();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }
}
