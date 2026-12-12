using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    internal sealed class BelfryBossVisuals
    {
        internal enum ChargeFrame { Anticipation, Crouch, Launch, Extend, Contact, Gather, Brake, Recover }
        internal enum KnellFrame { Anticipation, Windup, ChestOpening, FirstToll, Recoil, SecondToll, FollowThrough, Settle }
        internal enum LeapFrame { Anticipation, ThighRupture, DeepCrouch }

        private const float LeapPaintedHeight = 700f;

        private static readonly Color Flesh = new(0.52f, 0.13f, 0.22f);
        private static readonly Color Shadow = new(0.27f, 0.08f, 0.16f);
        private static readonly Color Bone = new(0.93f, 0.68f, 0.54f);
        private static readonly Color Blood = new(1f, 0.19f, 0.31f);
        private readonly List<Object> graphics = new();
        private readonly Transform root, rig;
        private readonly SpriteRenderer[] claws = new SpriteRenderer[4];
        private readonly SpriteRenderer[] spikes = new SpriteRenderer[5];
        private readonly SpriteRenderer[] waves = new SpriteRenderer[2];
        private readonly SpriteRenderer torso, forearm, skull, bell, heart, marker, markerCore, rearLeg, frontLeg;
        private readonly Transform bodyPose;
        private readonly SpriteRenderer fan, charge, knell;
        private readonly Sprite[] chargeFrames, knellFrames;
        private readonly SpriteRenderer phaseOneLeap, phaseTwoLeap;
        private readonly Sprite[] phaseOneLeapFrames, phaseTwoLeapFrames;
        private readonly float fanScale;
        private readonly LineRenderer tether;
        private readonly float height;
        private float lastX;

        internal BelfryBossVisuals(Transform parent, float height)
        {
            root = parent;
            lastX = parent.position.x;
            this.height = height;
            rig = new GameObject("Силуэт Звонаря").transform;
            rig.SetParent(root, false);
            var limb = Shape(new(0.14f, 0f), new(0.89f, 0f), new(0.77f, 0.35f),
                new(0.94f, 0.75f), new(0.71f, 1f), new(0.16f, 0.94f), new(0f, 0.53f), new(0.22f, 0.29f));
            var chest = Shape(new(0.20f, 0f), new(0.78f, 0.04f), new(0.91f, 0.37f), new(1f, 0.75f),
                new(0.79f, 0.96f), new(0.39f, 1f), new(0.14f, 0.88f), new(0f, 0.63f), new(0.14f, 0.32f));
            var head = Shape(new(0.22f, 0.11f), new(0.59f, 0f), new(0.86f, 0.19f), new(0.98f, 0.53f),
                new(0.80f, 0.89f), new(0.51f, 1f), new(0.19f, 0.83f), new(0.04f, 0.46f));
            var bellShape = Shape(new(0f, 0.12f), new(0.24f, 0.42f), new(0.32f, 0.82f),
                new(0.46f, 1f), new(0.67f, 0.90f), new(0.73f, 0.45f), new(1f, 0.12f), new(0.64f, 0f), new(0.34f, 0f));
            var blade = Shape(new(0.09f, 0.38f), new(1f, 0f), new(0.73f, 0.62f), new(0.17f, 1f), new(0f, 0.68f));
            var tooth = Shape(new(0f, 0f), new(0.21f, 0.63f), new(0.64f, 1f), new(0.73f, 0.48f), new(1f, 0f));
            var bar = Shape(Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

            var bodySprite = Resources.Load<Sprite>("BelfryBoss/Body");
            var fanSprite = Resources.Load<Sprite>("BelfryBoss/FanArm");
            if (bodySprite && fanSprite)
            {
                bodyPose = new GameObject("Поза Звонаря").transform;
                bodyPose.SetParent(rig, false);
                // The painted height excludes the transparent padding above the hood and below the feet.
                float bodyScale = height * bodySprite.pixelsPerUnit / 1460f;
                torso = Piece("Тело", bodySprite, bodyPose, Vector2.zero, Vector2.one * bodyScale, Color.white, 20);
                fanScale = height * 0.64f * fanSprite.pixelsPerUnit / fanSprite.pivot.x;
                fan = Piece("Рука-веер", fanSprite, bodyPose, new(0.01f * height, 0.87f * height),
                    Vector2.one * fanScale, Color.white, 19);
                BindSpriteTexture(torso);
                BindSpriteTexture(fan);
                fan.enabled = false;
            }
            else
            {
                rearLeg = Piece("Дальняя нога", limb, rig, new(-0.74f, height * 0.22f), new(0.95f, height * 0.44f), Shadow, 15, -7f);
                frontLeg = Piece("Передняя нога", limb, rig, new(0.48f, height * 0.235f), new(1.13f, height * 0.47f), Flesh, 18, 8f);
                Piece("Спина", chest, rig, new(-0.35f, height * 0.57f), new(3f, height * 0.52f), Shadow, 16, -14f);
                torso = Piece("Грудная клетка", chest, rig, new(0.03f, height * 0.59f), new(2.42f, height * 0.45f), Flesh, 18);
                for (int i = 0; i < 5; i++)
                {
                    Piece("Ребро", blade, rig, new(0.29f, height * (0.50f + i * 0.043f)),
                        new(1.09f + i * 0.09f, height * 0.038f), Color.Lerp(Flesh, Bone, 0.43f), 19, -10f);
                    Piece("Позвонок", tooth, rig, new(-1.45f + i * 0.11f, height * (0.52f + i * 0.067f)),
                        new(0.55f, height * 0.14f), Shadow, 16, 57f);
                }
                skull = Piece("Расколотый череп", head, rig, new(0.49f, height * 0.88f),
                    new(1.28f, height * 0.24f), Color.Lerp(Flesh, Bone, 0.45f), 20);
                forearm = Piece("Рука", limb, rig, new(1.0f, height * 0.48f), new(1.05f, height * 0.46f), Flesh, 20);
                for (int i = 0; i < claws.Length; i++)
                    claws[i] = Piece("Костяное лезвие", blade, rig, Vector2.zero, new(1.7f, 0.28f), Bone, 21);
            }
            chargeFrames = Resources.LoadAll<Sprite>("BelfryBoss/Phase1Dash");
            if (chargeFrames.Length == (int)ChargeFrame.Recover + 1)
                charge = CreateAttackRenderer("Рывок Звонаря", chargeFrames, 460f);

            knellFrames = Resources.LoadAll<Sprite>("BelfryBoss/Phase2Knell");
            if (knellFrames.Length == (int)KnellFrame.Settle + 1)
                knell = CreateAttackRenderer("Набат Звонаря", knellFrames, 420f);

            phaseOneLeapFrames = Resources.LoadAll<Sprite>("BelfryBoss/Phase1Jump");
            if (phaseOneLeapFrames.Length == (int)LeapFrame.DeepCrouch + 1)
                phaseOneLeap = CreateAttackRenderer("Прыжок Звонаря — стадия 1", phaseOneLeapFrames, LeapPaintedHeight);

            phaseTwoLeapFrames = Resources.LoadAll<Sprite>("BelfryBoss/Phase2Jump");
            if (phaseTwoLeapFrames.Length == (int)LeapFrame.DeepCrouch + 1)
                phaseTwoLeap = CreateAttackRenderer("Прыжок Звонаря — стадия 2", phaseTwoLeapFrames, LeapPaintedHeight);

            Transform fleshRoot = bodyPose ? bodyPose : rig;
            float bellX = bodyPose ? height * 0.17f : 0.45f;
            bell = Piece("Колокол", bellShape, fleshRoot, new(bellX, height * 0.86f), new(1.48f, height * 0.25f), Bone, 21, -14f);
            heart = Piece("Сердце", head, fleshRoot, new(0.5f, height * 0.58f), new(0.88f, height * 0.14f), Blood, 21);

            marker = Piece("Граница атаки", bar, root, Vector2.zero, Vector2.one, Blood, 25);
            markerCore = Piece("Зона атаки", bar, root, Vector2.zero, Vector2.one, Blood, 24);
            for (int i = 0; i < spikes.Length; i++)
                spikes[i] = Piece("Шип", tooth, root, Vector2.zero, new(0.55f, 2.4f), Blood, 25, (i - 2) * 7f);
            for (int i = 0; i < waves.Length; i++)
                waves[i] = Piece("Кровавая волна", tooth, root, Vector2.zero, Vector2.one, Blood, 25);

            tether = new GameObject("Жила").AddComponent<LineRenderer>();
            tether.transform.SetParent(root, false);
            tether.positionCount = 3;
            tether.sortingOrder = 25;
            tether.textureMode = LineTextureMode.Stretch;
            tether.numCapVertices = 2;
            var material = new Material(Shader.Find("Sprites/Default"));
            graphics.Add(material);
            tether.sharedMaterial = material;
        }

        internal void Pose(float facing, float scaleY, bool sweeping, float pose, bool phaseTwo, bool flash,
            bool transforming, float sincePhase, bool windup, bool knell, bool planted)
        {
            rig.localScale = new Vector3(facing * Mathf.Lerp(1.32f, 1f, scaleY), scaleY, 1f);
            Color bodyColor = bodyPose ? Color.white : Flesh;
            float pulse = transforming ? Mathf.PingPong(sincePhase * 5f, 1f) : 0f;
            torso.color = flash ? Bone : Color.Lerp(bodyColor, Blood, pulse);
            bell.enabled = phaseTwo && (!transforming || sincePhase >= 0.5f);
            bell.transform.localRotation = Quaternion.Euler(0f, 0f, -14f + (knell && windup ? Mathf.Sin(pose * 20f) * 18f : 0f));
            heart.enabled = (knell && windup) || transforming;
            heart.transform.localScale = new Vector3(0.88f, height * (0.13f + Mathf.PingPong(pose * 6f, 1f) * 0.065f), 1f);

            if (bodyPose) return;

            float stride = Mathf.Abs(root.position.x - lastX) > 0.001f ? Mathf.Sin(root.position.x * 3.1f) * 13f : 0f;
            lastX = root.position.x;
            rearLeg.transform.localRotation = Quaternion.Euler(0f, 0f, -7f + stride);
            frontLeg.transform.localRotation = Quaternion.Euler(0f, 0f, 8f - stride);
            skull.enabled = !bell.enabled;

            forearm.transform.localPosition = new Vector3(1f, height * (planted ? 0.19f : 0.48f), 0f);
            float armAngle = sweeping ? Mathf.Lerp(34f, 122f, pose) : planted ? -21f : scaleY < 0.5f ? 31f : -13f;
            forearm.transform.localRotation = Quaternion.Euler(0f, 0f, armAngle);
            for (int i = 0; i < claws.Length; i++)
            {
                var claw = claws[i];
                claw.enabled = sweeping;
                if (!sweeping) continue;
                float angle = armAngle - 98f + i * 13f;
                Vector2 direction = new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                claw.transform.localPosition = (Vector2)forearm.transform.localPosition + direction * 1.48f;
                claw.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                claw.transform.localScale = new Vector3(1.28f + pose * 1.1f, 0.26f, 1f);
            }
        }

        internal void PoseAttack(ChargeFrame? chargeFrame, KnellFrame? knellFrame, LeapFrame? leapFrame,
            bool phaseTwo, float facing, bool flash)
        {
            bool charging = PoseAttackFrame(charge, chargeFrames, (int?)chargeFrame, facing, flash);
            bool tolling = PoseAttackFrame(knell, knellFrames, (int?)knellFrame, facing, flash);
            bool phaseOneLeaping = PoseAttackFrame(phaseOneLeap, phaseOneLeapFrames, phaseTwo ? null : (int?)leapFrame, facing, flash);
            bool phaseTwoLeaping = PoseAttackFrame(phaseTwoLeap, phaseTwoLeapFrames, phaseTwo ? (int?)leapFrame : null, facing, flash);
            bool showRig = !charging && !tolling && !phaseOneLeaping && !phaseTwoLeaping;
            if (rig.gameObject.activeSelf != showRig) rig.gameObject.SetActive(showRig);
        }

        private static bool PoseAttackFrame(SpriteRenderer renderer, Sprite[] frames, int? frame, float facing, bool flash)
        {
            if (!renderer) return false;

            bool visible = frame.HasValue;
            if (renderer.enabled != visible) renderer.enabled = visible;
            if (frame is not int index) return false;

            renderer.sprite = frames[index];
            renderer.flipX = facing < 0f;
            renderer.color = flash ? Bone : Color.white;
            return true;
        }

        internal void PoseSweep(float? beat, int hitCount)
        {
            if (!fan) return;

            const float drawnBackAngle = -12f;
            const float hitAngle = 137f;
            float angle = drawnBackAngle;
            float drawn = 0f;
            float swing = 0f;
            if (beat is float time)
            {
                float lastHit = hitCount - 1;
                if (time < 0f)
                {
                    drawn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.9f, -0.75f, time));
                    swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.36f, 0f, time));
                    angle = Mathf.Lerp(Mathf.Lerp(30f, drawnBackAngle, drawn), hitAngle, swing);
                }
                else if (time < lastHit)
                {
                    float betweenHits = time - Mathf.Floor(time);
                    swing = betweenHits < 0.62f
                        ? Mathf.SmoothStep(1f, 0f, betweenHits / 0.62f)
                        : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, betweenHits));
                    drawn = 1f;
                    angle = Mathf.Lerp(drawnBackAngle, hitAngle, swing);
                }
                else
                {
                    float retract = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lastHit, lastHit + 1.5f, time));
                    drawn = 1f - retract;
                    swing = drawn;
                    angle = Mathf.Lerp(hitAngle, 60f, retract);
                }
            }

            bodyPose.localRotation = Quaternion.Euler(0f, 0f, -drawn * Mathf.Lerp(5f, 9f, swing));
            fan.enabled = drawn > 0f;
            if (!fan.enabled) return;

            fan.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            float reach = fanScale * Mathf.Lerp(0.12f, 1f, drawn) * Mathf.Lerp(1f, 1.14f, swing);
            fan.transform.localScale = new Vector3(reach, reach, 1f);
            Color tint = torso.color;
            tint.a = drawn;
            fan.color = tint;
        }

        internal void Absorb(float elapsed)
        {
            float pulse = (0.55f + Mathf.Sin(elapsed * 17f) * 0.42f) *
                Mathf.InverseLerp(0.35f, 1.35f, elapsed) * (1f - Mathf.InverseLerp(2.1f, 2.45f, elapsed));
            heart.enabled = true;
            heart.color = Color.Lerp(Flesh, Blood, pulse);
            heart.transform.localScale = new Vector3(0.64f + pulse * 0.64f, height * (0.09f + pulse * 0.08f), 1f);
            torso.color = Color.Lerp(torso.color, Blood, pulse * 0.65f);
        }

        internal void Marker(bool visible, Vector2 position, float radius, float progress)
        {
            marker.enabled = markerCore.enabled = visible;
            if (!visible) return;
            marker.transform.position = position + Vector2.up * 0.05f;
            marker.transform.localScale = new Vector3(radius * 2f, 0.10f, 1f);
            markerCore.transform.position = position + Vector2.up * 0.13f;
            markerCore.transform.localScale = new Vector3(radius * 2f, 0.16f, 1f);
            markerCore.color = new Color(Blood.r, Blood.g, Blood.b, 0.28f + progress * 0.54f);
        }

        internal void Wave(int index, bool visible, Vector2 ground, float height)
        {
            var wave = waves[index];
            wave.enabled = visible;
            if (!visible) return;
            wave.transform.position = ground + Vector2.up * (height * 0.5f);
            wave.transform.localScale = new Vector3(1f, height, 1f);
        }

        internal void Spikes(bool visible, Vector2 ground)
        {
            for (int i = 0; i < spikes.Length; i++)
            {
                spikes[i].enabled = visible;
                if (visible) spikes[i].transform.position = ground + new Vector2((i - 2) * 0.52f, 1.2f - Mathf.Abs(i - 2) * 0.15f);
            }
        }

        internal void Tether(bool visible, Vector2 hand, Vector2 end, bool attached)
        {
            tether.enabled = visible;
            if (!visible) return;
            tether.startColor = tether.endColor = attached ? Blood : new Color(1f, 0.29f, 0.36f, 0.55f);
            tether.startWidth = tether.endWidth = attached ? 0.13f : 0.065f;
            tether.SetPosition(0, hand);
            tether.SetPosition(1, (hand + end) * 0.5f - Vector2.up * 0.15f);
            tether.SetPosition(2, end);
        }

        internal void Dispose()
        {
            foreach (var graphic in graphics)
                Object.Destroy(graphic);
        }

        private SpriteRenderer CreateAttackRenderer(string name, Sprite[] frames, float paintedHeight)
        {
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            // Attack sprites share a floor pivot and include their own pose and transparent padding.
            float scale = height * frames[0].pixelsPerUnit / paintedHeight;
            var renderer = Piece(name, frames[0], root, Vector2.zero, Vector2.one * scale, Color.white, 20);
            BindSpriteTexture(renderer);
            renderer.enabled = false;
            return renderer;
        }

        private SpriteRenderer Piece(string name, Sprite sprite, Transform parent, Vector2 position,
            Vector2 size, Color color, int order, float angle = 0f)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localPosition = position;
            renderer.transform.localScale = new Vector3(size.x, size.y, 1f);
            renderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.color = color;
            return renderer;
        }

        private void BindSpriteTexture(SpriteRenderer renderer)
        {
            // Otherwise the URP 2D batcher can draw both layers with the same texture.
            var material = new Material(renderer.sharedMaterial) { mainTexture = renderer.sprite.texture };
            graphics.Add(material);
            renderer.sharedMaterial = material;
        }

        private Sprite Shape(params Vector2[] outline)
        {
            const int size = 28;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                bool inside = false;
                for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                {
                    Vector2 a = outline[i], b = outline[j];
                    if ((a.y > point.y) != (b.y > point.y) &&
                        point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                        inside = !inside;
                }
                if (inside) pixels[y * size + x] = new Color32(255, 255, 255, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size,
                0, SpriteMeshType.FullRect);
            graphics.Add(sprite);
            graphics.Add(texture);
            return sprite;
        }
    }
}

