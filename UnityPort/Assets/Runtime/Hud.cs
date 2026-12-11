using System.Linq;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        static readonly Color HudBackground = new(.078f, .09f, .114f, .85f);
        static readonly Color PanelBackground = new(.114f, .126f, .149f);
        static readonly Color PanelBorder = new(.227f, .247f, .282f);
        static readonly Color Gold = new(.88f, .72f, .29f);
        static readonly Color GoldText = new(1, .85f, .44f);
        static readonly Color Muted = new(.67f, .71f, .76f);
        static readonly string[] SkillKeys = { "Q", "E", "Shift", "R" };
        static readonly string[] GameTabs = { "캐릭터", "강화", "가방", "건축", "제련", "소모품", "결정체", "장비", "메뉴" };
        static readonly Vector3[] TouchSkillLayout = { new(30, 4, 16), new(27, 22, 16), new(10, 31, 16), new(4, 6, 22) };
        GUIStyle hudSmall, hudLeft, hudRight, hudCenter, hudKey, selectedButton, mutedText;
        Texture2D circle;

        void SetupHudStyles(GUIStyle basis)
        {
            hudSmall = HudText(basis, 10);
            hudLeft = HudText(basis, 13);
            hudRight = HudText(basis, 13, TextAnchor.MiddleRight);
            hudCenter = HudText(basis, 12, TextAnchor.MiddleCenter);
            hudKey = HudText(basis, 20, TextAnchor.MiddleCenter, true);
            mutedText = HudText(basis, 12);
            mutedText.normal.textColor = Muted;
            circle = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            var pixels = new Color32[96 * 96];
            for (int y = 0; y < 96; y++)
            for (int x = 0; x < 96; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(47.5f, 47.5f));
                pixels[y * 96 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(48 - distance)));
            }
            circle.SetPixels32(pixels);
            circle.Apply(false, true);
        }

        static GUIStyle HudText(GUIStyle basis, int size, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = true) =>
            new(basis) { fontSize = size, alignment = anchor, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                wordWrap = false, padding = new RectOffset() };

        void Label(Rect bounds, string value, GUIStyle style, Color? color = null)
        {
            var previous = GUI.contentColor;
            GUI.contentColor = color ?? Color.white;
            GUI.Label(bounds, value, style);
            GUI.contentColor = previous;
        }

        void Frame(Rect bounds, Color edge, Color background, float width = 1)
        {
            Fill(bounds, background);
            Fill(new Rect(bounds.x, bounds.y, bounds.width, width), edge);
            Fill(new Rect(bounds.x, bounds.yMax - width, bounds.width, width), edge);
            Fill(new Rect(bounds.x, bounds.y + width, width, bounds.height - 2 * width), edge);
            Fill(new Rect(bounds.xMax - width, bounds.y + width, width, bounds.height - 2 * width), edge);
        }

        void Disc(Rect bounds, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(bounds, circle);
            GUI.color = previous;
        }

        void DrawHud(float w, float h, bool interactive)
        {
            for (int i = 0; i < game.party.Length; i++) DrawPartyCard(i, interactive);
            DrawRecruitTracker(w, h);
            DrawHomeArrow(w, h);
            DrawAreaHud(w);
            DrawExperience(w, h);
            float y = h - 106;
            if (TouchMode) DrawTouchSkills(w, h, interactive);
            else DrawKeyboardSkills(w, y, interactive);
            DrawQuickItems(w, h, y, interactive);
            if (aerial > 0)
                Label(new Rect(0, y - 47, w, 24), TouchMode ? $"강림 {aerial:0.0}초 · 이동 · R 착지" :
                    $"강림 {aerial:0.0}초 · 이동 또는 마우스로 조준 · 클릭 / R 착지", hudCenter, GoldText);
            if (TouchMode && interactive)
            {
                float unit = Mathf.Min(w, h) / 100;
                if (GUI.Button(new Rect(w - 16 * unit, 130, 13 * unit, 9 * unit), "메뉴", button)) Open("메뉴");
                if (GUI.Button(new Rect(w - 16 * unit, 130 + 10.5f * unit, 13 * unit, 9 * unit), "상호작용", button)) Interact();
            }
            string party = game.party.Length == 1 ? $"출전 1명 ({Hero.n})" :
                Active.gauge >= 100 ? "교체 게이지 가득! 1·2로 교체하면 출전·응원 효과" :
                    $"1·2: 캐릭터 교체 ({catalog.characters[game.party[0]].n} · {catalog.characters[game.party[1]].n})";
            if (!TouchMode) Label(new Rect(0, y - 23, w, 20), party, hudCenter, Muted);
            if (interactive) ReadJoystick(w, h);
        }

        void DrawPartyCard(int slot, bool interactive)
        {
            int hero = game.party[slot];
            var character = game.characters[hero];
            var definition = catalog.characters[hero];
            var rect = new Rect(16, 16 + slot * 92, 290, 84);
            bool active = hero == game.active;
            if (active) Frame(rect, Gold, new Color(.157f, .18f, .227f, .94f), 2);
            else Fill(rect, HudBackground);
            if (interactive && GUI.Button(rect, GUIContent.none, GUIStyle.none)) Switch(hero);

            var portrait = new Rect(rect.x + 6, rect.y + 6, 66, 72);
            Fill(portrait, PanelBackground);
            if (Event.current.type == EventType.Repaint && !DrawHeroPortrait(hero, portrait))
                Sprite("portraits", portrait, new[] { hero * 240 + 30, 0, 180, 196 });
            var number = new Rect(portrait.x, portrait.y, 18, 18);
            Fill(number, new Color(0, 0, 0, .7f));
            Label(number, (slot + 1).ToString(), hudCenter);
            float left = rect.x + 80;
            Label(new Rect(left, rect.y + 4, 75, 18), definition.n, hudLeft);
            Label(new Rect(left + 74, rect.y + 4, 45, 18), $"Lv.{character.level}", hudLeft, GoldText);
            if (definition.mag > 0)
                Label(new Rect(left + 113, rect.y + 4, 90, 18),
                    reloadTimers[hero] > 0 ? "재장전 중" : $"탄 {character.magazine}/{definition.mag}", hudRight, Muted);

            float max = MaxHp(hero);
            HudMeter(left, rect.y + 28, "HP", character.hp / max,
                $"{Mathf.Max(0, Mathf.CeilToInt(character.hp))}/{Mathf.RoundToInt(max)}", new Color(.37f, .81f, .42f));
            HudMeter(left, rect.y + 46, "궁극기", character.ult / 100, $"{Mathf.FloorToInt(character.ult)}/100",
                character.ult >= 100 ? new Color(.69f, 1, .98f) : new Color(.63f, .90f, 1));
            HudMeter(left, rect.y + 64, "교체", character.gauge / 100, $"{Mathf.FloorToInt(character.gauge)}%", Gold);
        }

        void HudMeter(float x, float y, string label, float value, string count, Color color)
        {
            Label(new Rect(x, y - 3, 30, 16), label, hudSmall, Muted);
            Fill(new Rect(x + 27, y - 1, 174, 11), new Color(0, 0, 0, .64f));
            Fill(new Rect(x + 28, y, 172 * Mathf.Clamp01(value), 9), color);
            var bounds = new Rect(x + 28, y - 3, 170, 16);
            Label(new Rect(bounds.x + 1, bounds.y + 1, bounds.width, bounds.height), count, hudRight, Color.black);
            Label(bounds, count, hudRight);
        }

        void DrawAreaHud(float w)
        {
            int region = RegionAt(Position);
            float distance = Position.magnitude;
            string place = distance < HubRadius ? "거점" : $"{region}지역 {catalog.regions[TierAt(Position) - 1].n}";
            if (distance >= HubRadius && InHub) place = $"웨이포인트 · {place}";
            string difficulty = game.difficulty == "all" ? "전부 잃음" : game.difficulty == "none" ? "잃지 않음" : "절반 잃음";
            var lines = new[] { place,
                $"거점에서 {Mathf.RoundToInt(distance / 100)}m · 다음 지역까지 {Mathf.RoundToInt((region * catalog.regionSize - distance) / 100)}m",
                $"좀비 {zombies.Count(z => z.hp > 0)}마리 · 난이도: {difficulty}",
                "C 제작 · I 가방 · P 패시브 · Esc 메뉴",
                $"방어력 {CurrentDefense()} · 받는 피해 {Mathf.RoundToInt(10000f / (100 + CurrentDefense()))}%" };
            for (int i = 0; i < lines.Length; i++)
                Label(new Rect(w - 345, 13 + i * 20, 329, 20), lines[i], hudRight, i == 0 ? Color.white : Muted);
        }

        void DrawHomeArrow(float w, float h)
        {
            if (Position.magnitude <= HubRadius) return;
            DrawDirection(w, h, -Position, 60, "거점", Gold);
        }

        void DrawDirection(float w, float h, Vector2 delta, float inset, string caption, Color color)
        {
            Vector2 direction = delta.normalized;
            Vector2 point = new Vector2(w / 2, h / 2) + direction * (Mathf.Min(w, h) / 2 - inset);
            if (Event.current.type == EventType.Repaint)
            {
                Vector2 tail = point - direction * 8;
                Vector2 side = Vector2.Perpendicular(direction) * 10;
                Vector2 tip = point + direction * 15;
                Line(tail + side, tip, 3, color);
                Line(tail - side, tip, 3, color);
                Line(tail + side, tail - side, 3, color);
            }
            Label(new Rect(point.x - 60, point.y + 12, 120, 18), caption, hudCenter, color);
        }

        void DrawExperience(float w, float h)
        {
            int required = ExperienceNeeded(Active);
            Fill(new Rect(0, h - 14, w, 14), new Color(0, 0, 0, .72f));
            Fill(new Rect(0, h - 12, w * Mathf.Clamp01(Active.experience / (float)required), 10), new Color(.42f, .66f, 1));
            Label(new Rect(0, h - 15, w, 15), $"{Hero.n} Lv.{Active.level} · 경험치 {Active.experience}/{required}", hudCenter);
        }

        float SkillActivity(int slot) => slot == 0 && game.active == 1 && rapidFire ? 999 :
            slot == 1 && game.active == 0 ? Mathf.Max(0, buffTime) :
            slot == 1 && game.active == 2 ? Mathf.Max(0, blessing) :
            slot == 1 && game.active == 3 ? Mathf.Max(0, spin) : 0;

        string SkillDetail(int slot, float activity) => activity >= 999 ? $"남은 탄 {Active.magazine}" :
            activity > 0 ? $"지속 {activity:0.0}초" : slot < 3 && Active.cooldown[slot] > 0 ? $"{Active.cooldown[slot]:0.0}초" : "";

        bool SkillReady(int slot, float activity) => slot == 3 ? Active.ult >= 100 || aerial > 0 :
            Active.cooldown[slot] <= 0 && activity <= 0;

        void DrawKeyboardSkills(float w, float y, bool interactive)
        {
            float spacing = Mathf.Min(104, w * .18f);
            for (int i = 0; i < SkillKeys.Length; i++)
            {
                var rect = new Rect(w / 2 - spacing * 2 + 2 + i * spacing, y, spacing - 12, 72);
                float activity = SkillActivity(i);
                bool ready = SkillReady(i, activity);
                Frame(rect, ready ? Gold : PanelBorder, HudBackground, 2);
                if (activity > 0) Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), new Color(1, .84f, .29f, .16f));
                else if (i < 3 && Active.cooldown[i] > 0)
                {
                    float fraction = Mathf.Clamp01(Active.cooldown[i] / Hero.cooldowns[i]);
                    Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, (rect.height - 4) * fraction), new Color(0, 0, 0, .5f));
                }
                Label(new Rect(rect.x, y + 6, rect.width, 28), SkillKeys[i], hudKey);
                Label(new Rect(rect.x, y + 35, rect.width, 19), Hero.skills[i], hudCenter);
                Label(new Rect(rect.x, y + 53, rect.width, 17), SkillDetail(i, activity), hudCenter, GoldText);
                if (interactive && GUI.Button(rect, GUIContent.none, GUIStyle.none)) Skill(i);
            }
        }

        void DrawTouchSkills(float w, float h, bool interactive)
        {
            float unit = Mathf.Min(w, h) / 100;
            for (int i = 0; i < 4; i++)
            {
                var layout = TouchSkillLayout[i];
                float size = layout.z * unit;
                var rect = new Rect(w - layout.x * unit - size, h - layout.y * unit - size, size, size);
                Vector2 point = rect.center;
                float active = SkillActivity(i);
                Disc(rect, SkillReady(i, active) ? Gold : PanelBorder);
                Disc(new Rect(rect.x + 2, rect.y + 2, size - 4, size - 4), HudBackground);
                Label(new Rect(rect.x, point.y - 17, size, 21), Hero.skills[i], hudCenter);
                Label(new Rect(rect.x, point.y + 4, size, 17), SkillDetail(i, active), hudCenter, GoldText);
                if (interactive && GUI.Button(rect, GUIContent.none, GUIStyle.none)) Skill(i);
            }
        }

        void DrawQuickItems(float w, float h, float y, bool interactive)
        {
            float x = TouchMode ? Mathf.Max(10, w / 2 - 43) : Mathf.Min(w - 118, w / 2 + 222);
            float top = y;
            QuickItem(new Rect(x, top, 108, 34), "붕대", game.bandages, "`", Bandage, interactive);
            QuickItem(new Rect(x, top + 38, 108, 34), "포탈", game.scrolls, "B", Portal, interactive);
        }

        void QuickItem(Rect rect, string name, int count, string key, System.Action use, bool interactive)
        {
            Frame(rect, count > 0 ? new Color(.42f, .44f, .50f) : PanelBorder, HudBackground, 2);
            Label(new Rect(rect.x + 8, rect.y, rect.width - 16, rect.height), $"{name} ×{count}", hudLeft, count > 0 ? Color.white : Muted);
            if (!TouchMode) Label(new Rect(rect.x + 8, rect.y, rect.width - 16, rect.height), key, hudRight, Muted);
            if (interactive && GUI.Button(rect, GUIContent.none, GUIStyle.none)) use();
        }
    }
}
