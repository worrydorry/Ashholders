using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OutpostZero
{
    [Serializable]
    internal sealed class Companion
    {
        public int hero, region, need, kills;
        public Vector2 position;
        public string enemy;
        public bool met, accepted, joined;

        public static List<Companion> Generate(int heroCount, int starter, int seed, float regionSize)
        {
            var random = new System.Random(seed);
            var heroes = Enumerable.Range(0, heroCount).Where(i => i != starter).OrderBy(_ => random.Next()).ToArray();
            int duplicate = random.Next(2, 4);
            int[] regions = { 1, 2, 3, duplicate };
            float rotation = (float)random.NextDouble() * 360;
            var angles = Enumerable.Range(0, 4).Select(i => rotation + 90 * i + (float)random.NextDouble() * 40 - 20)
                .OrderBy(_ => random.Next()).ToArray();
            var quests = new[] { ("walker", 30), ("runner", 40), ("brute", 20), duplicate == 2 ? ("walker", 60) : ("ranged", 30) };
            var result = new List<Companion>(heroes.Length);
            for (int i = 0; i < heroes.Length; i++)
            {
                int region = regions[i];
                float depth = region == 1 ? .85f : region != duplicate ? .5f : i == 3 ? .72f : .35f;
                float angle = angles[i] * Mathf.Deg2Rad;
                Vector2 point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ((region - 1 + depth) * regionSize);
                result.Add(new Companion { hero = heroes[i], region = region, enemy = quests[i].Item1, need = quests[i].Item2,
                    position = Vector2Int.RoundToInt(point) });
            }
            return result;
        }
    }

    public sealed partial class OutpostGame
    {
        Companion speaker;
        string[] dialogueLines;
        int dialogueLine;
        bool dialogueJoins;
        const string DialoguePanel = "대화";

        bool ValidCompanions(Progress source) =>
            source.companions?.Count == source.characters.Length - 1 &&
            source.noteFor >= -1 && source.noteFor < source.companions.Count &&
            source.companions.All(c => c != null && c.hero >= 0 && c.hero < source.characters.Length && c.hero != source.starter &&
                c.region is >= 1 and <= 3 && c.need > 0 && c.kills >= 0 && c.kills <= c.need &&
                (!c.accepted || c.met) && (!c.joined || c.met && c.kills == c.need) &&
                c.joined == source.characters[c.hero].joined && catalog.enemies.Any(e => e.id == c.enemy)) &&
            source.companions.Select(c => c.hero).Distinct().Count() == source.companions.Count;

        bool CompanionZone(Vector2 point) =>
            game.companions.Any(c => !c.joined && (c.position - point).sqrMagnitude < 80 * 80);

        Companion NearbyCompanion() => game.companions.FirstOrDefault(c => !c.joined &&
            (c.position - Position).sqrMagnitude <= 150 * 150);

        void UpdateCompanions()
        {
            var companion = NearbyCompanion();
            if (companion != null && (!companion.met || companion.accepted && companion.kills >= companion.need)) TalkTo(companion);
        }

        void TalkTo(Companion companion)
        {
            var dialogue = catalog.characters[companion.hero].dialogue;
            bool first = !companion.met;
            bool complete = companion.kills >= companion.need;
            if (first)
            {
                companion.met = companion.accepted = true;
                if (game.noteFor == game.companions.IndexOf(companion)) game.noteFor = -1;
                Save(false);
            }
            BeginCompanionDialogue(companion, first ? dialogue.meet : complete ? dialogue.join : dialogue.wait, !first && complete);
        }

        void BeginCompanionDialogue(Companion companion, string[] lines, bool joins)
        {
            speaker = companion;
            dialogueLine = 0;
            dialogueJoins = joins;
            dialogueLines = lines;
            Open(DialoguePanel);
        }

        void ClearCompanionDialogue()
        {
            speaker = null;
            dialogueLines = null;
            dialogueLine = 0;
            dialogueJoins = false;
        }

        void AdvanceCompanionDialogue()
        {
            if (dialogueLines == null || ++dialogueLine < dialogueLines.Length) return;
            if (dialogueJoins) Recruit(speaker);
            ClearCompanionDialogue();
            Open(null);
        }

        void Recruit(Companion companion)
        {
            if (companion.joined) return;
            companion.joined = true;
            game.characters[companion.hero].joined = true;
            game.waypoints.Add(companion.position + new Vector2(70, 0));
            Notice($"{catalog.characters[companion.hero].n}이(가) 동료가 됐어요");
            Save(false);
        }

        void RecordCompanionKill(Target target, bool player)
        {
            foreach (var c in game.companions)
            {
                if (!c.accepted || c.joined || c.kills >= c.need || target.enemy.id != c.enemy) continue;
                if (++c.kills == c.need) Notice($"{catalog.characters[c.hero].n}의 퀘스트 완료! 돌아가서 보고하세요");
            }
            if (!player || game.noteFor >= 0 || game.companions.Any(c => c.accepted && !c.joined) ||
                drops.Any(d => d.id == "note") || UnityEngine.Random.value >= .003f) return;
            var lead = game.companions.Where(c => !c.met && !c.joined && c.region <= target.tier)
                .OrderByDescending(c => c.region == target.tier).ThenBy(c => c.position.sqrMagnitude).FirstOrDefault();
            if (lead != null) drops.Add(new Drop { id = "note", count = 1, pos = target.pos, note = game.companions.IndexOf(lead),
                expires = Time.unscaledTime + 120 });
        }

        void ReadCompanionNote(int index)
        {
            if (index < 0 || index >= game.companions.Count || game.companions[index].met) return;
            game.noteFor = index;
            Save(false);
            BeginCompanionDialogue(null, new[] { "누군가가 보낸 쪽지다. 지도 위에 표시가 그려져 있다…", "\"???\"를 찾아가 보자." }, false);
        }
        void DrawRecruitTracker(float w, float h)
        {
            int line = 0;
            for (int i = 0; i < game.companions.Count; i++)
            {
                var candidate = game.companions[i];
                bool note = game.noteFor == i && !candidate.met;
                if (candidate.joined || (!candidate.met && !note)) continue;
                if (line == 0) Label(new Rect(w - 340, 119, 324, 18), "퀘스트", hudRight, GoldText);
                string name = note ? "???" : catalog.characters[candidate.hero].n;
                Color color = note ? new Color(.88f, .78f, 1) : candidate.kills >= candidate.need ? GoldText : new Color(.75f, .89f, 1);
                string task = note ? "???를 찾아가자" : candidate.kills >= candidate.need ? $"{name}: 보고하러 가기" :
                    $"{name}: {catalog.enemies.First(e => e.id == candidate.enemy).n} {candidate.kills}/{candidate.need}";
                Label(new Rect(w - 340, 139 + 18 * line++, 324, 18), task, hudRight, color);
                Vector2 delta = candidate.position - Position;
                if (delta.sqrMagnitude >= 500 * 500)
                    DrawDirection(w, h, delta, 90, $"{name} {Mathf.RoundToInt(delta.magnitude / 100)}m", color);
            }
        }

        void DrawCompanionDialogue(float width, float height)
        {
            if (dialogueLines == null) return;
            Fill(new Rect(0, 0, width, height), new Color(0, 0, 0, .18f));
            float boxWidth = Mathf.Min(880, width * .92f);
            float boxHeight = Mathf.Min(182, height * .43f);
            var bounds = new Rect((width - boxWidth) / 2, height - Mathf.Min(150, height * .26f) - boxHeight, boxWidth, boxHeight);
            Frame(bounds, new Color(.353f, .396f, .471f), new Color(.07f, .08f, .105f, .94f), 2);
            float left = bounds.x + 14;
            string line = dialogueLines[dialogueLine];
            if (speaker != null)
            {
                float portrait = Mathf.Min(150, boxHeight - 26);
                Frame(new Rect(left, bounds.y + 13, portrait, portrait), PanelBorder, new Color(.91f, .9f, .85f), 2);
                var face = new Rect(left + 2, bounds.y + 15, portrait - 4, portrait - 4);
                if (Event.current.type == EventType.Repaint && !DrawHeroPortrait(speaker.hero, face))
                    Sprite("portraits", face, new[] { speaker.hero * 240 + 60, 8, 120, 120 });
                left += portrait + 16;
                var hero = catalog.characters[speaker.hero];
                Label(new Rect(left, bounds.y + 10, bounds.xMax - left - 10, 30), hero.n, title, GoldText);
                string quest = $"{catalog.enemies.First(e => e.id == speaker.enemy).n} {speaker.need}마리";
                line = line.Replace("{q}", quest).Replace("{p}", $"{speaker.kills}/{speaker.need}");
            }
            GUI.Label(new Rect(left, bounds.y + 41, bounds.xMax - left - 10, 68), line, text);
            Label(new Rect(left, bounds.yMax - 30, bounds.xMax - left - 16, 20), "클릭 · F · 스페이스로 계속", hudRight, Muted);
            if (GUI.Button(bounds, GUIContent.none, GUIStyle.none))
                AdvanceCompanionDialogue();
        }
    }
}
