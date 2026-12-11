using System;
using System.Linq;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        Structure inspectedStructure;

        int Have(string id)
        {
            if (id == "bandage") return game.bandages;
            if (id == "portal") return game.scrolls;
            return game.bag.Count(id) + (InHub ? game.storage.Count(id) : 0);
        }

        bool CanPay(Amount[] cost) => cost.All(c => Have(c.id) >= c.count);

        void Pay(Amount[] cost)
        {
            foreach (var item in cost)
            {
                int left = (int)item.count;
                if (InHub) left = game.storage.Take(item.id, left);
                game.bag.Take(item.id, left);
            }
        }

        Building BuildingOf(Structure b) => catalog.buildings.First(d => d.id == b.id);

        float BuildingHp(Structure b) => BuildingOf(b).hp * (1 + .2f * (b.level - 1)) *
            (b.position.magnitude < HubRadius ? 2 : 1);

        void Produce(float time)
        {
            foreach (var b in game.buildings)
            {
                var definition = BuildingOf(b);
                if (b.hp <= 0 || string.IsNullOrEmpty(definition.prod)) continue;
                b.production += time;
                int count = Mathf.FloorToInt(b.production / 60);
                if (count == 0) continue;
                b.production -= count * 60;
                game.storage.Add(definition.prod, count);
            }
        }

        void TickTurrets(float dt)
        {
            foreach (var b in game.buildings)
            {
                var definition = BuildingOf(b);
                if (b.hp <= 0 || definition.range <= 0 || (b.position - Position).sqrMagnitude > 2200 * 2200) continue;
                b.attack -= dt;
                if (b.attack > 0) continue;
                var target = Aim(definition.range, b.position, false);
                if (target == null) continue;
                Vector2 direction = (target.pos - b.position).normalized;
                b.heading = Vector2.SignedAngle(Vector2.right, direction);
                Fire(b.position + direction * (definition.width * .47f), direction, definition.range + 30, 1000,
                    definition.dmg * (1 + .25f * (b.level - 1)), turret: true);
                b.attack = definition.rate / (1 + .15f * (b.level - 1));
            }
        }

        bool CanCraft(Recipe recipe)
        {
            if (!InHub && recipe.cat != "소모품") return false;
            if (!CanPay(recipe.cost)) return false;
            if (recipe.furnace && !HasStation("furnace")) return false;
            if (recipe.refinery && !HasStation("refinery")) return false;
            return true;
        }

        bool HasStation(string id) => game.buildings.Any(b => b.id == id && b.hp > 0 &&
            (b.position - NearestHub()).sqrMagnitude < HubRadius * HubRadius);

        void Craft(Recipe recipe)
        {
            if (!CanCraft(recipe)) return;
            if (!string.IsNullOrEmpty(recipe.build))
            {
                placement = recipe;
                Open(null);
                return;
            }
            foreach (var output in recipe.outItems)
                if (output.id != "bandage" && output.id != "portal" &&
                    !game.bag.CanFit(output.id, (int)output.count, Capacity) && !InHub)
                { Notice("가방이 가득 찼어요"); return; }

            Pay(recipe.cost);
            foreach (var output in recipe.outItems)
            {
                int count = (int)output.count;
                if (output.id == "bandage") game.bandages += count;
                else if (output.id == "portal") game.scrolls += count;
                else
                {
                    int left = game.bag.Add(output.id, count, Capacity);
                    if (left > 0) game.storage.Add(output.id, left);
                }
            }
            Notice(recipe.n);
        }

        static Vector2 Snap(Vector2 position) => new(Mathf.Round(position.x / 64) * 64, Mathf.Round(position.y / 64) * 64);

        bool CanPlace(Vector2 position)
        {
            if (placement == null)
            {
                if (string.IsNullOrEmpty(selectedBuild)) return false;
                int tier = selectedBuild[2] - '0';
                return !HubAt(position) && RegionAt(position) <= tier &&
                    game.bag.Count(selectedBuild) > 0 &&
                    game.waypoints.All(p => Vector2.Distance(p, position) >= HubRadius * 2) &&
                    position.magnitude >= HubRadius * 2;
            }
            return CanCraft(placement) && HubAt(position) && position.magnitude > 108 &&
                game.waypoints.All(w => Vector2.Distance(w, position) > 108) &&
                game.buildings.All(b => Vector2.Distance(b.position, position) >= 59) &&
                Nodes.All(o => Vector2.Distance(o.pos, position) > o.radius + 24);
        }

        void Place(Vector2 position)
        {
            position = Snap(position);
            if (!CanPlace(position)) { Notice("여기에는 설치할 수 없어요"); return; }
            if (placement == null)
            {
                game.bag.Take(selectedBuild, 1);
                game.waypoints.Add(position);
                selectedBuild = null;
            }
            else
            {
                Pay(placement.cost);
                var building = new Structure { id = placement.build, position = position };
                building.hp = BuildingHp(building);
                game.buildings.Add(building);
                placement = null;
            }
            Save(false);
        }

        void Interact()
        {
            var companion = NearbyCompanion();
            if (companion != null) { TalkTo(companion); return; }
            var hub = NearestHub();
            var building = game.buildings.OrderBy(b => (b.position - Position).sqrMagnitude)
                .FirstOrDefault(b => Vector2.Distance(b.position, Position) < BuildingOf(b).r + 68);
            if (Vector2.Distance(Position, hub) <= 190) Open("이동");
            else if (building != null) { inspectedStructure = building; Open("구조물"); }
            else Notice("거점이나 구조물에 가까이 가세요");
        }

        void Bandage()
        {
            if (game.bandages <= 0 || Active.hp >= MaxHp(game.active)) return;
            game.bandages--;
            Active.hp = Mathf.Min(MaxHp(game.active), Active.hp + MaxHp(game.active) * .4f);
        }

        void Portal()
        {
            if (game.portalUses > 0)
            {
                game.position = InHub ? game.portal : new Vector2(0, 160);
                game.portalUses--;
            }
            else if (!InHub && game.scrolls > 0)
            {
                game.scrolls--;
                game.portal = Position;
                game.portalUses = 1;
                game.position = new Vector2(0, 160);
            }
            else return;
            ResetWorld();
            Save(false);
        }
    }
}
