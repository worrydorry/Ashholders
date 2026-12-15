using System.Collections.Generic;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        static readonly Color Steel = new(.87f, .93f, 1), Flame = new(1, .49f, .19f), Blood = new(1, .27f, .25f);
        readonly List<Visual> visuals = new();
        float hurtFlash;

        enum VisualKind { Ring, Arc, Thrust, Text, Dash, Claw, Fuse, Atlas }
        sealed class Visual
        {
            public VisualKind kind;
            public Vector2 point, heading;
            public float duration, left, radius, spread;
            public Color color;
            public string caption;
            public bool loop;
        }

        void Effect(VisualKind kind, Vector2 point, float duration, Color color, float radius = 0,
            Vector2 heading = default, float spread = 0, string caption = null)
        {
            if (visuals.Count >= 160) visuals.RemoveAt(0);
            visuals.Add(new Visual
            {
                kind = kind, point = point, duration = duration, left = duration, color = color,
                radius = radius, heading = heading, spread = spread, caption = caption
            });
        }

        void AtlasEffect(string id, Vector2 point, float width, float duration, bool loop = false)
        {
            Effect(VisualKind.Atlas, point, duration, Color.white, width, caption: id);
            visuals[^1].loop = loop;
        }

        void DrawEffectFrame(string id, Vector2 position, float width, float frame, float angle = 0, float opacity = 1, float heightScale = 1)
        {
            if (!effectArt.TryGetValue(id, out var entry)) return;
            int[] data = entry.rect;
            int frameIndex = Mathf.Clamp((int)frame, 0, data[4] - 1);
            var point = ScreenAt(position);
            float screenWidth = width * Zoom;
            float screenHeight = screenWidth * data[3] / data[2] * heightScale;
            var matrix = GUI.matrix;
            var previous = GUI.color;
            if (angle != 0) GUIUtility.RotateAroundPivot(angle, point);
            GUI.color = new Color(1, 1, 1, opacity);
            Sprite("effects", new Rect(point.x - screenWidth / 2, point.y - screenHeight / 2, screenWidth, screenHeight),
                new[] { data[0] + frameIndex * data[2], data[1], data[2], data[3] });
            GUI.color = previous;
            GUI.matrix = matrix;
        }

        void UpdateVisuals(float dt)
        {
            hurtFlash = Mathf.Max(0, hurtFlash - dt);
            for (int i = visuals.Count - 1; i >= 0; i--)
                if ((visuals[i].left -= dt) <= 0) visuals.RemoveAt(i);
        }

        void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            var matrix = GUI.matrix;
            var delta = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - thickness / 2, delta.magnitude + 1, thickness), color);
            GUI.matrix = matrix;
        }

        void Curve(Vector2 center, float radius, float angle, float sweep, float thickness, Color color, float height = 1)
        {
            int segments = Mathf.Clamp(Mathf.CeilToInt(radius * Zoom * Mathf.Abs(sweep) / 450), 6, 96);
            Vector2 At(float degrees)
            {
                var offset = Rotate(Vector2.right, degrees) * radius;
                offset.y *= height;
                return ScreenAt(center + offset);
            }
            var previous = At(angle);
            for (int i = 1; i <= segments; i++)
            {
                var next = At(angle + sweep * i / segments);
                Line(previous, next, Mathf.Max(1, thickness * Zoom), color);
                previous = next;
            }
        }

        void PortalArt(Vector2 point)
        {
            float radius = 40 + Mathf.Sin(Time.time * 3.3f) * 4;
            Curve(point, radius, 0, 360, 9, new Color(.55f, .29f, .91f, .36f), 1.35f);
            Curve(point, radius - 2, 0, 360, 5, new Color(.78f, .62f, 1, .9f), 1.35f);
        }

        void DrawVisuals()
        {
            foreach (var visual in visuals)
            {
                var p = ScreenAt(visual.point);
                if (p.x < -400 || p.y < -400 || p.x > Screen.width + 400 || p.y > Screen.height + 400) continue;
                float life = visual.left / visual.duration;
                var color = visual.color;
                color.a *= life;
                float direction = Vector2.SignedAngle(Vector2.right, visual.heading);
                switch (visual.kind)
                {
                    case VisualKind.Atlas:
                        int frames = effectArt[visual.caption].rect[4];
                        float frame = visual.loop ? ((visual.duration - visual.left) * 12) % frames : (1 - life) * frames;
                        DrawEffectFrame(visual.caption, visual.point, visual.radius, frame, opacity: Mathf.Min(1, visual.left * 2.5f));
                        break;
                    case VisualKind.Ring:
                        Curve(visual.point, visual.radius * (1.1f - life * .3f), 0, 360, 12, color);
                        break;
                    case VisualKind.Arc:
                        Curve(visual.point, visual.radius, direction - visual.spread, visual.spread * 2, 9, color);
                        color.a *= .48f;
                        Curve(visual.point, visual.radius * .74f, direction - visual.spread, visual.spread * 2, 18, color);
                        break;
                    case VisualKind.Thrust:
                        Line(p, ScreenAt(visual.point + visual.heading * visual.radius), visual.spread * Zoom, color);
                        break;
                    case VisualKind.Text:
                        var tint = GUI.contentColor;
                        GUI.contentColor = color;
                        GUI.Label(new Rect(p.x - 20, p.y - (1 - life) * 36 * Zoom, 90, 27), visual.caption, text);
                        GUI.contentColor = tint;
                        break;
                    case VisualKind.Dash:
                        Line(p, ScreenAt(visual.point - visual.heading * visual.radius), 18 * Zoom, color);
                        break;
                    case VisualKind.Claw:
                        var side = Vector2.Perpendicular(visual.heading);
                        for (int i = -1; i <= 1; i++)
                            Line(ScreenAt(visual.point + side * (i * 14 - 14) - visual.heading * 28),
                                ScreenAt(visual.point + side * (i * 14 + 8) + visual.heading * 28), 5 * Zoom, color);
                        break;
                    case VisualKind.Fuse:
                        float travel = Mathf.Clamp01((visual.duration - visual.left) / .35f);
                        var bomb = Vector2.Lerp(visual.point, visual.heading, travel) + Vector2.down * Mathf.Sin(travel * Mathf.PI) * 90;
                        var at = ScreenAt(bomb);
                        Fill(new Rect(at.x - 7 * Zoom, at.y - 16 * Zoom, 14 * Zoom, 32 * Zoom), Blood);
                        Fill(new Rect(at.x - 7 * Zoom, at.y - 4 * Zoom, 14 * Zoom, 5 * Zoom), new Color(1, .8f, .43f));
                        if (travel >= 1)
                            for (int i = 0; i < 16; i++) Curve(visual.heading, visual.radius, i * 22.5f, 12, 3, new Color(1, .47f, .2f, .55f - life * .3f));
                        break;
                }
            }
            if (hurtFlash > 0)
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.83f, .06f, .06f, hurtFlash * .72f));
        }
    }
}
