using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OutpostZero
{
    [Serializable] internal sealed class Stack { public string id; public int count; }

    [Serializable]
    internal sealed class Stock
    {
        public List<Stack> slots = new();
        public int Count(string id) => slots.Where(s => s.id == id).Sum(s => s.count);

        public bool CanFit(string id, int count, int capacity) =>
            slots.Where(s => s.id == id).Sum(s => 99 - s.count) + (capacity - slots.Count) * 99 >= count;

        public int Add(string id, int count, int capacity = int.MaxValue)
        {
            foreach (var stack in slots.Where(s => s.id == id && s.count < 99))
            {
                int moved = Math.Min(99 - stack.count, count);
                stack.count += moved;
                count -= moved;
            }
            while (count > 0 && slots.Count < capacity)
            {
                int moved = Math.Min(99, count);
                slots.Add(new Stack { id = id, count = moved });
                count -= moved;
            }
            return count;
        }

        public int Take(string id, int count)
        {
            for (int i = slots.Count - 1; i >= 0 && count > 0; i--)
            {
                var stack = slots[i];
                if (stack.id != id) continue;
                int moved = Math.Min(stack.count, count);
                stack.count -= moved;
                count -= moved;
                if (stack.count == 0) slots.RemoveAt(i);
            }
            return count;
        }

        public void Lose(string difficulty)
        {
            if (difficulty == "all") slots.Clear();
            if (difficulty != "half") return;
            foreach (var slot in slots) slot.count -= slot.count / 2;
        }
    }

    [Serializable]
    internal sealed class Character
    {
        public float hp, ult, gauge;
        public bool joined;
        public int level = 1, experience, weapon, armor = -1, magazine, pending;
        public List<Stack> passives = new();
        public float[] cooldown = new float[3];
        public int Passive(string id) => passives.FirstOrDefault(s => s.id == id)?.count ?? 0;
        public void Improve(string id)
        {
            var passive = passives.FirstOrDefault(s => s.id == id);
            if (passive == null) passives.Add(new Stack { id = id, count = 1 });
            else passive.count++;
            pending--;
        }
    }

    [Serializable]
    internal sealed class Structure
    {
        public string id;
        public Vector2 position;
        public float hp, production;
        public int level = 1;
        [NonSerialized] public float attack, heading;
    }

    [Serializable] internal sealed class Depletion { public string id; public long until; }

    [Serializable]
    internal sealed class Progress
    {
        public int version = 2, seed, active, starter, bagExpansion, bandages, scrolls, noteFor = -1;
        public long savedAt;
        public string difficulty = "half";
        public Vector2 position = new(0, 160), portal;
        public int portalUses;
        public int[] party;
        public Character[] characters;
        public Stock bag = new(), storage = new();
        public List<Structure> buildings = new();
        public List<Vector2> waypoints = new();
        public List<Companion> companions = new();
        public List<Depletion> depleted = new();

        public static Progress New(Catalog catalog, int starter = -1)
        {
            if (starter < 0) starter = UnityEngine.Random.Range(0, catalog.characters.Length);
            var progress = new Progress
            {
                seed = UnityEngine.Random.Range(1, 1000000000),
                starter = starter, active = starter, party = new[] { starter },
                characters = catalog.characters.Select((c, i) => new Character { hp = c.hp, magazine = c.mag, joined = i == starter }).ToArray()
            };
            progress.companions = Companion.Generate(catalog.characters.Length, starter, progress.seed, catalog.regionSize);
            int walls = Mathf.RoundToInt(2 * Mathf.PI * 520 / 64);
            for (int i = 0; i < walls; ++i)
            {
                float angle = i * 2 * Mathf.PI / walls;
                progress.buildings.Add(new Structure { id = "wall_wood", hp = 400, position = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 520 });
            }
            return progress;
        }
    }
}
