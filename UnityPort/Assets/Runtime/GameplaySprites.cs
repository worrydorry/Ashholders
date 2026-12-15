using System;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        [Serializable] sealed class GameplaySpriteCatalog { public GameplaySprite[] heroes; }
        [Serializable] sealed class GameplaySprite
        {
            public string sheet;
            public float hip;
            public int[] cuts;
            public int[] tops;
            public int[] bottoms;
            public int[] motionRows;
            [NonSerialized] public Texture2D texture;
            [NonSerialized] public Texture2D motion;
        }

        GameplaySprite[] gameplaySprites;
        Material gameplaySpriteMaterial;
        LongbowRig longbowRig;
        Vector2 attackHeading;
        float characterAction;
        int actionHero = -1;
        bool actionMirror;
        bool attackWindup;
        const float ActionLength = .24f;
        const float WindupLength = .12f;
        const int MotionColumns = 4;
        const float WalkFramesPerSecond = 9;

        static int WalkFrame(float elapsed) => Mathf.FloorToInt(elapsed * WalkFramesPerSecond) % MotionColumns;

        static int AttackFrame(int hero, float remaining)
        {
            // Damage and projectiles happen immediately, so start on contact or release.
            int contact = hero == 2 || hero == 4 ? 2 : 1;
            float progress = 1 - Mathf.Clamp01(remaining / ActionLength);
            return Mathf.Min(MotionColumns - 1, contact + Mathf.FloorToInt(progress * (MotionColumns - contact)));
        }

        void LoadGameplaySprites()
        {
            var data = Resources.Load<TextAsset>("Gameplay/poses");
            if (data == null) return;
            gameplaySprites = JsonUtility.FromJson<GameplaySpriteCatalog>(data.text).heroes;
            foreach (var hero in gameplaySprites)
            {
                hero.texture = Resources.Load<Texture2D>("Gameplay/" + hero.sheet);
                hero.motion = Resources.Load<Texture2D>("Gameplay/Animation/" + hero.sheet);
            }
            var shader = Resources.Load<Shader>("Gameplay/GameplaySprite");
            if (shader != null && shader.isSupported)
                gameplaySpriteMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        void CharacterAction(Vector2 heading)
        {
            characterAction = ActionLength;
            actionHero = game.active;
            SetAttackFacing(heading);
        }

        void SetAttackFacing(Vector2 heading)
        {
            attackHeading = heading;
            actionMirror = Mathf.Abs(heading.x) > .05f ? heading.x < 0 : flip;
        }

        void LateUpdate()
        {
            if (game == null || game.active != 4 ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (longbowRig == null)
            {
                var shader = Resources.Load<Shader>("Gameplay/LongbowToon");
                if (shader == null || !shader.isSupported) return;
                longbowRig = new LongbowRig(shader);
            }

            bool dashing = dashTime > 0;
            bool releasing = !dashing && actionHero == 4 && characterAction > 0;
            bool windingUp = !dashing && attackWindup && !releasing;
            float drawAmount = releasing ? -Mathf.Clamp01(characterAction / ActionLength * 1.5f) :
                windingUp ? 1 - Mathf.Clamp01(attackTime / WindupLength) : 0;
            Vector2 heading = releasing || windingUp ? attackHeading : dashing ? dashDirection : facing;
            if (heading.sqrMagnitude < .01f) heading = facing;
            longbowRig.Render(heading, moving || dashing, dashing, drawAmount, Time.deltaTime);
        }

        void OnDestroy() => longbowRig?.Dispose();

        void DrawMotionFrame(GameplaySprite sprite, Vector2 feet, int row, int column, bool mirror)
        {
            var sheet = sprite.motion;
            int top = sprite.motionRows[row], bottom = sprite.motionRows[row + 1];
            float cellWidth = (float)sheet.width / MotionColumns;
            float scale = 181 * Zoom * 3 / (sprite.motionRows[3] - sprite.motionRows[0]);
            float height = (bottom - top) * scale, width = cellWidth * scale;
            var body = new Rect(feet.x - width / 2, feet.y - height, width, height);
            float uvWidth = 1f / MotionColumns;
            var crop = new Rect((column + (mirror ? 1 : 0)) * uvWidth, 1 - (float)bottom / sheet.height,
                mirror ? -uvWidth : uvWidth, (float)(bottom - top) / sheet.height);
            GUI.DrawTextureWithTexCoords(body, sheet, crop, true);
        }

        bool DrawGameplaySprite(int index, Vector2 position, int row, bool mirror, bool active)
        {
            if (gameplaySprites == null || index >= gameplaySprites.Length || gameplaySprites[index].texture == null) return false;
            var sprite = gameplaySprites[index];
            Texture2D sheet = sprite.texture;
            row = Mathf.Clamp(row, 0, 4);
            Vector2 feet = ScreenAt(position + Vector2.up * 85);
            if (active && index == 4 && longbowRig?.Draw(feet, 181 * Zoom) == true) return true;
            bool attacking = active && actionHero == index && characterAction > 0 && dashTime <= 0;
            if (active && sprite.motion != null && sprite.motionRows?.Length == 5 &&
                dashTime <= 0 && (attacking || attackWindup || moving))
            {
                if (attacking)
                    DrawMotionFrame(sprite, feet, 3, AttackFrame(index, characterAction), actionMirror);
                else if (attackWindup)
                    DrawMotionFrame(sprite, feet, 3, (index == 2 || index == 4) && attackTime <= WindupLength / 2 ? 1 : 0, actionMirror);
                else
                {
                    int walkRow = row < 2 ? 0 : row == 2 ? 1 : 2;
                    DrawMotionFrame(sprite, feet, walkRow, WalkFrame(animationTime), mirror);
                }
                return true;
            }
            float sourceX = sprite.cuts[row], sourceY = sprite.tops[row];
            float width = sprite.cuts[row + 1] - sourceX, height = sprite.bottoms[row] - sourceY;
            float phase = active && moving ? animationTime * 22 : 0;
            float action = attacking ? Mathf.Sin(Mathf.Clamp01(characterAction / ActionLength) * Mathf.PI) : 0;
            float dash = active && dashTime > 0 ? 1 : 0;
            float idle = active && !moving ? Mathf.Sin(Time.time * 2.8f) : 0;
            float run = active && moving ? 1 : 0;
            float displayHeight = 181 * Zoom;
            float displayWidth = displayHeight * width / height;
            float bob = Zoom * (run * (2 - Mathf.Cos(phase * 2) * 2) + dash * 4 + action * 4);
            Vector2 anchor = new(feet.x, feet.y - bob);

            float sign = mirror ? -1 : 1;
            float lean = active ? sign * (run * (3.5f + Mathf.Sin(phase) * 1.5f) + dash * 13 + action * 7) : 0;
            float drawnHeight = displayHeight * (1 + idle * .009f + action * .026f - dash * .07f);
            var crop = new Rect(sourceX / sheet.width, 1 - (sourceY + height) / sheet.height, width / sheet.width, height / sheet.height);
            var body = new Rect(anchor.x - displayWidth / 2, anchor.y - drawnHeight, displayWidth, drawnHeight);
            if (active && gameplaySpriteMaterial != null && (run > 0 || action > 0 || dash > 0))
            {
                var draw = new Rect(body.x - displayWidth * .24f, body.y - drawnHeight * .17f,
                    displayWidth * 1.48f, drawnHeight * 1.34f);
                gameplaySpriteMaterial.SetVector("_Crop", new Vector4(crop.x, crop.y, crop.width, crop.height));
                gameplaySpriteMaterial.SetVector("_Motion", new Vector4(Mathf.Sin(phase) * run, 0, sign, lean * Mathf.Deg2Rad));
                gameplaySpriteMaterial.SetVector("_Geometry", new Vector4(body.width / draw.width,
                    body.height / draw.height, body.width / body.height, sprite.hip));
                gameplaySpriteMaterial.SetColor("_Tint", GUI.color);
                Graphics.DrawTexture(draw, sheet, new Rect(0, 0, 1, 1), 0, 0, 0, 0,
                    Color.white, gameplaySpriteMaterial);
            }
            else
            {
                if (mirror) { crop.x += crop.width; crop.width = -crop.width; }
                GUI.DrawTextureWithTexCoords(body, sheet, crop, true);
            }
            return true;
        }
    }
}
