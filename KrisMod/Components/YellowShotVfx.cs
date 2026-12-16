using KrisMod.Modules;
using UnityEngine;

namespace KrisMod.Components
{
    /// <summary>
    /// A YELLOW SOUL shot in flight: a yellow streak that runs from Kris's hand to where the shot
    /// ended, then is gone. The BIG SHOT is the same streak, fatter and longer, with a light and an
    /// upside-down yellow heart riding its head.
    ///
    /// Purely cosmetic and purely local, like <see cref="SoulVisual"/>: every client running
    /// <see cref="SkillStates.YellowSoulFire"/> builds its own from the shared aim. The damage is a
    /// hitscan fired by the owner at the moment of release, so the streak is quick enough that the
    /// hit and the picture of it land together.
    ///
    /// Drawn with a LineRenderer on the canvas material, as the SOUL's tether is: that shader has
    /// to exist for the HUD to draw at all.
    /// </summary>
    public class YellowShotVfx : MonoBehaviour
    {
        private const float SmallSpeed = 220f;
        private const float BigSpeed = 160f;
        private const float SmallLength = 1.6f;
        private const float BigLength = 5f;
        private const float SmallWidth = 0.14f;
        private const float BigWidth = 0.7f;
        /// <summary>Seconds the streak takes to fade once its head arrives.</summary>
        private const float FadeTime = 0.12f;

        private LineRenderer line;
        private Light glow;
        private SoulVisual head;

        private Vector3 from;
        private Vector3 to;
        private float distance;
        private float speed;
        private float length;
        private float travelled;
        private float fadeAge;

        internal static YellowShotVfx Spawn(Vector3 from, Vector3 to, bool big)
        {
            var host = new GameObject(big ? "KrisBigShot" : "KrisYellowShot");
            host.transform.position = from;

            var shot = host.AddComponent<YellowShotVfx>();
            shot.from = from;
            shot.to = to;
            shot.distance = Vector3.Distance(from, to);
            shot.speed = big ? BigSpeed : SmallSpeed;
            shot.length = big ? BigLength : SmallLength;

            Color yellow = KrisAssets.SoulYellow;
            shot.line = host.AddComponent<LineRenderer>();
            shot.line.material = Canvas.GetDefaultCanvasMaterial();
            shot.line.positionCount = 2;
            shot.line.useWorldSpace = true;
            shot.line.numCapVertices = 4;
            shot.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shot.line.receiveShadows = false;
            float width = big ? BigWidth : SmallWidth;
            // Thin at the tail, full at the head, like a bolt.
            shot.line.startWidth = width * 0.35f;
            shot.line.endWidth = width;
            shot.line.startColor = new Color(yellow.r, yellow.g, yellow.b, 0f);
            shot.line.endColor = new Color(1f, 1f, 0.75f, 1f);
            shot.line.SetPosition(0, from);
            shot.line.SetPosition(1, from);

            if (big)
            {
                shot.glow = host.AddComponent<Light>();
                shot.glow.type = LightType.Point;
                shot.glow.color = yellow;
                shot.glow.range = 9f;
                shot.glow.intensity = 6f;
                shot.glow.shadows = LightShadows.None;

                shot.head = SoulVisual.Create(from, 1f, 1.6f, KrisAssets.YellowHeart);
            }

            return shot;
        }

        private void Update()
        {
            if (travelled < distance)
            {
                travelled = Mathf.Min(distance, travelled + speed * Time.deltaTime);
            }
            else
            {
                fadeAge += Time.deltaTime;
                if (fadeAge >= FadeTime)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            Vector3 direction = distance > 0.001f ? (to - from) / distance : Vector3.forward;
            // The tail catches up with the head as it fades, so the streak shrinks into the hit.
            float fade = Mathf.Clamp01(fadeAge / FadeTime);
            float tail = Mathf.Max(0f, travelled - length * (1f - fade));
            Vector3 headPosition = from + direction * travelled;

            line.SetPosition(0, from + direction * tail);
            line.SetPosition(1, headPosition);
            transform.position = headPosition;
            if (glow != null) glow.intensity = 6f * (1f - fade);
            if (head != null) head.transform.position = headPosition;
        }

        private void OnDestroy()
        {
            if (head != null) head.Remove();
        }
    }
}
