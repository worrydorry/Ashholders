using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        [UnityEngine.Scripting.Preserve]
        public void ImportSaveFile(string contents)
        {
            if (Restore(contents))
            {
                Save(false);
                Open(null);
                Notice("저장을 불러왔어요");
                Debug.Log("OutpostZero imported save file.");
            }
            else Notice("저장 파일을 읽지 못했어요");
        }

        Progress ReadProgress(string json)
        {
            JObject document = JObject.Parse(json);
            if (document["ver"] != null) return ReadBrowserProgress(document);
            var source = JsonUtility.FromJson<Progress>(json);
            if (source?.version == 1 && source.characters?.Length == catalog.characters.Length - 1)
            {
                if (source.party?.Length != 2 || source.party.Any(i => i < 0 || i >= source.characters.Length)) return null;
                source.starter = source.party[0];
                if (source.characters.Any(c => c == null)) return null;
                foreach (var character in source.characters) character.joined = true;
                var longbow = catalog.characters[^1];
                source.characters = source.characters.Append(new Character { hp = longbow.hp }).ToArray();
                source.companions = Companion.Generate(catalog.characters.Length, source.starter, source.seed, catalog.regionSize);
                ReconcileJoinedCompanions(source);
                source.noteFor = -1;
                source.version = 2;
            }
            return source;
        }

        static void ReconcileJoinedCompanions(Progress source)
        {
            foreach (var c in source.companions.Where(c => source.characters[c.hero].joined))
            {
                c.met = c.accepted = c.joined = true;
                c.kills = c.need;
            }
        }

        Progress ReadBrowserProgress(JObject document)
        {
            int version = Integer(document, "ver");
            if (version is not (2 or 3) || document["seed"]?.Type != JTokenType.Integer ||
                document["px"] == null || document["py"] == null || document["chars"] is not JArray characters ||
                characters.Count != (version == 3 ? catalog.characters.Length : catalog.characters.Length - 1)) return null;
            int starter = Integer(document, "start");
            if (starter < 0 || starter >= characters.Count) return null;
            var source = new Progress
            {
                seed = Integer(document, "seed"),
                starter = starter,
                savedAt = (long?)document["time"] ?? 0,
                position = new Vector2(Number(document, "px"), Number(document, "py")),
                difficulty = (string)document["difficulty"] ?? "half",
                bandages = Integer(document, "bandage"),
                scrolls = Integer(document, "portal"),
                bagExpansion = Mathf.Clamp(Integer(document, "bagExp"), 0, catalog.bagCosts.Length),
                characters = catalog.characters.Select((definition, i) => ReadBrowserCharacter(
                    i < characters.Count ? characters[i] as JObject : null, definition,
                    i == starter || version == 2 && i < characters.Count)).ToArray()
            };
            var party = (document["party"] as JArray)?.Select(p => (int)p).ToArray();
            source.party = party != null && party.Length is >= 1 and <= 2 && party.Distinct().Count() == party.Length &&
                party.All(i => i >= 0 && i < source.characters.Length && source.characters[i].joined)
                ? party : new[] { starter };
            int active = Integer(document, "active", starter);
            source.active = source.party.Contains(active) ? active : source.party[0];

            if (document["storage"] is JObject storage)
                foreach (var item in storage.Properties()) AddBrowserStack(source, item.Name, (int)item.Value, true);

            if (document["bag"] is JArray bag)
                foreach (var slot in bag.OfType<JObject>()) AddBrowserStack(source, (string)slot["id"], Integer(slot, "c"), false);

            if (document["blds"] is JArray buildings)
            {
                foreach (var b in buildings.OfType<JObject>())
                {
                    string id = (string)b["t"];
                    if (catalog.buildings.All(d => d.id != id)) continue;
                    source.buildings.Add(new Structure { id = id, hp = Number(b, "hp"), position = BrowserPoint(b),
                        level = Mathf.Clamp(Integer(b, "lv", 1), 1, 5) });
                }
            }
            if (document["prodAcc"] is JObject production)
            {
                foreach (var id in new[] { "lumber", "quarry" })
                {
                    var first = source.buildings.FirstOrDefault(b => b.id == id && b.hp > 0);
                    if (first != null) first.production = Mathf.Clamp(Number(production, id) * 60, 0, 59.999f);
                }
            }
            if (document["waypoints"] is JArray waypoints)
                source.waypoints.AddRange(waypoints.OfType<JObject>().Where(w => !((bool?)w["debris"] ?? false)).Select(BrowserPoint));

            if (document["destroyed"] is JObject depleted)
                foreach (var d in depleted.Properties()) source.depleted.Add(new Depletion { id = d.Name, until = (long)d.Value });

            var portal = (document["portals"] as JArray)?.OfType<JObject>().LastOrDefault(p => p["a"] is JObject && Integer(p, "uses") < 2);
            if (portal != null)
            {
                source.portal = BrowserPoint((JObject)portal["a"]);
                source.portalUses = 1;
            }

            if (version == 3 && document["recruits"] is JArray recruits)
            {
                foreach (var c in recruits.OfType<JObject>())
                {
                    if (c["q"] is not JObject quest) return null;
                    source.companions.Add(new Companion { hero = Integer(c, "ci", -1), region = Integer(c, "reg"),
                        position = BrowserPoint(c), met = (bool?)c["met"] ?? false, accepted = (bool?)c["accepted"] ?? false,
                        joined = (bool?)c["joined"] ?? false, enemy = (string)quest["type"], need = Integer(quest, "need"),
                        kills = Integer(quest, "got") });
                }
                source.noteFor = Integer(document, "noteFor", -1);
            }
            else
            {
                source.companions = Companion.Generate(catalog.characters.Length, starter, source.seed, catalog.regionSize);
                ReconcileJoinedCompanions(source);
            }
            return source;
        }

        Character ReadBrowserCharacter(JObject source, Hero definition, bool joined)
        {
            var player = new Character { hp = definition.hp, magazine = definition.mag, joined = joined };
            if (source == null) return player;
            player.hp = Number(source, "hp", definition.hp);
            player.magazine = Integer(source, "mag", definition.mag);
            player.joined |= (bool?)source["joined"] ?? false;
            player.level = Math.Max(1, Integer(source, "lv", 1));
            player.experience = Math.Max(0, Integer(source, "exp"));
            player.ult = Mathf.Clamp(Number(source, "ult"), 0, 100);
            player.gauge = Mathf.Clamp(Number(source, "gauge"), 0, 100);
            player.weapon = Math.Max(0, BrowserTier((string)(source["weapon"] as JObject)?["mat"]));
            player.armor = BrowserTier((string)(source["armor"] as JObject)?["mat"]);
            if (source["up"] is JObject upgrades)
                foreach (var u in upgrades.Properties().Where(u => catalog.upgrades.Any(d => d.k == u.Name)))
                    player.passives.Add(new Stack { id = u.Name, count = Math.Clamp((int)u.Value, 0, 10000) });
            if (source["sk"] is JObject skills)
            {
                string[] keys = { "Q", "X", "E" };
                for (int i = 0; i < keys.Length; i++)
                    if (skills[keys[i]] is JObject skill) player.cooldown[i] = Mathf.Max(0, Number(skill, "cd"));
            }
            return player;
        }

        int BrowserTier(string id)
        {
            if (id is "wood" or "cu" or "fe" or "steel") id += "1";
            return Array.FindIndex(catalog.materials, tier => tier.k == id);
        }

        void AddBrowserStack(Progress source, string id, int count, bool inStorage)
        {
            if (count <= 0 || id is null or "note" || catalog.items.All(item => item.id != id)) return;
            if (count > 1000000) throw new ArgumentOutOfRangeException(nameof(count));
            if (id == "bandage") { source.bandages += count; return; }
            if (id == "portal") { source.scrolls += count; return; }
            int remaining = inStorage ? count : source.bag.Add(id, count, 24 + source.bagExpansion * 6);
            if (remaining > 0) source.storage.Add(id, remaining);
        }

        static Vector2 BrowserPoint(JObject source) => new(Number(source, "x"), Number(source, "y"));
        static int Integer(JObject source, string key, int fallback = 0) => (int?)source[key] ?? fallback;
        static float Number(JObject source, string key, float fallback = 0) => (float?)source[key] ?? fallback;
    }
}
