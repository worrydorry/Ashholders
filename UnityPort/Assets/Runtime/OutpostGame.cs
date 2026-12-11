using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace OutpostZero
{
    public sealed partial class OutpostGame : MonoBehaviour
    {
        const float HubRadius = 600, ChunkSize = 800;
        const string SaveKey = "outpost-zero-unity-1";
        readonly Dictionary<Vector2Int, List<Target>> chunks = new();
        readonly List<Target> zombies = new();
        readonly List<Projectile> shots = new();
        readonly List<Drop> drops = new();
        Catalog catalog;
        Progress game;
        Vector2 facing = Vector2.up, dashDirection, touchDirection;
        float attackTime, invulnerable, dashTime, buffTime, switchTime, animationTime, saveTime, spawnTime;
        bool moving, flip;
        int direction;
        string panel, notice, selectedBuild, saveCode = "";
        Recipe placement;
        Vector2 scroll;
        float noticeTime;
        int inspected;
        Upgrade[] choices;
        Character Active => game.characters[game.active];
        Hero Hero => catalog.characters[game.active];
        int Capacity => 24 + game.bagExpansion * 6;
        float MaxHp(int i) => catalog.characters[i].hp * (1 + game.characters[i].Passive("hp") * .08f);
        float Damage => Hero.dmg * catalog.materials[Active.weapon].m * (1 + Active.Passive("atk") * .05f) *
            (cheerTime > 0 && cheerHero == 0 ? 1.3f : 1);
        float RangeFactor => 1 + Active.Passive("area") * .06f;
        float AttackRange => Hero.range * RangeFactor;
        float Crit => (Hero.crit > 0 ? Hero.crit : .05f) + Active.Passive("crit") * .03f + (cheerTime > 0 && cheerHero == 4 ? .2f : 0);
        Vector2 Position => game.position;
        bool InHub => HubAt(Position);
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        sealed class Target
        {
            public Vector2 pos;
            public float hp, maxHp, radius, attack, speed, damage, bound, slowed;
            public Projectile carrier;
            public int tier, variant;
            public string id;
            public Node node;
            public Enemy enemy;
        }

        sealed class Projectile
        {
            public Vector2 pos, direction, origin;
            public float distance, speed, radius, damage;
            public bool hostile, turret, arrow, drag;
            public float snipe;
            public int pierce;
            public readonly HashSet<Target> hit = new();
            public readonly List<Target> carried = new();
        }

        sealed class Drop { public string id; public int count, note = -1; public Vector2 pos; public float expires; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartGame()
        {
            new GameObject("OutpostZero").AddComponent<OutpostGame>();
        }

        void Awake()
        {
            catalog = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("Original/catalog").text);
            game = Progress.New(catalog);
            reloadTimers = new float[catalog.characters.Length];
#if UNITY_STANDALONE_WIN
            smokeMode = Environment.GetCommandLineArgs().Contains("-outpost-smoke");
#endif
            if (!smokeMode && PlayerPrefs.HasKey(SaveKey)) Restore(PlayerPrefs.GetString(SaveKey));
            LoadArt();
            if (smokeMode) Smoke();
        }

        void OnApplicationPause(bool paused) { if (paused) Save(false); }
        void OnApplicationQuit() => Save(false);

        void Save(bool announce)
        {
            if (game == null || smokeMode) return;
            game.savedAt = Now;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(game));
            PlayerPrefs.Save();
            if (announce) Notice("저장했어요");
        }

        bool Restore(string json)
        {
            Progress source;
            try { source = ReadProgress(json); }
            catch (Exception error) when (error is ArgumentException or Newtonsoft.Json.JsonException or OverflowException or InvalidCastException or InvalidOperationException) { return false; }
            if (source == null || source.version != 2 || source.characters?.Length != catalog.characters.Length ||
                source.starter < 0 || source.starter >= source.characters.Length ||
                source.party == null || source.party.Length is < 1 or > 2 || source.party.Any(i => i < 0 || i >= source.characters.Length) ||
                source.party.Distinct().Count() != source.party.Length || !source.party.Contains(source.active) ||
                source.characters.Any(c => c == null || c.weapon < 0 || c.weapon >= catalog.materials.Length ||
                    c.armor < -1 || c.armor >= catalog.materials.Length || c.passives == null || c.cooldown?.Length != 3) ||
                source.buildings == null || source.buildings.Any(b => b == null || !catalog.buildings.Any(d => d.id == b.id)) ||
                source.waypoints == null || source.depleted == null || source.depleted.Any(d => d == null) ||
                !source.characters[source.starter].joined || source.party.Any(i => !source.characters[i].joined) ||
                !ValidCompanions(source) || !ValidStock(source.bag) || !ValidStock(source.storage) ||
                source.bagExpansion < 0 || source.bagExpansion > catalog.bagCosts.Length ||
                source.bag.slots.Count > 24 + 6 * source.bagExpansion ||
                float.IsNaN(source.position.x) || float.IsNaN(source.position.y) ||
                float.IsInfinity(source.position.x) || float.IsInfinity(source.position.y)) return false;

            game = source;
            ResetWorld();
            if (source.savedAt > 0) Produce(Mathf.Clamp((Now - source.savedAt) / 1000f, 0, 86400));
            source.savedAt = Now;
            return true;
        }

        static bool ValidStock(Stock stock) =>
            stock?.slots != null && stock.slots.All(s => s != null && !string.IsNullOrEmpty(s.id) && s.count > 0 && s.count <= 99);

        void ResetWorld()
        {
            zombies.Clear();
            chunks.Clear();
            drops.Clear();
            shots.Clear();
            visuals.Clear();
            hurtFlash = 0;
            placement = null;
            dashTime = buffTime = switchTime = attackTime = 0;
            choices = null;
            ClearCompanionDialogue();
            smokes.Clear();
            scheduled.Clear();
            Array.Clear(reloadTimers, 0, reloadTimers.Length);
            rapidFire = false;
            aerial = descentTime = aerialLift = spin = blessing = stealth = cheerTime = ghostTime = cutinTime = 0;
        }

        void Notice(string message) { notice = message; noticeTime = Time.unscaledTime + 2.6f; }
        int RegionAt(Vector2 point) => 1 + Mathf.FloorToInt(point.magnitude / catalog.regionSize);
        int TierAt(Vector2 point) => Mathf.Min(catalog.regions.Length, RegionAt(point));
        float ScaleAt(Vector2 point, float step, float slope) =>
            Mathf.Pow(step, RegionAt(point) - 1) * (1 + slope * (point.magnitude % catalog.regionSize) / catalog.regionSize);

        bool HubAt(Vector2 point) => point.sqrMagnitude < HubRadius * HubRadius ||
            game.waypoints.Any(w => (w - point).sqrMagnitude < HubRadius * HubRadius);

        Vector2 NearestHub() => game.waypoints.Aggregate(Vector2.zero,
            (nearest, waypoint) => (waypoint - Position).sqrMagnitude < (nearest - Position).sqrMagnitude ? waypoint : nearest);

        static float Next(ref uint seed)
        {
            unchecked
            {
                seed += 0x6D2B79F5;
                uint t = (seed ^ (seed >> 15)) * (1 | seed);
                t ^= t + (t ^ (t >> 7)) * (61 | t);
                return (float)((t ^ (t >> 14)) / 4294967296d);
            }
        }

        static string Pick(Amount[] options, float choice)
        {
            float remaining = options.Sum(option => option.count) * choice;
            foreach (var option in options)
            {
                remaining -= option.count;
                if (remaining <= 0) return option.id;
            }
            return options[options.Length - 1].id;
        }

        void UpdateChunks()
        {
            var center = Vector2Int.FloorToInt(Position / ChunkSize);
            foreach (var key in chunks.Keys.Where(k => Mathf.Abs(k.x - center.x) > 2 || Mathf.Abs(k.y - center.y) > 2).ToArray())
                chunks.Remove(key);
            long now = Now;
            if (game.depleted.RemoveAll(d => d.until <= now) > 0) chunks.Clear();

            for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
            {
                var key = center + new Vector2Int(x, y);
                if (chunks.ContainsKey(key)) continue;
                uint seed;
                unchecked
                {
                    seed = 2166136261u ^ (uint)game.seed;
                    seed = (seed ^ (uint)key.x) * 16777619;
                    seed = (seed ^ (uint)(key.y * 7919)) * 16777619;
                    seed ^= seed >> 13;
                }
                var targets = new List<Target>();
                int count = 2 + Mathf.FloorToInt(Next(ref seed) * 4);
                for (int i = 0; i < count; i++)
                {
                    var point = new Vector2(key.x + Next(ref seed), key.y + Next(ref seed)) * ChunkSize;
                    int tier = TierAt(point);
                    string type = Pick(catalog.regions[tier - 1].nodes, Next(ref seed));
                    var node = catalog.nodes.First(n => n.id == type);
                    string id = $"{key.x},{key.y},{i}";
                    if (point.magnitude < 760 || game.depleted.Any(d => d.id == id) ||
                        targets.Any(t => Vector2.Distance(t.pos, point) < t.radius + node.r + 30)) continue;
                    float hp = node.hp * Mathf.Sqrt(ScaleAt(point, 1.725f, .5f));
                    targets.Add(new Target { id = id, pos = point, node = node, hp = hp, maxHp = hp, radius = node.r, tier = tier, variant = i % 2 });
                }
                chunks.Add(key, targets);
            }
        }

        IEnumerable<Target> Nodes => chunks.Values.SelectMany(chunk => chunk).Where(t => t.hp > 0);
        IEnumerable<Target> Targets => zombies.Where(z => z.hp > 0).Concat(Nodes);

        void Update()
        {
            if (smokeMode) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (placement != null || selectedBuild != null) { placement = null; selectedBuild = null; }
                else if (panel != "강화 선택" && panel != DialoguePanel) Open(panel == null ? "메뉴" : null);
            }
            if (Input.GetKeyDown(KeyCode.C))
            {
                if (GameTabs.Contains(panel)) Open(null);
                else if (panel == null) Open(lastTab);
            }
            if (panel == "가방" && Input.GetKeyDown(KeyCode.F)) DepositAll();
            if (GameTabs.Contains(panel))
            {
                if (Input.GetKeyDown(KeyCode.Q)) Open(GameTabs[(Array.IndexOf(GameTabs, panel) + GameTabs.Length - 1) % GameTabs.Length]);
                if (Input.GetKeyDown(KeyCode.E)) Open(GameTabs[(Array.IndexOf(GameTabs, panel) + 1) % GameTabs.Length]);
            }
            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab)) Toggle("가방");
            if (Input.GetKeyDown(KeyCode.P)) Toggle("강화");
            if (panel == DialoguePanel)
            {
                if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) AdvanceCompanionDialogue();
                return;
            }
            if (panel != null) return;
            for (int i = 0; i < game.characters.Length; i++)
            for (int slot = 0; slot < 3; slot++)
                game.characters[i].cooldown[slot] = Mathf.Max(0, game.characters[i].cooldown[slot] - dt);

            attackTime -= dt;
            characterAction = Mathf.Max(0, characterAction - dt);
            switchTime -= dt;
            buffTime -= dt;
            invulnerable -= dt;
            UpdateVisuals(dt);
            TickAbilities(dt);
            Move(dt);
            UpdateChunks();
            if ((spawnTime -= dt) <= 0) { Spawn(); spawnTime = .4f; }
            TickEnemies(dt);
            TickProjectiles(dt);
            if (Active.hp <= 0) RecoverFromDeath();
            if (InHub)
                for (int i = 0; i < game.characters.Length; i++)
                    game.characters[i].hp = Mathf.Min(MaxHp(i), Mathf.Max(0, game.characters[i].hp) + MaxHp(i) * .04f * dt);
            Produce(dt);
            TickTurrets(dt);
            TickDrops();
            UpdateCompanions();
            if (panel != null) return;
            AutoAttack();

            if (Input.GetKeyDown(KeyCode.Q)) Skill(0);
            if (Input.GetKeyDown(KeyCode.E)) Skill(1);
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) Skill(2);
            if (Input.GetKeyDown(KeyCode.R)) Skill(3);
            if (Input.GetKeyDown(KeyCode.Alpha1)) Switch(game.party[0]);
            if (game.party.Length > 1 && Input.GetKeyDown(KeyCode.Alpha2)) Switch(game.party[1]);
            if (Input.GetKeyDown(KeyCode.F)) Interact();
            if (Input.GetKeyDown(KeyCode.B)) Portal();
            if (Input.GetKeyDown(KeyCode.BackQuote)) Bandage();
            if (Input.GetMouseButtonDown(1)) { placement = null; selectedBuild = null; }
            if (Input.GetMouseButtonDown(0) && (placement != null || selectedBuild != null) && Input.mousePosition.y < Screen.height - 110 * UiScale)
                Place(MouseWorld());

            if (Active.pending > 0)
            {
                choices = catalog.upgrades.Where(u => (u.only < 0 || u.only == game.active) &&
                    (u.max == 0 || Active.Passive(u.k) < u.max)).OrderBy(_ => Random.value).Take(3).ToArray();
                Open("강화 선택");
            }
            if ((saveTime += dt) > 5) { Save(false); saveTime = 0; }
        }

        void Move(float dt)
        {
            var input = new Vector2(
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) -
                (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0) -
                (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0));
            if (input == Vector2.zero) input = touchDirection;
            moving = input.sqrMagnitude > .04f;
            if (moving)
            {
                facing = input.normalized;
                direction = input.y > .25f ? (Mathf.Abs(input.x) > .25f ? 1 : 0) :
                    input.y < -.25f ? (Mathf.Abs(input.x) > .25f ? 3 : 4) : 2;
                flip = input.x < 0;
                animationTime += dt;
            }
            else animationTime = 0;

            if (dashTime > 0)
            {
                MoveDash(dt);
                return;
            }
            Vector2 step = moving ? facing * (MovementSpeed() * dt) : Vector2.zero;
            if (InDescent)
            {
                AimDescent(step, dt);
                return;
            }
            if (!moving) return;
            bool Blocked(Vector2 point) => zombies.Any(z => z.hp > 0 && (z.pos - point).sqrMagnitude < z.radius * z.radius);
            if (ghostTime > 0 || !Blocked(Position + step)) game.position += step;
            else if (!Blocked(Position + new Vector2(step.x, 0))) game.position.x += step.x;
            else if (!Blocked(Position + new Vector2(0, step.y))) game.position.y += step.y;
        }

        float MovementSpeed()
        {
            float speed = 260 * (1 + Active.Passive("move") * .03f);
            if (ghostTime > 0) speed *= 2;
            if ((game.active == 0 && buffTime > 0) || blessing > 0) speed *= 1.5f;
            if (spin > 0) speed *= .7f;
            return speed;
        }

        void Spawn()
        {
            zombies.RemoveAll(z => z.hp <= 0 || (z.pos - Position).sqrMagnitude > 2400 * 2400);
            int target = Position.magnitude < 1200 ? 10 : Mathf.Min(180, 40 + 30 * TierAt(Position));
            for (int i = 0; i < 40 && zombies.Count < target; i++)
            {
                var edge = Random.insideUnitCircle.normalized;
                var point = Position + edge * Mathf.Min(
                    (Screen.width / 2f / WorldScale + 100) / Mathf.Max(.001f, Mathf.Abs(edge.x)),
                    (Screen.height / 2f / WorldScale + 100) / Mathf.Max(.001f, Mathf.Abs(edge.y)));
                if (HubAt(point) || CompanionZone(point)) continue;
                int tier = TierAt(point);
                string id = Pick(catalog.regions[tier - 1].enemies, Random.value);
                var enemy = catalog.enemies.First(z => z.id == id);
                float hp = enemy.hp * ScaleAt(point, 1.725f, .5f);
                zombies.Add(new Target
                {
                    pos = point, enemy = enemy, hp = hp, maxHp = hp, tier = tier,
                    speed = enemy.spd * Random.Range(.9f, 1.1f), radius = enemy.r * 1.3f,
                    damage = enemy.dmg * ScaleAt(point, 1.43f, .3f), attack = Random.Range(.5f, 1.5f)
                });
            }
        }

        void TickEnemies(float dt)
        {
            foreach (var z in zombies)
            {
                if (z.hp <= 0) continue;
                z.attack -= dt;
                z.slowed -= dt;
                if (z.carrier != null) continue;
                if ((z.bound -= dt) > 0) continue;
                Vector2 delta = Position - z.pos;
                if (stealth > 0 && delta.magnitude < 350) continue;
                var smoke = smokes.FirstOrDefault(m => Vector2.Distance(m.point, z.pos) < m.radius);
                if (smoke != null)
                {
                    Vector2 away = (z.pos - smoke.point).normalized;
                    z.pos += away * z.speed * .5f * dt;
                    continue;
                }
                var ranged = z.enemy.shot;
                if (ranged != null && ranged.range > 0 && delta.magnitude < ranged.range && !InHub)
                {
                    if (z.attack <= 0)
                    {
                        Fire(z.pos, delta.normalized, ranged.range + 100, ranged.speed, z.damage, ranged.r, hostile: true);
                        z.attack = ranged.every;
                    }
                    continue;
                }
                Vector2 after = z.pos + delta.normalized * z.speed * (z.slowed > 0 ? .6f : 1) * dt;
                if (CompanionZone(after)) continue;
                var obstacle = game.buildings.FirstOrDefault(b => b.hp > 0 &&
                    Vector2.Distance(after, b.position) < BuildingOf(b).r + z.radius * .75f);
                if (obstacle != null)
                {
                    if (z.attack <= 0) { obstacle.hp = Mathf.Max(0, obstacle.hp - z.damage); z.attack = 1; }
                }
                else if (delta.magnitude > z.radius + 12) z.pos = after;
                else if (z.attack <= 0) { Hurt(z.damage); z.attack = 1; }
            }
        }

        void Fire(Vector2 from, Vector2 heading, float distance, float speed, float damage, float radius = 6,
            bool hostile = false, bool turret = false, int pierce = 0, bool arrow = false, bool drag = false, float snipe = 0)
        {
            shots.Add(new Projectile { pos = from, origin = from, direction = heading, speed = speed, damage = damage,
                distance = distance, radius = radius, hostile = hostile, turret = turret, pierce = pierce,
                arrow = arrow, drag = drag, snipe = snipe });
        }

        void TickProjectiles(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                Vector2 from = shot.pos;
                float travel = Mathf.Min(shot.distance, shot.speed * dt);
                shot.pos += shot.direction * travel;
                shot.distance -= travel;
                foreach (var held in shot.carried) held.pos = shot.pos;
                float DistanceTo(Vector2 p) => Vector2.Distance(p, from + shot.direction *
                    Mathf.Clamp(Vector2.Dot(p - from, shot.direction), 0, travel));
                if (shot.hostile)
                {
                    if (!CompanionZone(Position) && DistanceTo(Position) < shot.radius + 26) { Hurt(shot.damage); shot.distance = 0; }
                }
                else
                {
                    foreach (var target in Targets.Where(t => !shot.hit.Contains(t) && DistanceTo(t.pos) < shot.radius + t.radius)
                        .OrderBy(t => Vector2.Dot(t.pos - from, shot.direction)).ToArray())
                    {
                        shot.hit.Add(target);
                        float damage = shot.damage;
                        if (target.enemy != null && shot.snipe > 0 && Vector2.Distance(shot.origin, target.pos) > 300) damage *= shot.snipe;
                        Hit(target, damage, shot.turret);
                        if (shot.drag && target.enemy != null && target.hp > 0 && target.carrier == null)
                        {
                            target.carrier = shot;
                            target.pos = shot.pos;
                            shot.carried.Add(target);
                        }
                        if (!shot.drag && (target.node != null || shot.pierce-- <= 0)) { shot.distance = 0; break; }
                    }
                }
                if (shot.distance <= 0)
                {
                    foreach (var held in shot.carried)
                    {
                        held.carrier = null;
                        held.bound = Mathf.Max(held.bound, 1);
                        held.pos = shot.pos + Random.insideUnitCircle * 12;
                    }
                    shots.RemoveAt(i);
                }
            }
        }

        Target Aim(float range, Vector2 center, bool cone) => Targets
            .Where(t => Vector2.Distance(t.pos, center) - t.radius <= range &&
                (!cone || Vector2.Dot((t.pos - center).normalized, facing) >= .5f))
            .OrderBy(t => t.node != null).ThenBy(t => (t.pos - center).sqrMagnitude).FirstOrDefault();

        void AutoAttack()
        {
            attackWindup = false;
            if (attackTime > WindupLength || dashTime > 0 || InDescent || reloadTimers[game.active] > 0) return;
            if (attackTime > 0 && characterAction > 0 && actionHero == game.active) return;
            if (attackTime <= 0 && Hero.mag > 0 && Active.magazine <= 0) ReloadNow();
            bool berserk = game.active == 0 && buffTime > 0;
            float reach = Hero.mag > 0 || Hero.bow ? AttackRange : (30 + AttackRange) * (berserk ? 1.5f : 1);
            float arc = game.active == 0 ? 90 : game.active == 2 ? 60 : game.active == 3 ? 9 : rapidFire ? 30 : 0;
            float searchDot = Mathf.Cos((60 + arc) * Mathf.Deg2Rad);
            var target = Targets.Where(t => Vector2.Distance(t.pos, Position) - t.radius <= reach &&
                Vector2.Dot((t.pos - Position).normalized, facing) >= searchDot)
                .OrderBy(t => t.node != null).ThenBy(t => (t.pos - Position).sqrMagnitude).FirstOrDefault();
            if (target == null) return;
            float angle = Mathf.Clamp(Vector2.SignedAngle(facing, target.pos - Position), -60, 60);
            Vector2 aim = Rotate(facing, angle);
            if (attackTime > 0)
            {
                attackWindup = true;
                SetAttackFacing(aim);
                return;
            }
            float speed = (1 + Active.Passive("spd") * .04f) * (cheerTime > 0 && cheerHero == 1 ? 1.3f : 1);
            float damage = Damage;
            attackTime = Hero.attackInterval / speed;
            CharacterAction(aim);
            if (Hero.mag > 0)
            {
                if (rapidFire)
                {
                    for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j += 2)
                        Fire(Position + Vector2.Perpendicular(aim) * (j * 18), Rotate(aim, i * 30), AttackRange,
                            1000 * speed, damage, 6 * RangeFactor, pierce: Active.Passive("pierce"));
                }
                else Fire(Position, aim, AttackRange, 1000 * speed, damage, 6 * RangeFactor, pierce: Active.Passive("pierce"));
                AddGauge(.6f);
                if (--Active.magazine == 0)
                {
                    reloadTimers[game.active] = Hero.reload / speed;
                    if (rapidFire) Active.cooldown[0] = Hero.cooldowns[0] * Mathf.Max(.4f, 1 - Active.Passive("cdr") * .04f);
                    rapidFire = false;
                }
            }
            else if (Hero.bow)
            {
                FireBow(aim, damage, 6 * RangeFactor, false);
                AddGauge(.6f);
            }
            else if (game.active == 3)
            {
                Effect(VisualKind.Thrust, Position, .15f, new Color(.87f, .93f, 1, .36f), reach, aim, 70 * RangeFactor);
                foreach (var t in Targets.Where(t => Vector2.Dot(t.pos - Position, aim) >= 0 &&
                    Vector2.Dot(t.pos - Position, aim) <= reach + t.radius &&
                    Mathf.Abs(Vector2.Dot(t.pos - Position, Vector2.Perpendicular(aim))) <= 35 * RangeFactor + t.radius).ToArray())
                {
                    Hit(t, damage);
                    Push(t, aim, 40 * (1 + Active.Passive("amp") * .15f));
                }
                AddGauge(2);
            }
            else
            {
                float minDot = Mathf.Cos((arc + .6f) * Mathf.Deg2Rad);
                Arc(Position, aim, reach, minDot, damage);
                AddGauge(2);
                if (game.active == 0 && Random.value < .15f * Active.Passive("combo") + (berserk ? .55f : 0))
                    Schedule(.15f, () => { if (game.active == 0) Arc(Position, aim, reach, minDot, Damage * (berserk ? 1 : .5f)); });
            }
        }

        void Burst(Vector2 point, float radius, float multiplier)
        {
            Effect(VisualKind.Ring, point, .38f, Flame, radius);
            foreach (var target in Targets.Where(t => Vector2.Distance(t.pos, point) < radius + t.radius).ToArray())
                Hit(target, Damage * multiplier);
        }

        void Hit(Target target, float damage, bool turret = false)
        {
            if (target.hp <= 0) return;
            bool critical = target.enemy != null && !turret && Random.value < Crit;
            float dealt = target.enemy == null ? damage : damage * (1 - target.enemy.armor) * (critical ? 2 : 1);
            target.hp -= dealt;
            if (target.enemy != null)
                Effect(VisualKind.Text, target.pos + Vector2.down * (target.radius + 38), .9f,
                    critical ? new Color(1, .82f, .29f) : Color.white, caption: Mathf.RoundToInt(dealt) + (critical ? "!" : ""));
            if (target.hp > 0) return;
            float reward = ScaleAt(target.pos, 1.5f, .3f);
            if (target.node != null)
            {
                game.depleted.Add(new Depletion { id = target.id, until = HubAt(target.pos) ? long.MaxValue : Now + 300000 });
                foreach (var loot in target.node.loot)
                    Reward(loot.id, Mathf.RoundToInt(Random.Range(loot.min, loot.max + 1) * reward * (1 + .5f * (target.tier - target.node.home))), target.pos, turret);
                if (!turret && Random.value < .1f)
                    Reward(Random.value < .5f ? "sp_heal" : Random.value < .5f ? "sp_magnet" : "sp_bomb", 1, target.pos, false);
                return;
            }
            RecordCompanionKill(target, !turret);
            if (!turret)
            {
                Active.ult = Mathf.Min(100, Active.ult + 2f / 3);
                Active.experience += Mathf.RoundToInt(2 * reward);
                while (Active.experience >= ExperienceNeeded(Active))
                {
                    Active.experience -= ExperienceNeeded(Active);
                    Active.level++;
                    Active.pending++;
                }
            }
            if (Random.value < Mathf.Min(.57f, .15f * reward)) Reward("cr" + target.tier, 1, target.pos, turret);
        }

        static int ExperienceNeeded(Character c) => 15 + 12 * c.level + c.level * c.level;

        void Reward(string id, int count, Vector2 point, bool turret)
        {
            if (count <= 0) return;
            if (turret) { game.storage.Add(id, count); return; }
            if (drops.Count >= 400) drops.RemoveAt(0);
            drops.Add(new Drop { id = id, count = count, pos = point + Random.insideUnitCircle * 28, expires = Time.unscaledTime + 120 });
        }

        void TickDrops()
        {
            float radius = 100 * (1 + Active.Passive("pickup") * .1f);
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var drop = drops[i];
                if (Time.unscaledTime > drop.expires) { drops.RemoveAt(i); continue; }
                if (Vector2.Distance(Position, drop.pos) > radius) continue;
                drops.RemoveAt(i);
                switch (drop.id)
                {
                    case "note": ReadCompanionNote(drop.note); break;
                    case "sp_heal": Active.hp = Mathf.Min(MaxHp(game.active), Active.hp + MaxHp(game.active) * .35f); break;
                    case "sp_magnet": foreach (var other in drops) other.pos = Position; break;
                    case "sp_bomb": Burst(Position, 540, 8); break;
                    default:
                        drop.count = game.bag.Add(drop.id, drop.count, Capacity);
                        if (drop.count > 0) drops.Insert(i, drop);
                        break;
                }
            }
        }

        int CurrentDefense()
        {
            int armor = Active.armor >= 0 ? catalog.materials[Active.armor].def : 0;
            int defense = armor + Active.Passive("def") * 10 + (game.active == 2 ? 20 : 0);
            if (cheerTime > 0 && cheerHero == 2) defense += 150;
            return Mathf.Min(900, defense);
        }

        void Hurt(float amount)
        {
            if (invulnerable > 0 || InDescent || Active.hp <= 0) return;
            Active.hp -= amount * (blessing > 0 ? .8f : 1) * 100 / (100 + CurrentDefense());
            if (game.active == 2 && Random.value < Active.Passive("counter") * .15f)
            {
                Pulse(AttackRange, 1.5f, 65);
                Active.hp = Mathf.Min(MaxHp(game.active), Active.hp + MaxHp(game.active) * .01f);
            }
            invulnerable = .35f;
            hurtFlash = .16f;
            Effect(VisualKind.Claw, Position, .24f, Blood, heading: facing);
        }

        void RecoverFromDeath()
        {
            int other = Array.FindIndex(game.party, i => i != game.active && game.characters[i].hp > 0);
            if (other >= 0)
            {
                game.active = game.party[other];
                invulnerable = 2;
                return;
            }
            game.bag.Lose(game.difficulty);
            if (game.difficulty == "all") game.bandages = game.scrolls = 0;
            if (game.difficulty == "half") { game.bandages -= game.bandages / 2; game.scrolls -= game.scrolls / 2; }
            var hub = NearestHub();
            game.position = hub + Vector2.down * (hub == Vector2.zero ? -160 : -90);
            for (int i = 0; i < game.characters.Length; i++) game.characters[i].hp = MaxHp(i);
            game.active = game.party[0];
            ResetWorld();
            invulnerable = 2;
            Notice("사망 · 가장 가까운 거점에서 다시 시작해요");
            Save(false);
        }

    }
}
