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
    /// ORANGE SOUL - the alternate secondary, after the SOUL of the Flowery fight: the SOUL turns
    /// orange, the colour of bravery, and Kris stops holding their ground and charges instead.
    /// Taking it gives up DEFEND.
    ///
    /// Held, it winds up: Kris plants behind the shield and the orange SOUL swells on their chest.
    /// Released, <see cref="OrangeSoulDash"/> carries them from
    /// <see cref="KrisTuning.OrangeDashMinDistance"/> on a tap to
    /// <see cref="KrisTuning.OrangeDashMaxDistance"/> fully charged. The TP is paid on the
    /// release, like the YELLOW SOUL's shots.
    ///
    /// On the "Body" machine, both halves: the wind-up because standing still is easiest with
    /// GenericCharacterMain away from the motor, the dash because it drives the motor (on
    /// "Weapon" it would fight GenericCharacterMain for the velocity). Only the authority reads
    /// the button; the distance it decides travels to every client in the dash state.
    /// </summary>
    public class OrangeSoulCharge : BaseKrisState
    {
        private const float StartScale = 0.5f;
        private const float ChargedScale = 1.1f;
        private const float FlashTime = 0.2f;

        private SoulVisual soul;
        private Transform chest;
        private float chargeTime;
        private bool charged;
        private float chargedAt;
        private bool released;
        private bool dashing;

        public override void OnEnter()
        {
            base.OnEnter();

            chargeTime = KrisTuning.OrangeChargeTime / Mathf.Max(0.1f, attackSpeedStat);

            // DEFEND's pose: planted, shield up front, ready to go.
            PlayPose(KrisAnimations.Defend, 0.08f);

            chest = FindModelChild("Chest");
            soul = SoulVisual.Create(ChestPosition(), 1f, StartScale, KrisAssets.OrangeHeart);

            if (isAuthority && characterBody != null && characterBody.isSprinting) characterBody.isSprinting = false;
        }

        public override void Update()
        {
            base.Update();
            if (soul == null) return;

            soul.transform.position = ChestPosition();

            // Swells as it charges; once full, it pops bigger for a moment and settles.
            float fill = Mathf.Clamp01(age / chargeTime);
            float scale = Mathf.Lerp(1f, ChargedScale / StartScale, fill * fill);
            if (charged) scale *= 1f + 0.5f * (1f - Mathf.Clamp01((age - chargedAt) / FlashTime));
            soul.transform.localScale = Vector3.one * scale;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();

            if (!charged && fixedAge >= chargeTime)
            {
                charged = true;
                chargedAt = age;
                Sounds.PlayAt(Sounds.YellowCharged, gameObject);
                if (KrisAssets.BuffEffect != null)
                {
                    // Local on every client: each one times the charge the same.
                    KrisEffects.Spawn(KrisAssets.BuffEffect, new EffectData
                    {
                        origin = ChestPosition(),
                        scale = 0.6f,
                        color = KrisAssets.SoulOrange,
                    }, false);
                }
            }

            if (!isAuthority || released) return;

            // Planted while winding up. Airborne, gravity keeps its say, so a charge in the air
            // does not hang Kris there; on the ground, nothing slides.
            if (characterMotor != null && characterMotor.isGrounded)
            {
                characterMotor.velocity = new Vector3(0f, characterMotor.velocity.y, 0f);
            }
            TrackFacing(GetAimRay().direction);

            if (IsKeyDownAuthority()) return;

            released = true;
            Release();
        }

        private void Release()
        {
            if (tension == null || !tension.TrySpend(KrisTuning.OrangeChargeCost))
            {
                // TensionSkillDef checked the price on the press, and TP only rises between then
                // and now, so this is a meter that went missing.
                Log.Warning("ORANGE SOUL released without the TP for a dash - nothing happened.");
                outer.SetNextStateToMain();
                return;
            }

            float fill = Mathf.Clamp01(fixedAge / chargeTime);
            Vector3 aim = GetAimRay().direction;
            var flat = new Vector3(aim.x, 0f, aim.z);
            if (flat.sqrMagnitude < 0.001f && characterDirection != null) flat = characterDirection.forward;

            dashing = true;
            outer.SetNextState(new OrangeSoulDash
            {
                direction = flat.normalized,
                distance = Mathf.Lerp(KrisTuning.OrangeDashMinDistance, KrisTuning.OrangeDashMaxDistance, fill),
            });
        }

        private Vector3 ChestPosition() => chest != null ? chest.position : SoulOrigin();

        public override void OnExit()
        {
            if (soul != null)
            {
                // Into the chest - at once if the dash follows, which brings its own heart.
                if (dashing) soul.Remove();
                else soul.Absorb(chest, 0.12f);
                soul = null;
            }

            ReleasePose();
            base.OnExit();
        }

        /// <summary>Only the SOUL and ACT cut a wind-up short.</summary>
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }

    /// <summary>
    /// The ORANGE SOUL's dash, already paid for by <see cref="OrangeSoulCharge"/>: Kris goes
    /// shield-first along <see cref="direction"/> for <see cref="distance"/> at
    /// <see cref="KrisTuning.OrangeDashSpeed"/>, so a longer charge is a longer dash, not a faster
    /// one. Everything the shield meets is struck once, and Kris goes on through it.
    /// </summary>
    public class OrangeSoulDash : BaseKrisState
    {
        /// <summary>How much of the dash's speed is kept when it ends, so Kris skids out of it rather than stops dead.</summary>
        private const float ExitSpeedFraction = 0.3f;

        private const float HeartScale = 1.1f;
        private const float PushForce = 1500f;

        /// <summary>The way Kris dashes, flat. Decided by the authority, sent to every client.</summary>
        public Vector3 direction;

        /// <summary>How far, in meters - the charge's doing. Sent to every client.</summary>
        public float distance;

        private float duration;
        private OverlapAttack attack;
        private readonly List<HurtBox> hits = new List<HurtBox>();
        private SoulVisual soul;
        private Transform chest;

        public override void OnEnter()
        {
            base.OnEnter();

            duration = distance / Mathf.Max(1f, KrisTuning.OrangeDashSpeed);

            PlayPose(KrisAnimations.Defend, 0.05f);
            Sounds.PlayAt(Sounds.UtilityPull, gameObject);
            LockFacing(direction);

            chest = FindModelChild("Chest");
            soul = SoulVisual.Create(ChestPosition(), 1f, HeartScale, KrisAssets.OrangeHeart);

            if (!isAuthority) return;

            attack = InitMeleeOverlap(KrisTuning.OrangeChargeDamage, KrisAssets.SlashHitEffect,
                                      GetModelTransform(), KrisSlash.HitBoxGroupName);
            attack.procCoefficient = 1f;
            attack.pushAwayForce = PushForce;
            attack.forceVector = direction * PushForce;
            attack.damageType = KrisDamage.Of(DamageType.Generic, DamageSource.Secondary);
        }

        public override void Update()
        {
            base.Update();
            if (soul != null) soul.transform.position = ChestPosition();
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();

            if (!isAuthority) return;

            if (characterMotor != null)
            {
                // Flat and fast, but gravity keeps its say: dashing off a ledge falls.
                float speed = KrisTuning.OrangeDashSpeed;
                characterMotor.velocity = new Vector3(direction.x * speed, characterMotor.velocity.y, direction.z * speed);
            }
            LockFacing(direction);

            // One OverlapAttack for the whole dash: it strikes each body once, however many
            // ticks the shield spends inside it.
            if (attack != null)
            {
                hits.Clear();
                if (attack.Fire(hits) && tension != null) tension.AddForHits(hits.Count);
            }

            if (fixedAge >= duration) outer.SetNextStateToMain();
        }

        private Vector3 ChestPosition() => chest != null ? chest.position : SoulOrigin();

        public override void OnExit()
        {
            if (soul != null)
            {
                // Back into the chest, outliving the state so the end of the dash does not blink it away.
                soul.Absorb(chest, 0.12f);
                soul = null;
            }

            if (isAuthority && characterMotor != null && fixedAge >= duration)
            {
                float speed = KrisTuning.OrangeDashSpeed * ExitSpeedFraction;
                characterMotor.velocity = new Vector3(direction.x * speed, characterMotor.velocity.y, direction.z * speed);
            }

            ReleasePose();
            base.OnExit();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(direction);
            writer.Write(distance);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            direction = reader.ReadVector3();
            distance = reader.ReadSingle();
        }

        /// <summary>Only the SOUL and ACT cut a dash short, as they do the SOUL's pull.</summary>
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
