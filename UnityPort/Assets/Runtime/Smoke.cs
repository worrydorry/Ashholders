using System;
using System.Linq;
using System.IO;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        bool smokeMode;

        void Smoke()
        {
            try
            {
                void Check(bool result, string message)
                {
                    if (!result) throw new InvalidOperationException(message);
                }

                Check(game.position == new Vector2(0, 160), "Starting position");
                Check(game.party.SequenceEqual(new[] { game.starter }) && game.characters.Count(c => c.joined) == 1, "Random solo starter");
                Check(game.companions.Count == 4 && game.companions.All(c => RegionAt(c.position) == c.region), "Companion quests in regions one to three");
                Check(RegionAt(new Vector2(8999, 0)) == 1 && RegionAt(new Vector2(9000, 0)) == 2, "Ashholders region boundaries");
                game = Progress.New(catalog, 0);
                Check(game.buildings.Count == 51 && game.buildings.All(b => b.hp == 400), "Starting walls");
                Check(game.characters.Select(c => c.hp).SequenceEqual(new[] { 160f, 110f, 200f, 180f, 120f }), "Starting health");
                Check(catalog.regions.Length == 6 && catalog.recipes.Length == 32, "Original regional and recipe counts");

                game.seed = 12345;
                UpdateChunks();
                var sample = chunks[new Vector2Int(1, 0)];
                var expected = new[] { new Vector2(1501.8039f, 155.3588f), new Vector2(979.3782f, 479.3307f),
                    new Vector2(930.2409f, 788.4722f), new Vector2(964.2502f, 299.1423f) };
                Check(sample.Count == expected.Length, "Original fixed-seed chunk size");
                for (int i = 0; i < sample.Count; i++)
                    Check(sample[i].node.id == "tree" && Vector2.Distance(sample[i].pos, expected[i]) < .001f, "Original fixed-seed node");

                var target = sample[0];
                Hit(target, target.hp + 1);
                Check(game.depleted.Any(d => d.id == target.id) && drops.Any(d => d.id == "wood"), "Harvest and depletion");
                game.bag.Add("cloth", 2, Capacity);
                Craft(catalog.recipes.First(r => r.outItems?.Any(o => o.id == "bandage") == true));
                Check(game.bandages == 1 && game.bag.Count("cloth") == 0, "Bandage crafting");
                Active.hp = 40;
                Bandage();
                Check(Mathf.Abs(Active.hp - 104) < .001f && game.bandages == 0, "Original bandage healing");
                game.storage.Add("wood", 100);
                var saved = JsonUtility.ToJson(game);
                Check(Restore(saved) && game.storage.Count("wood") == 100 && game.seed == 12345, "Save round trip");
                Check(!Restore("{}") && game.seed == 12345, "Invalid save leaves state intact");

                Check(art["player0"].height == 700 && art["player1"].width == 1040 && art["buildings"].width >= 3100, "Unscaled sprite atlas dimensions");
                Check(new[] { "crossbow_h", "turret_h", "turret2_h", "rubble1", "rubble2" }
                    .All(id => structures.TryGetValue(id, out var part) && part.rect.Length == 4), "Original structure sprite parts");
                Check(art["portraits"].width == 1200 && art["player4"].width >= 1520 && catalog.icons.Any(icon => icon.id == "w0_0"), "Portrait and equipment assets");
                Check(heroAtlas != null && heroFraming?.Length == 5 &&
                    heroFraming.All(frame => frame.portrait.width > 0 && frame.splash.width > 0) &&
                    Enumerable.Range(0, 5).All(HasHeroIllustration),
                    "All five redesigned character illustrations and portrait crops are loaded");
                Skill(0);
                Check(visuals.Exists(effect => effect.kind == VisualKind.Ring), "Katana skill creates its attack ring");
                UpdateVisuals(1);
                Check(visuals.Count == 0, "Attack visuals expire");
                var candidate = game.companions.First(c => c.hero == 4);
                game.position = candidate.position;
                UpdateCompanions();
                Check(candidate.met && candidate.accepted && panel == DialoguePanel, "Meet the longbow recruit");
                while (panel == DialoguePanel) AdvanceCompanionDialogue();
                var enemy = catalog.enemies.First(e => e.id == candidate.enemy);
                for (int i = 0; i < candidate.need; i++)
                    Hit(new Target { enemy = enemy, hp = 1, pos = Position, tier = candidate.region }, 100);
                Check(candidate.kills == candidate.need, "Quest counts matching kills");
                UpdateCompanions();
                while (panel == DialoguePanel) AdvanceCompanionDialogue();
                Check(candidate.joined && game.characters[4].joined && game.waypoints.Contains(candidate.position + new Vector2(70, 0)),
                    "Quest report recruits longbow and grants waypoint");
                game.party = new[] { 0, 4 };
                Switch(4);
                Skill(0); Skill(1); Skill(2);
                Check(shots.Count == 6 && shots.All(s => s.arrow && s.drag) && smokes.Count == 1 && dashTime > 0, "Longbow Q, E and Shift");
                Check(Mathf.Abs(shots[0].distance - 975) < .001f, "Longbow piercing-arrow reach");
                Active.ult = 100;
                Skill(3);
                Check(scheduled.Count == 15 && Active.ult == 0, "Longbow arrow rain");
                string native = JsonUtility.ToJson(game);
                Check(Restore(native) && game.party.Contains(4) && game.companions.First(c => c.hero == 4).joined, "Recruitment save round trip");

                var previousBuild = Progress.New(catalog, 0);
                previousBuild.version = 1;
                previousBuild.characters = previousBuild.characters.Take(4).ToArray();
                previousBuild.party = new[] { 0, 1 };
                Check(Restore(JsonUtility.ToJson(previousBuild)) && game.version == 2 &&
                    game.characters.Take(4).All(c => c.joined) && !game.characters[4].joined,
                    "Existing Unity v1 save retains its four unlocked characters");

                Check(ScaleForViewport(3840, 2160) > 3 && ScaleForViewport(1920, 1080) < 2 &&
                    ScaleForViewport(844, 390) >= .55f, "UI grows for UHD and fits narrow displays");
                Check(gameplaySprites?.Length == 5 && gameplaySprites.All(sprite => sprite.texture != null &&
                    sprite.cuts.Length == 6 && sprite.tops.Length == 5 && sprite.bottoms.Length == 5 &&
                    sprite.cuts[0] >= 0 && sprite.cuts[^1] <= sprite.texture.width &&
                    Enumerable.Range(0, 5).All(i => sprite.cuts[i + 1] > sprite.cuts[i] &&
                        sprite.tops[i] >= 0 && sprite.bottoms[i] > sprite.tops[i] && sprite.bottoms[i] <= sprite.texture.height)),
                    "Five redesigned directional gameplay sprite sheets load with valid atlas rectangles");
                Check(gameplaySprites.All(sprite => sprite.motion != null && sprite.motionRows?.Length == 5 &&
                    sprite.motionRows[0] >= 0 && sprite.motionRows[^1] <= sprite.motion.height &&
                    Enumerable.Range(0, 4).All(i => sprite.motionRows[i + 1] > sprite.motionRows[i])),
                    "All five walk and attack sheets load with valid row bounds");
                Check(Enumerable.Range(0, 5).Select(i => WalkFrame((i + .5f) / WalkFramesPerSecond))
                    .SequenceEqual(new[] { 0, 1, 2, 3, 0 }), "The walk animation loops through four distinct frames");
                Check(AttackFrame(0, ActionLength) == 1 && AttackFrame(4, ActionLength) == 2 &&
                    AttackFrame(0, 0) == 3 && AttackFrame(4, 0) == 3, "Attacks start at contact or release and recover");
                Check(Resources.Load<Shader>("Gameplay/GameplaySprite") != null, "Continuous sprite animation shader is available");

                ResetWorld();
                game.active = 2;
                game.party = new[] { 2 };
                game.position = Vector2.zero;
                Active.ult = 100;
                Skill(3);
                Check(aerial > 0 && Active.ult == 0, "Sword and Shield becomes airborne");
                AimDescent(new Vector2(40, 0), .05f);
                Check(Position.x == 40, "Sword and Shield can steer while airborne");
                SetLandingTarget(new Vector2(180, 220));
                Skill(3);
                Check(descentTime > 0 && descentTarget == new Vector2(180, 220), "Second R locks the selected destination");
                AimDescent(Vector2.zero, .16f);
                Check(!InDescent && Position == new Vector2(180, 220) && scheduled.Count == 6 &&
                    visuals.Any(effect => effect.caption == "holy_field"), "Landing reaches the target and starts the damage field");

                ResetWorld();
                game.active = 0;
                Active.ult = 100;
                Skill(3);
                Check(scheduled.Count == 6, "Katana storm triggers six ticks");
                ResetWorld();
                game.active = 1;
                Active.ult = 100;
                Skill(3);
                TickAbilities(.001f);
                Check(shots.Count == 2 && Vector2.Dot(shots[0].direction, shots[1].direction) < -.99f,
                    "Revolver ultimate fires an opposite pair");
                ResetWorld();
                game.active = 3;
                Active.ult = 100;
                Skill(3);
                Check(scheduled.Count >= 15, "Wrench ultimate schedules repeated hits and a finisher");

                var args = Environment.GetCommandLineArgs();
                int fixture = Array.IndexOf(args, "-outpost-browser-save");
                if (fixture >= 0 && fixture + 1 < args.Length)
                {
                    Check(Restore(File.ReadAllText(args[fixture + 1])), "Load an original Ashholders v3 export");
                    Check(game.seed == 12345 && game.characters.Length == 5 && game.party.SequenceEqual(new[] { 4 }) &&
                        game.companions.Count == 4 && game.companions.Any(c => c.accepted && c.kills == 7) &&
                        game.noteFor == 1 && game.storage.Count("wood") == 215 && game.characters[4].Passive("snipe") == 1,
                        "Browser v3 state and companion progress preserved");
                }
                Debug.Log("OutpostZero smoke passed: Ashholders baseline, region boundaries, recruitment, longbow abilities, assets and save round trips.");
                Application.Quit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Application.Quit(1);
            }
        }
    }
}
