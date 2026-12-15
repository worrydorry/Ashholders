using System;
using System.Linq;
using UnityEngine;

namespace OutpostZero
{
    [Serializable]
    internal sealed class Catalog
    {
        public float regionSize;
        public Named[] items;
        public Node[] nodes;
        public Enemy[] enemies;
        public Region[] regions;
        public Hero[] characters;
        public Recipe[] recipes;
        public Building[] buildings;
        public MaterialTier[] materials;
        public Upgrade[] upgrades;
        public Cost[] bagCosts;
        public Art[] icons, structureArt, effects;
        public int[] coreArt;
        public string NameOf(string id) => items.FirstOrDefault(item => item.id == id)?.n ?? id;
    }

    [Serializable] internal class Named { public string id, n; }
    [Serializable] internal sealed class Amount { public string id; public float count; }
    [Serializable] internal sealed class Loot { public string id; public int min, max; }
    [Serializable] internal sealed class Art { public string id; public int[] rect; public float[] pivot; public float originalWidth, originalHeight; }
    [Serializable] internal sealed class Node : Named { public float r, hp; public int home; public Loot[] loot; public Art[] art; }
    [Serializable] internal sealed class Enemy : Named { public float hp, spd, dmg, r, armor; public Shot shot; public int[] art; }
    [Serializable] internal sealed class Shot { public float range, every, r, speed; }
    [Serializable] internal sealed class Region { public string n; public Amount[] nodes, enemies; }
    [Serializable] internal sealed class Hero : Named { public float hp, dmg, range, reload, attackInterval, crit; public int mag, frameWidth, frameHeight, frames, fps; public bool bow; public Dialogue dialogue; public string[] skills; public float[] cooldowns; }
    [Serializable] internal sealed class Dialogue { public string[] meet, join, wait; }
    [Serializable] internal sealed class Recipe : Named { public string cat, build, note; public bool furnace, refinery; public Amount[] cost, outItems; }
    [Serializable] internal sealed class Cost { public Amount[] cost; }
    [Serializable] internal sealed class Building : Named { public float r, hp, range, rate, dmg, width; public bool wall; public string prod; public int[] art; public Cost[] upgrades; }
    [Serializable] internal sealed class MaterialTier : Named { public string k, an; public int g, def; public float m; public Amount[] cost, acost; }
    [Serializable] internal sealed class Upgrade : Named { public string k, d; public int max, only; }
}
