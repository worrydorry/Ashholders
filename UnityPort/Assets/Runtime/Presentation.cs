using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        readonly Dictionary<string, Texture2D> art = new();
        GUIStyle text, title, button, field, box;
        readonly Dictionary<string, Art> structures = new(), effectArt = new();
        Color cream = new(.91f, .93f, .88f), dark = new(.07f, .10f, .09f, .96f);
        bool confirmReset, showCode;
        Vector2? joystick;
        int joystickId = -1;
        string craftCategory = "건축", lastTab = "가방";
        int selectedInventory = -1;
        bool TouchMode => Application.isMobilePlatform || Input.touchCount > 0 || joystickId >= 0;
        float WorldScale => Screen.height / (TouchMode ? 760f : 1080f);
        float UiScale => ScaleForViewport(Screen.width, Screen.height);
        static float ScaleForViewport(int width, int height) => Mathf.Clamp(Mathf.Min(height / 640f, width / 1080f), .55f, 3.5f);
        Vector2 ScreenCenter => new(Screen.width / 2f, Screen.height / 2f);
        Vector2 CameraPosition => placement != null ? NearestHub() : Position;
        float Zoom => placement != null ? Mathf.Min(WorldScale, Mathf.Min(Screen.width, Screen.height) / 1360f) : WorldScale;

        Vector2 MouseWorld() => CameraPosition + (new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) - ScreenCenter) / Zoom;
        Vector2 ScreenAt(Vector2 p) => ScreenCenter + (p - CameraPosition) * Zoom;

        void LoadArt()
        {
            foreach (var texture in Resources.LoadAll<Texture2D>("Original")) art.Add(texture.name, texture);
            foreach (var part in catalog.structureArt) structures.Add(part.id, part);
            foreach (var effect in catalog.effects) effectArt.Add(effect.id, effect);
            LoadHeroArt();
            LoadGameplaySprites();
        }

        void Styles()
        {
            if (text != null) return;
            var font = Resources.Load<Font>("Fonts/NotoSansKR");
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true };
            text.normal.textColor = new Color(.91f, .91f, .92f);
            title = new GUIStyle(text) { fontSize = 18, fontStyle = FontStyle.Bold };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true, padding = new RectOffset(10, 10, 5, 5),
                border = new RectOffset(2, 2, 2, 2) };
            button.normal.background = ButtonSurface(new Color(.176f, .20f, .25f), new Color(.282f, .314f, .39f));
            button.hover.background = ButtonSurface(new Color(.227f, .26f, .33f), new Color(.34f, .38f, .46f));
            button.active.background = button.hover.background;
            button.focused.background = button.normal.background;
            foreach (var state in new[] { button.normal, button.hover, button.active, button.focused }) state.textColor = text.normal.textColor;
            selectedButton = new GUIStyle(button);
            selectedButton.normal.background = selectedButton.hover.background = selectedButton.active.background =
                selectedButton.focused.background = ButtonSurface(new Color(.176f, .20f, .25f), Gold);
            foreach (var state in new[] { selectedButton.normal, selectedButton.hover, selectedButton.active, selectedButton.focused })
                state.textColor = GoldText;
            field = new GUIStyle(GUI.skin.textArea) { font = font, fontSize = 13, wordWrap = true };
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(20, 20, 16, 16) };
            box.normal.background = null;
            SetupHudStyles(text);
        }

        static Texture2D ButtonSurface(Color fill, Color border)
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color[16];
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                pixels[y * 4 + x] = x > 0 && x < 3 && y > 0 && y < 3 ? fill : border;
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void Fill(Rect rectangle, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rectangle, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void Sprite(string sheet, Rect dest, int[] crop, bool mirror = false)
        {
            if (!art.TryGetValue(sheet, out var texture) || crop == null || crop.Length < 4) return;
            var uv = new Rect(crop[0] / (float)texture.width, 1 - (crop[1] + crop[3]) / (float)texture.height,
                crop[2] / (float)texture.width, crop[3] / (float)texture.height);
            if (mirror) { uv.x += uv.width; uv.width = -uv.width; }
            GUI.DrawTextureWithTexCoords(dest, texture, uv, true);
        }

        void WorldSprite(string sheet, Vector2 position, int[] crop, float width, float height, float foot, bool mirror = false)
        {
            var p = ScreenAt(position);
            if (p.x + width * Zoom < 0 || p.x - width * Zoom > Screen.width ||
                p.y + height * Zoom < 0 || p.y - height * Zoom > Screen.height) return;
            Sprite(sheet, new Rect(p.x - width * Zoom / 2, p.y + (foot - height) * Zoom, width * Zoom, height * Zoom), crop, mirror);
        }

        void DrawWorld()
        {
            int tier = TierAt(CameraPosition);
            var ground = art["ground" + (tier - 1)];
            float size = 512 * Zoom;
            Vector2 start = ScreenAt(Vector2.zero);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), ground,
                new Rect(-start.x / size, (start.y - Screen.height) / size, Screen.width / size, Screen.height / size), false);

            DrawHubRadius(Vector2.zero);
            foreach (var waypoint in game.waypoints) DrawHubRadius(waypoint);
            if (game.portalUses > 0) { PortalArt(game.portal); PortalArt(new Vector2(0, 160)); }
            var drawables = new List<(float depth, Action paint)>();
            foreach (var target in Targets)
            {
                if ((target.pos - CameraPosition).sqrMagnitude > 2400 * 2400) continue;
                drawables.Add((target.pos.y, () =>
                {
                    if (target.node != null)
                    {
                        var crop = target.node.art[target.variant].rect;
                        float width = target.radius * 2.8f;
                        float height = width * crop[3] / crop[2];
                        WorldSprite("objects", target.pos, crop, width, height, height * .4f);
                    }
                    else
                    {
                        var crop = target.enemy.art;
                        float height = crop[4];
                        WorldSprite("zombies", target.pos, crop, height * crop[2] / crop[3], height, target.radius,
                            target.pos.x > Position.x);
                    }
                    if (target.hp < target.maxHp)
                        WorldBar(target.pos, target.node == null ? -100 : -target.radius, target.hp / target.maxHp, new Color(.81f,.28f,.25f));
                }));
            }
            foreach (var building in game.buildings)
            {
                if ((building.position - CameraPosition).sqrMagnitude > 2000 * 2000) continue;
                drawables.Add((building.position.y, () =>
                {
                    var definition = BuildingOf(building);
                    float angle = definition.wall && Mathf.Abs(building.position.magnitude - 520) < .01f
                        ? Vector2.SignedAngle(Vector2.right, building.position) : 0;
                    float scale = definition.width / structures[building.id].originalWidth;
                    if (building.hp <= 0)
                    {
                        string debris = building.id is "wall_iron" or "refinery" or "turret" or "turret2" ? "rubble2" : "rubble1";
                        DrawStructurePart(debris, building.position, definition.width / structures[debris].originalWidth, angle);
                    }
                    else
                    {
                        DrawStructurePart(building.id, building.position, scale, angle);
                        if (definition.range > 0) DrawStructurePart(building.id + "_h", building.position, scale, building.heading);
                        if (building.hp < BuildingHp(building))
                            WorldBar(building.position, -definition.width * .58f, building.hp / BuildingHp(building), new Color(.92f, .68f, .26f));
                    }
                }));
            }
            drawables.Add((0, () => DrawHub(Vector2.zero)));
            foreach (var waypoint in game.waypoints) drawables.Add((waypoint.y, () => DrawHub(waypoint)));
            foreach (var candidate in game.companions)
            {
                if (candidate.joined || (candidate.position - CameraPosition).sqrMagnitude > 2200 * 2200) continue;
                drawables.Add((candidate.position.y, () =>
                {
                    DrawCharacter(candidate.hero, candidate.position, 0, 0, false);
                    Vector2 p = ScreenAt(candidate.position + new Vector2(-45, -120));
                    GUI.Label(new Rect(p.x, p.y, 160, 24), candidate.met ? catalog.characters[candidate.hero].n : "???", text);
                }));
            }
            drawables.Add((Position.y, DrawHero));
            foreach (var entry in drawables.OrderBy(entry => entry.depth)) entry.paint();

            foreach (var drop in drops)
            {
                var crop = catalog.icons.FirstOrDefault(icon => icon.id == drop.id)?.rect;
                if (crop != null) WorldSprite("icons", drop.pos, crop, 43, 43, 22);
                else
                {
                    var p = ScreenAt(drop.pos);
                    Fill(new Rect(p.x - 5, p.y - 5, 10, 10), new Color(.93f,.69f,.22f));
                }
            }
            foreach (var shot in shots)
            {
                var point = ScreenAt(shot.pos);
                float r = Mathf.Max(3, shot.radius * Zoom);
                var color = shot.hostile ? Flame : shot.radius > 12 ? Steel : new Color(1, .86f, .46f);
                if (shot.arrow)
                    DrawEffectFrame(shot.drag ? "arrow_big" : "arrow", shot.pos, shot.drag ? 180 : 90, Time.time * 12 % 4,
                        Vector2.SignedAngle(Vector2.right, shot.direction));
                else Line(point - shot.direction * r * 3.5f, point + shot.direction * r, r * 1.3f, color);
            }
            foreach (var cloud in smokes)
                DrawEffectFrame("smoke", cloud.point, cloud.radius * 2.2f, (4 - cloud.duration) * 12 % 8,
                    opacity: Mathf.Min(1, cloud.duration));
            foreach (var zombie in zombies)
                if (zombie.hp > 0 && zombie.bound > 0)
                    DrawEffectFrame("bind", zombie.pos + Vector2.up * zombie.radius, zombie.radius * 5, Time.time * 12 % 8,
                        opacity: Mathf.Min(1, zombie.bound * 3), heightScale: .45f);
            DrawVisuals();
            if (cutinTime > 0) DrawRedesignedCutin(cutinHero, .7f * Mathf.Clamp01(cutinTime / .8f));
            if (placement != null || selectedBuild != null)
            {
                Vector2 target = Snap(MouseWorld()), point = ScreenAt(target);
                float sizePreview = 64 * Zoom;
                bool allowed = CanPlace(target);
                if (placement != null)
                {
                    var previous = GUI.color;
                    var part = structures[placement.build];
                    var def = catalog.buildings.First(b => b.id == placement.build);
                    GUI.color = allowed ? new Color(.65f, 1, .7f, .65f) : new Color(1, .43f, .4f, .56f);
                    DrawStructurePart(def.id, target, def.width / part.originalWidth, 0);
                    if (def.range > 0) DrawStructurePart(def.id + "_h", target, def.width / part.originalWidth, 0);
                    GUI.color = previous;
                }
                else Fill(new Rect(point.x - sizePreview / 2, point.y - sizePreview / 2, sizePreview, sizePreview),
                    allowed ? new Color(.4f,1,.52f,.48f) : new Color(1,.33f,.28f,.52f));
            }
        }

        void DrawStructurePart(string id, Vector2 position, float scale, float rotation)
        {
            if (!structures.TryGetValue(id, out var part)) return;
            var point = ScreenAt(position);
            float size = scale * Zoom;
            var matrix = GUI.matrix;
            if (rotation != 0) GUIUtility.RotateAroundPivot(rotation, point);
            Sprite("buildings", new Rect(point.x - part.pivot[0] * size, point.y - part.pivot[1] * size,
                part.originalWidth * size, part.originalHeight * size), part.rect);
            GUI.matrix = matrix;
        }

        void DrawHubRadius(Vector2 position)
        {
            if ((position - CameraPosition).magnitude > ScreenCenter.magnitude / Zoom + HubRadius) return;
            Curve(position, HubRadius, 0, 360, 4, new Color(.5f, .75f, 1, .38f));
        }

        void DrawHub(Vector2 position)
        {
            if (position == Vector2.zero)
            {
                int[] crop = catalog.coreArt;
                WorldSprite("buildings", position, crop, 150, 150 * crop[3] / crop[2], 62);
                return;
            }
            var color = new Color(.48f, .81f, 1);
            var a = ScreenAt(position + new Vector2(0, -40));
            var b = ScreenAt(position + new Vector2(24, 0));
            var c = ScreenAt(position + new Vector2(0, 40));
            var d = ScreenAt(position + new Vector2(-24, 0));
            float width = 4 * Zoom;
            Line(a, b, width, color);
            Line(b, c, width, color);
            Line(c, d, width, color);
            Line(d, a, width, color);
        }

        void DrawHero()
        {
            int i = game.active;
            int height = Hero.frameHeight;
            int frame = moving ? Mathf.FloorToInt(animationTime * Hero.fps) % Hero.frames : 0;
            var shadow = ScreenAt(Position + new Vector2(0, 78));
            Disc(new Rect(shadow.x - 39 * Zoom, shadow.y - 10 * Zoom, 78 * Zoom, 20 * Zoom), new Color(.02f, .025f, .04f, .44f));
            var previous = GUI.color;
            if (invulnerable > 0 && Mathf.FloorToInt(Time.time * 12) % 2 == 0) GUI.color = new Color(1,1,1,.55f);
            float lift = InDescent ? aerialLift * 300 : 0;
            if (InDescent)
            {
                Vector2 landing = descentTime > 0 ? descentTarget : LandingTarget;
                Curve(landing, 300 * RangeFactor, 0, 360, 4, new Color(1, .83f, .46f, .67f), .9f);
                Curve(landing, 22, 0, 360, 4, new Color(1, .94f, .70f, .96f));
                Vector2 p = ScreenAt(landing);
                Line(p + Vector2.left * 12 * Zoom, p + Vector2.right * 12 * Zoom, 2 * Zoom, GoldText);
                Line(p + Vector2.down * 12 * Zoom, p + Vector2.up * 12 * Zoom, 2 * Zoom, GoldText);
                if (!DrawGameplaySprite(i, Position + Vector2.down * lift, direction, flip, false))
                {
                    var airborne = art["cutin2"];
                    WorldSprite("cutin2", Position + Vector2.down * lift, new[] { 0, 0, airborne.width, airborne.height },
                        height * 1.3f * airborne.width / airborne.height, height * 1.3f, 86, flip);
                }
            }
            else DrawCharacter(i, Position, frame, direction, flip, true);
            GUI.color = previous;
            if (blessing > 0 || buffTime > 0 && i == 0)
                Curve(Position + new Vector2(0, 65), 64, 0, 360, 4,
                    blessing > 0 ? new Color(.47f,1,.68f,.8f) : new Color(1,.31f,.26f,.72f), .36f);
            if (i == 2 && invulnerable > .35f)
                Curve(Position + new Vector2(0, -10), 70 * RangeFactor, 0, 360, 5, new Color(.61f,.86f,1,.82f), 1.43f);
            WorldBar(Position, -112 - lift, Active.hp / MaxHp(i), new Color(.36f,.82f,.44f));
        }

        void DrawCharacter(int index, Vector2 position, int frame, int row, bool mirror, bool active = false)
        {
            if (DrawGameplaySprite(index, position, row, mirror, active)) return;
            var hero = catalog.characters[index];
            int width = hero.frameWidth, height = hero.frameHeight;
            WorldSprite("player" + index, position, new[] { frame * width, row * height, width, height },
                width * 1.3f, height * 1.3f, 86, mirror);
        }

        void WorldBar(Vector2 at, float height, float fraction, Color color)
        {
            var p = ScreenAt(at + new Vector2(0, height));
            var r = new Rect(p.x - 37 * Zoom, p.y, 74 * Zoom, 8 * Zoom);
            Fill(r, new Color(0,0,0,.7f));
            r.width *= Mathf.Clamp01(fraction);
            Fill(r, color);
        }

        void OnGUI()
        {
            if (game == null || art.Count == 0) return;
            Styles();
            if (Event.current.type == EventType.Repaint) DrawWorld();
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(UiScale, UiScale, 1));
            float w = Screen.width / UiScale, h = Screen.height / UiScale;
            DrawHud(w, h, panel == null);
            if (panel == DialoguePanel) DrawCompanionDialogue(w, h);
            else if (panel != null) DrawPanel(w, h);
            if (Time.unscaledTime < noticeTime)
            {
                float width = Mathf.Min(480, w - 24);
                Fill(new Rect((w - width) / 2, h - 112, width, 36), dark);
                GUI.Label(new Rect((w - width) / 2 + 12, h - 108, width - 24, 32), notice, text);
            }
            GUI.matrix = matrix;
        }

        void ReadJoystick(float w, float h)
        {
            if (!TouchMode) return;
            foreach (var touch in Input.touches)
            {
                var p = new Vector2(touch.position.x / UiScale, h - touch.position.y / UiScale);
                if (touch.phase == TouchPhase.Began && joystickId < 0 && p.x < w * .5f && p.y > 131 && p.y < h - 57 &&
                    placement == null && selectedBuild == null)
                {
                    joystickId = touch.fingerId;
                    joystick = p;
                }
                if (touch.fingerId != joystickId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                { joystickId = -1; joystick = null; touchDirection = Vector2.zero; }
                else if (joystick.HasValue) touchDirection = Vector2.ClampMagnitude((p - joystick.Value) / 45, 1);
            }
            if (!joystick.HasValue) return;
            Vector2 center = joystick.Value;
            Fill(new Rect(center.x - 30, center.y - 30, 60, 60), new Color(.07f,.1f,.09f,.38f));
            Vector2 thumb = center + touchDirection * 29;
            Fill(new Rect(thumb.x - 12, thumb.y - 12, 24, 24), new Color(.75f,.86f,.72f,.65f));
        }

        void Open(string next)
        {
            panel = next;
            if (GameTabs.Contains(next)) lastTab = next;
            selectedInventory = -1;
            scroll = Vector2.zero;
            joystick = null;
            joystickId = -1;
            touchDirection = Vector2.zero;
            confirmReset = showCode = false;
        }

        void Toggle(string next)
        {
            if (panel != "강화 선택" && panel != DialoguePanel) Open(panel == next ? null : next);
        }

        bool Button(string label, bool enabled = true, params GUILayoutOption[] options)
        {
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            bool pressed = GUILayout.Button(label, button, options);
            GUI.enabled = previous;
            return pressed;
        }

        void Row(string label) => GUILayout.Label(label, text);

        void ItemIcon(string id)
        {
            var crop = catalog.icons.FirstOrDefault(icon => icon.id == id)?.rect;
            if (crop == null) return;
            Rect bounds = GUILayoutUtility.GetRect(26, 26, GUILayout.Width(26), GUILayout.Height(26));
            if (Event.current.type == EventType.Repaint) Sprite("icons", bounds, crop);
        }
        string CostLabel(Amount[] cost) => string.Join(" · ", cost.Select(c => $"{catalog.NameOf(c.id)} {Have(c.id)}/{c.count}"));

        void DrawPanel(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, .55f));
            float width = Mathf.Min(900, w - 26), height = Mathf.Min(h * .9f, GameTabs.Contains(panel) ? h : 490);
            var area = new Rect((w - width) / 2, (h - height) / 2, width, height);
            Frame(area, PanelBorder, PanelBackground);
            GUILayout.BeginArea(area, box);
            string current = panel;
            bool grouped = GameTabs.Contains(current);
            GUILayout.BeginHorizontal();
            GUILayout.Label(grouped ? "가방 · 캐릭터 · 제작 · 메뉴" : current == "강화 선택" ? "레벨 업! 강화를 하나 고르세요" : current, title);
            if (grouped) GUILayout.Label("(C·I 또는 Esc로 닫기)", mutedText, GUILayout.Width(158));
            GUILayout.FlexibleSpace();
            if (current != "강화 선택" && Button("닫기", true, GUILayout.Width(72))) Open(null);
            GUILayout.EndHorizontal();
            if (grouped)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Q  E  탭 이동", mutedText, GUILayout.Width(82));
                foreach (var tab in GameTabs)
                    if (GUILayout.Button(tab, current == tab ? selectedButton : button, GUILayout.MinWidth(40))) Open(tab);
                GUILayout.EndHorizontal();
                GUILayout.Space(10);
            }
            scroll = GUILayout.BeginScrollView(scroll);
            switch (current)
            {
                case "메뉴": DrawMenu(); break;
                case "가방": DrawInventory(width - 44); break;
                case "건축": case "제련": case "소모품": case "결정체": case "장비":
                    craftCategory = current;
                    DrawCraft();
                    break;
                case "캐릭터": DrawParty(); break;
                case "강화": DrawPassives(); break;
                case "강화 선택": DrawLevel(); break;
                case "이동": DrawTravel(); break;
                case "구조물": DrawStructure(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawMenu()
        {
            Row("WASD / 방향키 이동 · Q/E/Shift/R 스킬 · 1/2 캐릭터 교체 · F 상호작용");
            Row("C 제작 · I 가방 · P 강화 · B 포탈 · ` 붕대 · Esc 메뉴");
            Row("사망 시 가방 아이템 손실");
            GUILayout.BeginHorizontal();
            foreach (var option in new[] { ("none","없음"), ("half","절반"), ("all","전부") })
                if (Button(option.Item2, game.difficulty != option.Item1)) game.difficulty = option.Item1;
            GUILayout.EndHorizontal();
            if (Button("저장")) Save(true);
            if (Button("저장 코드 내보내기"))
            {
                Save(false);
                saveCode = PlayerPrefs.GetString(SaveKey);
                showCode = true;
            }
            if (Button("저장 코드 붙여넣기")) { saveCode = ""; showCode = true; }
            if (showCode)
            {
                saveCode = GUILayout.TextArea(saveCode, field, GUILayout.MinHeight(113));
                if (Button("저장 불러오기", !string.IsNullOrWhiteSpace(saveCode)))
                {
                    if (Restore(saveCode)) { Save(false); Open(null); Notice("저장을 불러왔어요"); }
                    else Notice("Unity 저장 코드를 읽지 못했어요");
                }
            }
            if (Button(confirmReset ? "현재 진행을 지우고 다시 시작" : "새 게임"))
            {
                if (!confirmReset) confirmReset = true;
                else { game = Progress.New(catalog); ResetWorld(); Save(false); Open(null); }
            }
        }

        void DrawInventory(float width)
        {
            bool columns = InHub && width >= 795;
            float column = columns ? (width - 12) / 2 : width;
            if (columns) GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(column));
            Row($"붕대 ×{game.bandages}   `      포탈 주문서 ×{game.scrolls}   B");
            GUILayout.Space(8);
            Row($"가방 확장  ({game.bagExpansion}/{catalog.bagCosts.Length}단계)");
            if (game.bagExpansion < catalog.bagCosts.Length)
            {
                var cost = catalog.bagCosts[game.bagExpansion].cost;
                GUILayout.BeginHorizontal();
                Row($"{game.bagExpansion + 1}단계 확장  {Capacity} → {Capacity + 6}칸\n{CostLabel(cost)}");
                if (Button("확장", InHub && CanPay(cost), GUILayout.Width(64))) { Pay(cost); game.bagExpansion++; }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);
            Row($"가방 ({game.bag.slots.Count}/{Capacity})");
            DrawItemGrid(game.bag.slots.ToArray(), Capacity, column, selectedInventory, false, index => selectedInventory = index);
            if (selectedInventory >= 0 && selectedInventory < game.bag.slots.Count)
            {
                var slot = game.bag.slots[selectedInventory];
                GUILayout.BeginHorizontal();
                Row($"{catalog.NameOf(slot.id)} ×{slot.count}");
                if (slot.id.StartsWith("wp", StringComparison.Ordinal) && Button("설치"))
                { selectedBuild = slot.id; Open(null); }
                if (InHub && Button("창고에 넣기"))
                {
                    game.storage.Add(slot.id, slot.count);
                    game.bag.slots.Remove(slot);
                    selectedInventory = -1;
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            if (InHub)
            {
                if (columns) GUILayout.Space(12);
                else GUILayout.Space(14);
                GUILayout.BeginVertical(GUILayout.Width(column));
                Row("창고 · 도감");
                GUILayout.Label("거점·웨이포인트 공유 · 칸을 누르면 가방으로", mutedText);
                var stored = catalog.items.Where(item => item.id != "note" && item.id != "bandage" && item.id != "portal" &&
                    !item.id.StartsWith("sp_", StringComparison.Ordinal))
                    .Select(item => new Stack { id = item.id, count = game.storage.Count(item.id) }).ToArray();
                DrawItemGrid(stored, stored.Length, column, -1, true, index => Withdraw(stored[index]));
                GUILayout.BeginHorizontal();
                if (Button("재료 모두 넣기  F", game.bag.slots.Count > 0, GUILayout.Width(120))) DepositAll();
                if (Button("모두 꺼내기", game.storage.slots.Count > 0, GUILayout.Width(92)))
                    foreach (var item in stored) Withdraw(item);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            if (columns) GUILayout.EndHorizontal();
        }

        void DepositAll()
        {
            if (!InHub) return;
            foreach (var slot in game.bag.slots) game.storage.Add(slot.id, slot.count);
            game.bag.slots.Clear();
            selectedInventory = -1;
        }

        void Withdraw(Stack item)
        {
            if (item.count <= 0) return;
            int left = game.bag.Add(item.id, item.count, Capacity);
            game.storage.Take(item.id, item.count - left);
        }

        void DrawItemGrid(Stack[] displayed, int capacity, float width, int selected, bool codex, Action<int> click)
        {
            const float cellHeight = 46, gap = 4;
            float cellWidth = Mathf.Min(66, width / 6 - gap);
            int rows = (capacity + 5) / 6;
            Rect grid = GUILayoutUtility.GetRect(6 * (cellWidth + gap), rows * (cellHeight + gap),
                GUILayout.ExpandWidth(false), GUILayout.ExpandHeight(false));
            for (int i = 0; i < capacity; i++)
            {
                var slot = i < displayed.Length ? displayed[i] : null;
                bool filled = slot != null && slot.count > 0;
                var rect = new Rect(grid.x + (i % 6) * (cellWidth + gap), grid.y + (i / 6) * (cellHeight + gap), cellWidth, cellHeight);
                if (Event.current.type == EventType.Repaint)
                {
                    Frame(rect, i == selected ? Gold : PanelBorder,
                        filled ? new Color(.145f, .165f, .196f) : new Color(.135f, .15f, .175f));
                    if (filled)
                    {
                        var crop = catalog.icons.FirstOrDefault(icon => icon.id == slot.id)?.rect;
                        if (crop != null) Sprite("icons", new Rect(rect.center.x - 16, rect.y + 8, 32, 32), crop);
                        if (!codex) Label(new Rect(rect.x + 4, rect.y + 1, rect.width - 8, 13), catalog.NameOf(slot.id), hudSmall, Muted);
                        Label(new Rect(rect.xMax - 36, rect.yMax - 17, 32, 15), slot.count.ToString(), hudRight, GoldText);
                    }
                    else if (codex) Label(rect, "?", hudCenter, new Color(.28f, .31f, .36f));
                }
                if (filled && GUI.Button(rect, GUIContent.none, GUIStyle.none)) click(i);
            }
        }

        void DrawCraft()
        {
            if (craftCategory == "장비")
            {
                var character = game.characters[inspected];
                Row(catalog.characters[inspected].n);
                if (Button("캐릭터 선택")) Open("캐릭터");
                foreach (var material in catalog.materials)
                {
                    GUILayout.BeginHorizontal();
                    Row($"{material.n} {material.g}");
                    if (Button($"무기   {CostLabel(material.cost)}", InHub && character.joined && CanPay(material.cost)))
                    { Pay(material.cost); character.weapon = Array.IndexOf(catalog.materials, material); }
                    if (Button($"방어구   {CostLabel(material.acost)}", InHub && character.joined && CanPay(material.acost)))
                    { Pay(material.acost); character.armor = Array.IndexOf(catalog.materials, material); }
                    GUILayout.EndHorizontal();
                }
                return;
            }

            foreach (var recipe in catalog.recipes.Where(r => r.cat == craftCategory))
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                Row(recipe.n);
                GUILayout.Label(CostLabel(recipe.cost), mutedText);
                if (!string.IsNullOrEmpty(recipe.note)) GUILayout.Label(recipe.note, mutedText);
                GUILayout.EndVertical();
                if (Button(string.IsNullOrEmpty(recipe.build) ? "제작" : "설치", CanCraft(recipe), GUILayout.Width(80)))
                    Craft(recipe);
                GUILayout.EndHorizontal();
                var separator = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint) Fill(separator, PanelBorder);
                GUILayout.Space(4);
            }
        }

        void DrawParty()
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < game.characters.Length; i++)
            {
                Rect card = GUILayoutUtility.GetRect(78, 114, GUILayout.ExpandWidth(true), GUILayout.MaxWidth(136));
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) inspected = i;
                if (Event.current.type != EventType.Repaint) continue;
                Frame(card, i == inspected ? Gold : PanelBorder, new Color(.145f, .165f, .196f), 2);
                if (game.characters[i].joined)
                {
                    Rect portrait = new(card.x + 2, card.y + 2, card.width - 4, card.height - 23);
                    if (!DrawHeroPortrait(i, portrait))
                        Sprite("portraits", portrait, new[] { i * 240 + 30, 0, 180, 196 });
                }
                Label(new Rect(card.x + 2, card.yMax - 21, card.width - 4, 20),
                    game.characters[i].joined ? catalog.characters[i].n : "???", hudCenter,
                    i == inspected ? GoldText : Color.white);
            }
            GUILayout.EndHorizontal();
            var ch = game.characters[inspected];
            var weapon = catalog.materials[ch.weapon];
            Row($"Lv.{ch.level}   경험치 {ch.experience}/{ExperienceNeeded(ch)}");
            GUILayout.BeginHorizontal();
            ItemIcon($"w{inspected}_{ch.weapon / 3}");
            Row($"무기  {weapon.n} {weapon.g}");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (ch.armor >= 0) ItemIcon($"a{ch.armor / 3}");
            Row(ch.armor >= 0 ? $"방어구  {catalog.materials[ch.armor].an} {catalog.materials[ch.armor].g}" : "방어구 없음");
            GUILayout.EndHorizontal();
            if (!ch.joined) { Row("아직 영입하지 않은 동료예요"); return; }
            if (Button("장비 제작", InHub)) { Open("장비"); }
            if (game.party.Length == 1 && Button("출전 2에 배치", InHub && game.party[0] != inspected))
                game.party = new[] { game.party[0], inspected };
            for (int slot = 0; slot < game.party.Length; slot++)
            {
                int other = game.party.Length > 1 ? game.party[1 - slot] : -1;
                if (Button($"출전 {slot + 1}  ·  {catalog.characters[game.party[slot]].n}", InHub && inspected != other && inspected != game.party[slot]))
                {
                    if (game.active == game.party[slot]) game.active = inspected;
                    game.party[slot] = inspected;
                    ch.hp = MaxHp(inspected);
                }
            }
        }

        void DrawPassives()
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < game.characters.Length; i++)
                if (Button(catalog.characters[i].n, i != inspected)) inspected = i;
            GUILayout.EndHorizontal();
            foreach (var passive in game.characters[inspected].passives)
                Row($"{catalog.upgrades.First(u => u.k == passive.id).n} ×{passive.count}");
        }

        void DrawLevel()
        {
            if (choices == null) return;
            foreach (var upgrade in choices)
            {
                if (!Button($"{upgrade.n}\n{upgrade.d}")) continue;
                float hp = MaxHp(game.active);
                Active.Improve(upgrade.k);
                Active.hp += MaxHp(game.active) - hp;
                choices = null;
                Open(null);
                break;
            }
        }

        void DrawTravel()
        {
            var hubs = new[] { Vector2.zero }.Concat(game.waypoints).ToArray();
            for (int i = 0; i < hubs.Length; i++)
            {
                var hub = hubs[i];
                if (!Button(i == 0 ? "거점" : $"웨이포인트 {i}", hub != NearestHub())) continue;
                game.position = hub + new Vector2(0, i == 0 ? 160 : 90);
                ResetWorld();
                Open(null);
                Save(false);
            }
        }

        void DrawStructure()
        {
            var structure = inspectedStructure;
            if (structure == null) return;
            var definition = BuildingOf(structure);
            float max = BuildingHp(structure);
            Row($"{definition.n}   Lv.{structure.level}   {Mathf.CeilToInt(structure.hp)}/{max}");
            var recipe = catalog.recipes.First(r => r.build == structure.id);
            if (structure.hp < max && Button($"수리 / 재건   {CostLabel(recipe.cost)}", CanPay(recipe.cost)))
            { Pay(recipe.cost); structure.hp = max; }
            if (structure.level > definition.upgrades.Length || structure.hp < max) return;
            var cost = definition.upgrades[structure.level - 1].cost;
            if (Button($"업그레이드   {CostLabel(cost)}", CanPay(cost)))
            { Pay(cost); structure.level++; structure.hp = BuildingHp(structure); }
        }
    }
}
