using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BorrowedKey.Editor
{
    // This menu exercises the gameplay API in Play Mode with both classes.
    [InitializeOnLoad]
    public static class DungeonPlaytest
    {
        const string Flag="Dungeon.Playtest";
        static DungeonGame game; static Vector2 walk;
        static int run, lastRoom, steps; static bool traded,phase,sawSummon,bound,backtracked,checkedChest;
        static readonly bool[] skills=new bool[3];
        static float lastAction, captureAt, started, nextRoute;
        static string lastTag;
        static int reportedState=-1;
        static Vector2 toPoint, routed;
        static string Dir=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"Builds","DungeonPlaytest",
            SessionState.GetBool("Dungeon.MageTrades", false) ? "MageTrades" : "KnightTrades");
        static string Log=>Path.Combine(Dir,"results.txt");
        static DungeonPlaytest()
        {
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag,false)){
                    run=SessionState.GetInt("Dungeon.Run",0);ResetRun();EditorApplication.update-=Tick;EditorApplication.update+=Tick;
                }
                if(state==PlayModeStateChange.ExitingPlayMode)EditorApplication.update-=Tick;
            };
        }
        [MenuItem("Dungeon/Playtest both classes")]
        public static void Begin() => Begin(false);

        [MenuItem("Dungeon/Playtest both classes (Mage buys at inn)")]
        public static void MageTrades() => Begin(true);

        static void Begin(bool mageTrades)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            SessionState.SetBool("Dungeon.MageTrades",mageTrades);
            EditorSceneManager.OpenScene(DungeonEditorTools.ScenePath);
            Directory.CreateDirectory(Dir);File.WriteAllText(Log,"Unity Play Mode / dungeon acceptance run\n");
            SessionState.SetBool(Flag,true);SessionState.SetInt("Dungeon.Run",0);
            EditorApplication.isPlaying=true;
        }
        static void Note(string s){File.AppendAllText(Log,s+Environment.NewLine);}
        static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
        static void Snap(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Dir,name+".png"));}

        static IEnumerator<int> chapterRoute;
        static int lastFrame, firstVolume;
        static bool checkedCoffer;
        // Swap routes with the second menu command so each class also escapes unarmed.
        static bool BuysWeapons => game.IsMage == SessionState.GetBool("Dungeon.MageTrades",false);
        static string chapterStep;
        static T SceneItem<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectOfType<T>(true);
        static T Reference<T>(UnityEngine.Object owner, string key) where T : UnityEngine.Object =>
            (T)new SerializedObject(owner).FindProperty(key).objectReferenceValue;

        static void CheckStairs(string notice)
        {
            var room = game.Room;
            room.Places.Single(p => p.kind == UseKind.Escape).Use();
            Check(!game.CanAdvance && game.Room == room && game.State == GameState.Exploring && game.Notice == notice, "Stair lock: " + notice);
        }

        // Compare live instances as well as their contents on each side of the fade.
        static Action Snapshot()
        {
            var hero = game.Hero;
            var bag = hero.Bag;
            var stats = hero.Stats;
            int health = hero.Health, gold = bag.Gold, kills = game.FoesFallen, chests = game.ChestsOpened;
            float mana = hero.Mana;
            var weapon = bag.Weapon;
            var armour = bag.Armour;
            var items = bag.Counts.ToArray();
            var cooldowns = hero.ReadyIn.ToArray();
            var opened = game.rooms.SelectMany(r => r.Places ?? Array.Empty<WorldInteract>()).Where(p => p.Used).ToArray();
            var camera = game.View;
            var music = game.GetComponents<AudioSource>().Single(s => s.loop);
            return () =>
            {
                Check(cooldowns.SequenceEqual(hero.ReadyIn), "Ability cooldowns survive travel");
                Check(game.Hero == hero && game.Hero.Bag == bag && hero.Stats == stats, "Hero identity");
                Check(hero.Health == health && Mathf.Approximately(hero.Mana, mana) && bag.Gold == gold, "Resources");
                Check(bag.Weapon == weapon && bag.Armour == armour && bag.Counts.Count == items.Length &&
                      items.All(i => bag.Count(i.Key) == i.Value), "Equipment and inventory");
                Check(game.FoesFallen == kills && game.ChestsOpened == chests && opened.All(p => p.Used), "Run progress");
                Check(Camera.allCamerasCount == 1 && game.View == camera &&
                      UnityEngine.Object.FindObjectsOfType<AudioSource>().Single(s => s.loop) == music, "Camera and music");
                var theme = game.Room.InCastle ? "castleMusic" : "lanternMusic";
                Check(music.clip && music.clip == Reference<AudioClip>(game, theme), "Location music: " + theme);
                Check(!SceneItem<Projectile>() && !game.Boss && !game.Room.GetComponentInChildren<Enemy>(), "Safe arrival");
                Check(Vector2.Distance(hero.Feet, game.Room.arrival.position) < .1f &&
                      Vector2.Dot(hero.Facing, game.Room.arrival.up) > .99f, "Spawn position and facing");
                bool noticeOK = game.chapter.InTavern ? game.Notice == "Tavern checkpoint reached" : string.IsNullOrEmpty(game.Notice);
                Check(!game.chapter.curtain.gameObject.activeSelf && !game.Nearest && noticeOK,
                      "Fade and stale prompts cleared");
            };
        }

        static IEnumerable<int> Approach(WorldInteract target)
        {
            chapterStep = "approach " + target.name;
            nextRoute = 0;
            float start = Time.realtimeSinceStartup;
            while (game.Nearest != target)
            {
                Check(game.State == GameState.Exploring && Time.realtimeSinceStartup - start < 22, chapterStep + " at " + game.Hero.Feet);
                Navigate(target.transform.position);
                yield return 0;
            }
            walk = Vector2.zero;
            yield return 0;
            Check(game.Nearest == target, "Nearest interaction changed");
        }

        static void TestPrices(ItemData[] stock)
        {
            foreach (var item in stock)
            {
                var bag = new Inventory(game.Hero.Stats);
                if (item.kind == ItemKind.Weapon)
                {
                    bag.Add(item.id);
                    Check(bag.Count(item.id) == 0, "Loot cannot award weapons");
                }
                bag.Add("key");
                Check(!bag.Sell(bag.Catalog["key"]), "Keep quest key");
                bag.AddGold(item.buyPrice - 1);
                Check(!bag.Buy(item) && bag.Count(item.id) == 0, "One gold short");
                bag.AddGold(1);
                if (!item.Fits(bag.Hero))
                {
                    Check(!bag.Buy(item) && bag.Gold == item.buyPrice, "Wrong class");
                    continue;
                }
                Check(bag.Buy(item) && bag.Gold == 0 && bag.Count(item.id) == 1, "Exact funds");
                if (item.kind == ItemKind.Healing || item.kind == ItemKind.Mana)
                {
                    Check(bag.Sell(item) && bag.Gold == item.sellPrice && bag.Count(item.id) == 0, "Sell potion");
                    continue;
                }
                Check(bag.Equip(item) && !bag.Sell(item), "Equipped protection");
                bag.AddGold(item.buyPrice);
                Check(bag.Buy(item), "Buy spare");
                Check(bag.Sell(item) && bag.Gold == item.sellPrice && bag.Count(item.id) == 1 && !bag.Sell(item), "Sell spare only");
            }
        }

        static IEnumerator<int> Journey()
        {
            var c = game.chapter;
            var hero = game.Hero;
            var bag = hero.Bag;
            var ui = SceneItem<GameplayHUDController>();
            var modal = SceneItem<ModalController>();
            var shop = SceneItem<InnShopController>();
            string prefix = hero.Stats.role + "-";
            var compare = Snapshot();
            var stairs = game.Nearest;
            stairs.Use();
            stairs.Use();
            Check(game.State == GameState.Transition && Time.timeScale == 0, "Stairs start one unscaled fade");
            while (game.State == GameState.Transition) yield return 0;
            compare();
            Check(game.Room == c.forest && game.State == GameState.Dialogue && game.LineNumber == 1 &&
                  game.LineCount == 13 && game.CurrentLine.speaker == "Narrator", "Automatic introduction");
            yield return 0;
            Check(!Reference<GameObject>(ui,"bossStatusPanel").activeInHierarchy, "Hide boss bar");
            Check(!hero.AttackBasic(Vector2.up) && !hero.Ability(0,Vector2.up), "No combat during dialogue");
            Snap(prefix+"forest");
            yield return 0;
            for (int i = 0; i < c.kenny.lines.Length; i++)
            {
                Check(!c.MetKenny && game.CurrentLine.text == c.kenny.lines[i].text, "Kenny line " + i);
                if (i == 4) { Snap(prefix+"kenny"); yield return 0; }
                game.Advance();
                yield return 0;
            }
            Check(c.MetKenny && game.State == GameState.Exploring && game.Objective == c.forest.objectiveDone, "Path objective");
            var kenny = c.forest.Places.Single(p => p.kind == UseKind.Kenny);
            foreach (var frame in Approach(kenny)) yield return frame;
            kenny.Use();
            Check(game.LineCount == 1 && game.CurrentLine.text == c.kenny.reminder && bag.Count("key") == 1, "Kenny reminder");
            game.Advance();
            var door = c.forest.Places.Single(p => p.kind == UseKind.InnDoor);
            float start = Time.time;
            Time.timeScale = 2;
            foreach (var frame in Approach(door)) yield return frame;
            Note($"PASS stair locks, persistence, Kenny and {Time.time-start:F1}s forest walk (game time)");
            Check(door.Prompt == "Enter The Last Lantern", "Inn prompt");
            Snap(prefix+"entrance");
            yield return 0;
            compare = Snapshot();
            door.Use();
            Check(door.openSprite && door.visual.sprite == door.openSprite && game.State == GameState.Transition, "Door opens before fade");
            yield return 0;
            Snap(prefix+"exterior-open");
            while (game.State == GameState.Transition) yield return 0;
            compare();
            Check(c.InTavern && game.HasTavernCheckpoint && game.State == GameState.Exploring && c.Count == 0 && !c.MetInnkeeper, "Tavern arrival");
            yield return 0;
            Check(!hero.AttackBasic(Vector2.up) && !hero.Ability(0,Vector2.up), "No combat in tavern");
            Snap(prefix+"inn");
            yield return 0;
            var north = c.tavern.Places.Single(p => p.kind == UseKind.NorthRoad);
            var counter = c.tavern.Places.Single(p => p.kind == UseKind.Innkeeper);
            var visitors = c.patrons.ToArray();
            if (game.IsMage) Array.Reverse(visitors);
            for (int i = 0; i < visitors.Length; i++)
            {
                Check(north.closedSprite && north.visual.sprite == north.closedSprite && !north.highlight.activeSelf, "North closed at " + i);
                var person = visitors[i];
                var target = c.tavern.Places.Single(p => p.speaker == person);
                foreach (var frame in Approach(target)) yield return frame;
                target.Use();
                for (int j = 0; j < person.lines.Length; j++)
                {
                    Check(game.State == GameState.Dialogue && game.LineNumber == j+1 && game.CurrentLine.text == person.lines[j].text &&
                          c.Count == i && person.marker.activeSelf, "Patron counted early or line skipped");
                    yield return 0;
                    if (j == 2) { Snap(prefix+person.displayName); yield return 0; }
                    game.Advance();
                }
                Check(c.Heard(person.id) && !person.marker.activeSelf && c.Count == i+1 && c.Ready == (i == 2) &&
                      north.highlight.activeSelf == c.Ready && north.visual.sprite == (c.Ready ? north.openSprite : north.closedSprite), "Patron state and door");
                if (i == 2)
                {
                    Check(game.State == GameState.Dialogue && game.LineCount == 1 && game.CurrentLine.text == c.thought.text, "Hero thought");
                    game.Advance();
                }
                yield return 0;
                target.Use();
                Check(game.State == GameState.Dialogue && game.LineCount == 1 && game.CurrentLine.text == person.reminder, "Patron reminder");
                game.Advance();
                Check(c.Count == i+1 && game.State == GameState.Exploring, "Repeated visit");
                if (i == 1)
                {
                    foreach (var frame in Approach(north)) yield return frame;
                    north.Use();
                    Check(!c.Ready && game.State == GameState.Exploring && game.Notice.Contains(c.Progress), "Door locked at 2/3");
                    yield return 0;
                    Snap(prefix+"locked");
                    yield return 0;
                }
            }
            Note("PASS arrival, unique conversations, reminders, markers, thought and door: " + string.Join(", ",visitors.Select(p=>p.name)));
            foreach (var frame in Approach(north)) yield return frame;
            Check(north.Prompt == "Set out for battle" && string.IsNullOrEmpty(game.Notice), "Leave without shopping or stale notices");
            north.Use();
            yield return 0;
            Check(game.State == GameState.ConfirmDeparture && !c.Leaving && Time.timeScale == 0, "Explicit confirmation");
            Snap(prefix+"confirm");
            yield return 0;
            modal.ReturnToMainMenu();
            Check(game.State == GameState.Exploring && c.Ready, "Stay");
            north.Use();
            game.Cancel();
            Check(game.State == GameState.Exploring && c.Ready, "Escape cancels departure");
            game.Cancel();
            yield return 0;
            modal.PrimaryAction();
            Check(c.Ready && game.State == GameState.Exploring, "Pause and resume");
            foreach (var frame in Approach(counter)) yield return frame;
            Check(counter.Prompt == "Talk to the Innkeeper" && hero.Feet.y < counter.transform.position.y + .5f, "Customer side");
            counter.Use();
            Check(game.State == GameState.Dialogue && game.LineCount == 4, "Innkeeper introduction");
            for (int j = 0; j < 4; j++) { yield return 0; game.Advance(); }
            yield return 0;
            yield return 0;
            Check(game.State == GameState.Shop && c.MetInnkeeper && shop.panel.activeInHierarchy, "Inn shop");
            var stock = shop.hud.Stock;
            Check(shop.shopkeeper.text == "Innkeeper" && !shop.ask.gameObject.activeInHierarchy, "Innkeeper controls");
            Check(stock.Length == 6 && stock.Take(4).All(it => it.kind == ItemKind.Weapon && it.id.StartsWith("inn_")) &&
                  stock[4].id == "red" && shop.rows.Length == stock.Length &&
                  shop.rows.All(r => r.icon.sprite && r.select.gameObject.activeInHierarchy), "Stock and icons");
            TestPrices(stock);
            var plate = stock[5];
            shop.rows[5].select.onClick.Invoke();
            Check(plate.kind == ItemKind.Armour && plate.affinity == Affinity.Any && plate.power == 6 &&
                  shop.preview.sprite == PixelArt.Get("Icons/" + plate.icon) && shop.power.text.Contains("+6 DEF"), "Shared armour");
            Snap(prefix+"inn-armour");
            yield return 0;
            int index = Array.FindIndex(stock, it => it.Fits(bag.Hero) && it.buyPrice == 80);
            shop.rows[Array.FindIndex(stock,it=>!it.Fits(bag.Hero))].select.onClick.Invoke();
            Check(!shop.action.interactable && shop.reason.text.Length > 0, "Class disabled");
            int costly = Array.FindIndex(stock, it => it.Fits(bag.Hero) && it.buyPrice > bag.Gold);
            if (costly >= 0)
            {
                shop.rows[costly].select.onClick.Invoke();
                Check(!shop.action.interactable && shop.reason.text.Contains("gold"), "Explain insufficient funds");
            }
            shop.rows[index].select.onClick.Invoke();
            Check(shop.action.interactable && shop.preview.sprite, "Affordable weapon");
            Snap(prefix+"shop");
            yield return 0;
            var item = stock[index];
            int gold = bag.Gold;
            bool purchase = BuysWeapons;
            if (purchase)
            {
                shop.action.onClick.Invoke();
                shop.action.onClick.Invoke();
                Check(bag.Count(item.id) == 1 && bag.Gold == gold - item.buyPrice && bag.Weapon != item, "Single purchase");
                yield return 0;
                if (bag.Gold < stock[4].buyPrice) Check(bag.Sell(bag.Catalog["ruby"]), "Fund potion");
                BuyHealing(shop);
                Snap(prefix+"inn-potion");
                yield return 0;
            }
            shop.sell.onClick.Invoke();
            yield return 0;
            Snap(prefix+"sell");
            yield return 0;
            shop.close.onClick.Invoke();
            yield return 0;
            Check(game.State == GameState.Exploring && counter.Prompt == "Trade with the Innkeeper", "Close shop");
            counter.Use();
            Check(game.State == GameState.Shop && c.Count == 3, "Direct repeat shop");
            yield return 0;
            game.Cancel();
            Check(game.State == GameState.Exploring, "Escape closes shop");
            if (purchase)
            {
                game.To(GameState.Inventory);
                var old = bag.Weapon;
                Check(bag.Equip(item) && hero.Attack == item.power && bag.Count(old.id)>0 && !bag.Sell(item), "Total attack and retain old weapon");
                yield return 0;
                Snap(prefix+"inventory");
                yield return 0;
                game.To(GameState.Exploring);
                yield return 0;
                yield return 0;
                Check(Reference<UnityEngine.UI.Image>(ui,"attackIcon").sprite == PixelArt.Get("Icons/"+item.icon), "Attack icon");
            }
            else
            {
                Check(gold == bag.Gold, "No purchase required");
                CheckUnarmed(hero);
            }
            Note("PASS stock, class, exact funds, shortfall, selling, protection, reopen and " + (purchase ? "equip + icon" : "no purchase"));
            foreach (var frame in Approach(north)) yield return frame;
            Snap(prefix+"unlocked");
            yield return 0;
            north.Use();
            yield return 0;
            compare = Snapshot();
            modal.PrimaryAction();
            c.Leave();
            Check(game.State == GameState.Transition && c.Leaving, "Confirmed departure");
            while (game.State == GameState.Transition) yield return 0;
            compare();
            Check(!c.Leaving && game.BossDead && game.VaultClaimed, "Travel preserves dungeon flags");
            int chests = game.rooms.Sum(r => r.GetComponentsInChildren<WorldInteract>(true)
                .Count(p => p.kind == UseKind.Chest || p.kind == UseKind.HiddenChest || p.kind == UseKind.Vault));
            Check(phase && skills.All(x=>x) && traded && backtracked && checkedChest && game.ChestsOpened == chests,
                "Dungeon coverage (" + game.ChestsOpened + "/" + chests + " chests)");
            Check(bag.Count(run==1?"lastlight":"oath")==0 && bag.Count("heart")==1 && bag.Count("key")==1,
                "Quest items without an escape weapon");
            Note("PASS " + hero.Stats.role + " dungeon 6/6, merchant, coffer, three skills, phase II, Kenny, patrons, Stay, Escape and Leave. Dungeon summon seen " + sawSummon);
            foreach (int frame in CastleRoute(prefix, ui)) yield return frame;
        }

        static IEnumerable<int> CastleRoute(string prefix, GameplayHUDController ui)
        {
            var c = game.castle;
            var hero = game.Hero;
            var bag = hero.Bag;
            var bossPanel = Reference<GameObject>(ui, "bossStatusPanel");
            var portrait = Reference<UnityEngine.UI.Image>(SceneItem<DialogueController>(), "speakerPortrait");
            chapterStep = "entrance";
            Check(game.Room == c.entrance && game.Room.Peaceful && game.Room.Alive == 0 && game.Room.Places.Length == 1 &&
                game.State == GameState.Dialogue && game.LineCount == 1 && game.CurrentLine.speaker == "You" &&
                game.CurrentLine.text == "The Dark King's castle. I made it. No turning back now.", "Single arrival");
            yield return 0;
            Snap(prefix+"castle-1");
            yield return 0;
            game.Advance();
            Check(!hero.AttackBasic(Vector2.up) && !hero.Ability(0, Vector2.up) && game.InputLocked, "Arrival input suppressed");
            yield return 0;
            var hallDoor = c.entrance.Places.Single();
            Check(game.CanAdvance && hallDoor.Prompt == "Enter the Hall of Bones" && !hero.AttackBasic(Vector2.up), "Entrance safe");
            foreach (int f in Approach(hallDoor)) yield return f;
            hallDoor.Use();

            chapterStep = "bones";
            var room = c.bones;
            Check(game.Room == room && !room.Peaceful && !game.Boss && room.Alive == 2 &&
                room.Enemies.All(e => e.Caster && !e.IsBoss && e.Health == e.Caster.health && e.Health > 90 &&
                    e.Caster.hexPeriod < 2.5f && e.Caster.summonPeriod < 7.5f && e.GetComponent<ActorView>().size > 1) &&
                game.Objective.EndsWith("0/2"), "Two strengthened castle casters");
            var casters = room.Enemies.OrderBy(e=>e.transform.position.x).ToArray();
            var chest = room.Places.Single(p=>p.kind == UseKind.Supplies);
            var south = room.Places.Single(p=>p.kind == UseKind.Return);
            var north = room.Places.Single(p=>p.kind == UseKind.Forward);
            int potions = bag.Count("red"), chests = game.ChestsOpened, gold = bag.Gold, kills = game.FoesFallen;
            north.Use();
            south.Use();
            Check(game.Room == room && south.seal.activeSelf && north.seal.activeSelf && !game.CanAdvance, "Both passages sealed");
            game.ClearNotice();
            yield return 0;
            Check(!bossPanel.activeInHierarchy, "No caster boss bar");
            Snap(prefix+"castle-2");
            yield return 0;
            if (!BuysWeapons)
            {
                foreach (int f in Approach(chest)) yield return f;
                Check(chest.Prompt == "Open the chest", "Supplies prompt");
                int hp = hero.Health;
                chest.Use();
                chest.Use();
                Check(chest.Used && !chest.Available && chest.visual.sprite == chest.openSprite && bag.Count("red") == potions + 3 &&
                    game.ChestsOpened == chests+1 && hp == hero.Health && gold == bag.Gold && game.Notice == "+3 Healing Potions",
                    "Single stack increment during combat");
                CheckUnarmed(hero);
                yield return 0;
                Check(Reference<UnityEngine.UI.Text>(ui, "healthPotionCount").text == (potions+3).ToString(), "Hotbar potion count");
                Snap(prefix+"supplies");
                yield return 0;
            }

            // One route kills during a pending cast. The other uses the hero's attacks.
            if (BuysWeapons)
            {
                int first = game.IsMage ? 1 : 0;
                var victim = casters[first];
                var other = casters[1-first];
                while (!victim.Caster.Pending)
                {
                    Check(game.State == GameState.Exploring, "Waiting for first summon");
                    yield return 0;
                }
                var survivor = other.Caster.Servant;
                victim.Take(1000);
                Check(!victim.Caster.Pending && game.Objective.EndsWith("1/2") && !game.CanAdvance &&
                    (!survivor || room.Enemies.Contains(survivor)), "Only deceased caster interrupted");
                while (!other.Caster.Servant)
                {
                    Check(game.State == GameState.Exploring, "Remaining caster survives");
                    yield return 0;
                }
                Check(room.Alive == 2 && other.Caster.Servant.Summoner == other.Caster, "Living summon ownership");
                other.Take(1000);
            }
            else
            {
                bool sawBoth = false;
                float from = Time.time;
                while (c.CastersSlain < 2)
                {
                    Check(game.State == GameState.Exploring && room.Alive <= 4, "Summon cap");
                    foreach (var owner in room.Enemies.Where(e => e.Caster))
                        Check(room.Enemies.Count(e=>e.Summoner == owner.Caster) + (owner.Caster.Pending ? 1 : 0) <= 1, "Individual summon cap");
                    if (room.Alive == 4) sawBoth = true;
                    if (Time.time - from > 3.55f || sawBoth) Fight();
                    else if (hero.Health < hero.Stats.health * .55f) hero.Drink(false);
                    yield return 0;
                }
                Check(sawBoth, "Both skeletons alive concurrently");
            }
            walk = Vector2.zero;
            Check(game.FoesFallen == kills+2 && room.Alive == 0 && game.Objective.EndsWith("2/2") &&
                gold == bag.Gold && !north.seal.activeSelf && !south.seal.activeSelf && !room.GetComponentInChildren<Projectile>(),
                "No summon rewards or surviving attacks");
            while (game.Objective.EndsWith("2/2")) yield return 0;
            Check(game.Objective == "Enter the Throne Room" && game.CanAdvance && north.Prompt == game.Objective, "Ward broken");
            foreach (int f in Approach(south)) yield return f;
            south.Use();
            Check(game.Room == c.entrance && game.State == GameState.Exploring && !game.Nearest, "No arrival replay");
            foreach (int f in Approach(hallDoor)) yield return f;
            hallDoor.Use();
            int now = bag.Count("red");
            if (chest.Used) chest.Use();
            Check(game.Room == room && room.Alive == 0 && game.CanAdvance && chest.Used == !BuysWeapons &&
                now == bag.Count("red") && game.ChestsOpened == chests + (BuysWeapons ? 0 : 1), "Revisit without respawn or refill");
            Note("PASS owned summons, ward, backtracking and " + (chest.Used ? "one +3 stack" : "unopened chest"));
            foreach (int f in Approach(north)) yield return f;
            north.Use();
            chapterStep = "throne";
            var king = game.Boss;
            Check(game.Room == c.throne && king && king.King && king.Health == king.King.health && king.Health > 1050 &&
                king.GetComponent<ActorView>().size > 1.52f && king.King.approachSpeed > 1.8f && king.King.chargeSpeed > 10 &&
                king.King.recovery < 1.2f && king.King.bridgeRecovery < 1.3f && king.King.fanRecovery < 1.5f &&
                !game.CanAdvance && game.State == GameState.Dialogue && game.LineCount == 2 && game.CurrentLine.speaker == "Dark King" &&
                game.CurrentLine.text == "You again! Do you even remember the people you fought for at Greyford?", "Throne exchange");
            var guards = game.Room.Enemies.Where(e => e.IsOrc).OrderBy(e => e.transform.position.x).ToArray();
            Check(game.Room.Alive == 3 && guards.Length == 2 &&
                guards[0].transform.position.x < king.transform.position.x && guards[1].transform.position.x > king.transform.position.x,
                "Two orcs flank the Dark King");
            yield return 0;
            Check(portrait.sprite && portrait.sprite == c.portrait && Time.timeScale == 0, "King portrait, combat frozen");
            Snap(prefix+"castle-3");
            yield return 0;
            game.Advance();
            Check(game.CurrentLine.speaker == "You" && game.CurrentLine.text == "I met them again. They're why I'm here.", "Hero reply");
            yield return 0;
            game.Advance();
            foreach (int f in Battle(prefix, king, ui)) yield return f;
            Check(game.State == GameState.Transition && c.Won && game.BossDead && game.VaultClaimed &&
                game.FoesFallen == kills+5 && game.Boss == null && game.Room.Alive == 0, "Both guards and the king defeated");
            int wonHP = hero.Health;
            while (game.State == GameState.Transition) yield return 0;
            Check(!bossPanel.activeInHierarchy && !game.Room.GetComponentInChildren<Projectile>() && hero.Health == wonHP &&
                game.State == GameState.Dialogue && game.LineCount == 4 && c.daylight.color.a > .8f, "Dawn and clear arena");
            if (!BuysWeapons) CheckUnarmed(hero);
            var oldGame = game;
            var volume = game.MasterVolume;
            for (int i = 0; i < 4; i++)
            {
                yield return 0;
                Check(game.LineNumber == i+1 && game.CurrentLine.speaker == "Narrator" && game.CurrentLine.text == c.epilogue[i].text &&
                    !portrait.transform.parent.gameObject.activeSelf, "Narrator card " + i);
                if (i == 3)
                {
                    Snap(prefix+"ending");
                    float hold = Time.realtimeSinceStartup + .7f;
                    while (Time.realtimeSinceStartup < hold) yield return 0;
                    Check(game.State == GameState.Dialogue && game.LineNumber == 4, "Last card holds");
                }
                game.Advance();
            }
            Check(game.State == GameState.Transition, "Automatic fade");
            while (game == oldGame) yield return 0;
            yield return 0;
            Check(game.State == GameState.Title && !game.Hero && !game.HasTavernCheckpoint && game.MasterVolume == volume &&
                !game.castle.Won && game.castle.CastersSlain == 0 && !game.BossDead && !game.VaultClaimed &&
                game.ChestsOpened == 0 && game.FoesFallen == 0 && game.rooms.All(r => !r.Visited), "Clean title and retained volume");
            Snap(prefix+"title-return");
            Note("PASS " + prefix + "all phases, dawn, four cards, title and audio");
            run++;
            SessionState.SetInt("Dungeon.Run", run);
            ResetRun();
        }

        static IEnumerable<int> Battle(string prefix, Enemy boss, GameplayHUDController ui)
        {
            var king = boss.King;
            var hero = game.Hero;
            var label = Reference<UnityEngine.UI.Text>(ui, "bossNameText");
            var captured = new HashSet<int>();
            bool paused = false, fan = false, reverse = false, bridge = false;
            bool burst = BuysWeapons && game.IsMage;
            int lastHP = boss.Health;
            var previous = DarkKing.Move.Dead;
            Vector2 dodge = hero.Feet;
            while (!game.castle.Won)
            {
                Check(game.State == GameState.Exploring && Time.timeScale == 1, "Normal speed " + king.Action);
                Check(boss.Health <= lastHP, "Continuous health");
                lastHP = boss.Health;
                var at = (Vector2)boss.transform.position - game.Room.Origin;
                Check(Mathf.Abs(at.x) <= game.Room.halfSize.x - .43f && Mathf.Abs(at.y) <= game.Room.halfSize.y - .43f,
                    "Boss within walls");
                var action = king.Action;
                bool warning = action == DarkKing.Move.Lane || action == DarkKing.Move.Sweep ||
                    action == DarkKing.Move.Bridge || action == DarkKing.Move.Reverse || action == DarkKing.Move.Fan;
                if (warning && captured.Add(king.Phase))
                {
                    yield return 0;
                    Check(label.text == boss.BossTitle && label.gameObject.activeInHierarchy, "Phase bar " + king.Phase);
                    Snap(prefix+"phase-"+king.Phase);
                    yield return 0;
                }
                if (warning && !paused)
                {
                    float remaining = king.Remaining;
                    game.Cancel();
                    yield return 0;
                    yield return 0;
                    Check(game.State == GameState.Paused && king.Remaining == remaining, "Warning pauses");
                    game.Cancel();
                    paused = true;
                }
                bridge |= action == DarkKing.Move.Bridge;
                fan |= action == DarkKing.Move.Fan;
                reverse |= action == DarkKing.Move.Reverse;
                if (hero.Health < hero.Stats.health * .6f) hero.Drink(false);
                var target = game.Room.Enemies.Find(e => e.IsOrc) ?? boss;
                var delta = (Vector2)target.transform.position - hero.Feet;
                var aim = target.Centre - hero.Centre;
                // Commit to one dodge when the warning appears. Recalculating the side
                // from the moving hero makes the test turn back into the attack.
                if (warning && action != previous)
                {
                    Vector2 forward = king.LockedAim;
                    Vector2 side = Vector2.Perpendicular(forward);
                    if (Vector2.Dot(side, game.Room.Origin - hero.Feet) < 0) side = -side;
                    dodge = hero.Feet + side * 1.48f;
                    if (action == DarkKing.Move.Sweep || action == DarkKing.Move.Reverse)
                        dodge = (Vector2)boss.transform.position - forward * .65f + side * .68f;
                    if (action == DarkKing.Move.Bridge)
                        dodge = new Vector2(king.BridgeCentre, hero.Feet.y);
                    if (action == DarkKing.Move.Fan)
                        dodge = hero.Feet - forward * 1.35f + side * .86f;
                }
                previous = action;
                if (warning) walk = Vector2.ClampMagnitude((dodge - hero.Feet) * 6, 1);
                else walk = delta.magnitude > (game.IsMage ? 3.5f : .84f) ? delta.normalized : Vector2.zero;
                if (target.IsOrc)
                {
                    if (game.IsMage || aim.magnitude < 1.5f) hero.AttackBasic(aim);
                }
                else if (burst && king.Phase < 3 && captured.Contains(king.Phase) && !king.Protected)
                {
                    int before = king.Phase;
                    boss.Take(9999);
                    boss.Take(9999);
                    int threshold = boss.MaxHealth * (before == 1 ? 65 : 30) / 100;
                    Check(king.Phase == before + 1 && boss.Health == threshold && king.Protected, "Burst gate");
                }
                else if ((!burst || king.Phase == 3) && (king.Phase < 3 || fan || boss.Health > hero.Attack * 2))
                {
                    if (game.IsMage || aim.magnitude < 1.7f) hero.AttackBasic(aim);
                }
                yield return 0;
            }
            walk = Vector2.zero;
            Check(paused && captured.Count == 3 && bridge && reverse && fan, "Signatures and warning captures");
        }

        static void ResetRun()
        {
            chapterRoute=null;lastFrame=-1;checkedCoffer=false;chapterStep="";
            game=null;walk=Vector2.zero;lastRoom=-1;traded=false;phase=false;sawSummon=false;bound=false;backtracked=false;checkedChest=false;
            Array.Clear(skills,0,skills.Length);steps=0;lastAction=0;nextRoute=0;
            lastTag="";reportedState=-1;captureAt=Time.realtimeSinceStartup+.4f; started=Time.realtimeSinceStartup;
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying)return;
            try{
                EditorApplication.QueuePlayerLoopUpdate();
                if(game==null){game=UnityEngine.Object.FindObjectOfType<DungeonGame>();if(!game)return;}
                if(Time.realtimeSinceStartup-started>360f)throw new Exception("Timeout in "+(game.Room?game.Room.roomName:game.State.ToString())+" at "+(game.Hero?game.Hero.Feet.ToString():"menu"));
                if(Time.realtimeSinceStartup<captureAt || lastFrame==Time.frameCount)return;
                lastFrame=Time.frameCount;
                if(chapterRoute!=null)
                {
                    if(!chapterRoute.MoveNext())chapterRoute=null;
                    return;
                }
                if(reportedState!=(int)game.State){reportedState=(int)game.State;
                    if(game.State==GameState.Waking || game.State==GameState.Shop)Note(game.State.ToString());}
                switch(game.State){
                    case GameState.Title:
                        Check(!game.chapter.MetKenny && !game.chapter.MetInnkeeper && game.chapter.Count==0 && !game.chapter.Ready,"New run resets chapter");
                        if(run==0)firstVolume=game.MasterVolume;
                        else Check(firstVolume==game.MasterVolume,"Volume retained");
                        if(steps==0)Note($"Fresh menu at {Screen.width} x {Screen.height}");
                        Check(game.DungeonStages==6 && game.rooms.Count(r=>r.Peaceful)==3 && game.rooms.Where(r=>r.InCastle).Select(r=>r.castleStage).SequenceEqual(new[]{1,2,3}),"Dungeon numbering");
                        if(steps==0 && run==0){Snap("01-title");steps++;captureAt=Time.realtimeSinceStartup+.22f;return;}
                        game.Choose();break;
                    case GameState.ChooseClass:
                        if(steps==1 && run==0){Snap("02-classes");steps++;captureAt=Time.realtimeSinceStartup+.17f;return;}
                        game.StartRun(run==1?HeroClass.Mage:HeroClass.Knight);break;
                    case GameState.Waking:break;
                    case GameState.Dialogue:
                        if(lastTag!="intro" && game.Room.doorRule==DoorRule.CellGate && !game.HasKey){lastTag="intro";Snap("03-cell");captureAt=Time.realtimeSinceStartup+.16f;return;}
                        game.Advance();break;
                    case GameState.Shop:
                        if(!traded){chapterRoute=Trade();return;}
                        game.To(GameState.Exploring);break;
                    case GameState.Exploring:
                        Time.timeScale=4;Play();break;
                    case GameState.Defeated:
                        Check(run==2,"Unexpected death in "+game.Room.roomName);
                        Note("PASS defeat");game.Restart(true);run=3;SessionState.SetInt("Dungeon.Run",run);ResetRun();break;
                }
            }catch(Exception ex){Note("FAIL "+chapterStep+" "+ex);Finish();}
        }
        static void Finish()
        {
            SessionState.SetBool(Flag,false);EditorApplication.update-=Tick;EditorApplication.isPlaying=false;
        }
        static void CheckUnarmed(PlayerHero hero)
        {
            var bag = hero.Bag;
            Check(!bag.Weapon && !bag.Counts.Keys.Any(id => bag.Catalog[id].kind == ItemKind.Weapon), "No free weapons");
            Check(hero.Attack == hero.Stats.baseAttack && hero.Attack > 0, "Unarmed damage");
        }

        static void BuyHealing(InnShopController shop)
        {
            var bag = game.Hero.Bag;
            int gold = bag.Gold, count = bag.Count("red");
            int row = Array.FindIndex(shop.hud.Stock, it => it.id == "red");
            shop.rows[row].select.onClick.Invoke();
            Check(shop.action.interactable && shop.preview.sprite && shop.power.text.Contains("+45 health"), "Healing potion shown");
            shop.action.onClick.Invoke();
            shop.action.onClick.Invoke();
            Check(bag.Count("red") == count+1 && bag.Gold == gold-12, "One potion, one charge");
        }

        static IEnumerator<int> Trade()
        {
            chapterStep = "dungeon merchant";
            var hero = game.Hero;
            var bag = hero.Bag;
            var shop = SceneItem<InnShopController>();
            var stock = shop.hud.Stock;
            string prefix = hero.Stats.role + "-";
            yield return 0;
            CheckUnarmed(hero);
            Check(shop.panel.activeInHierarchy && shop.shopkeeper.text == "Merchant" && shop.ask.gameObject.activeInHierarchy, "Merchant Canvas");
            Check(stock.Select(it => it.id).SequenceEqual(new[]{"sunsword","moonstaff","red","blue","coat"}) &&
                  shop.rows.Count(r => r.select.gameObject.activeInHierarchy) == stock.Length &&
                  shop.rows.Take(stock.Length).All(r => r.icon.sprite && r.select.gameObject.activeInHierarchy), "Dungeon stock");
            TestPrices(stock);
            Snap(prefix+"dungeon-shop");
            yield return 0;
            shop.ask.onClick.Invoke();
            yield return 0;
            Check(game.State == GameState.Dialogue && !shop.panel.activeInHierarchy && game.CurrentLine.text == Story.MerchantLore[0].text, "Ask about key");
            game.Advance();
            yield return 0;
            Check(game.State == GameState.Shop && shop.panel.activeInHierarchy, "Return from merchant dialogue");
            shop.sell.onClick.Invoke();
            int gold = bag.Gold;
            var clasp = bag.Catalog["scrap"];
            shop.rows.Single(r => r.select.gameObject.activeInHierarchy && r.title.text.StartsWith(clasp.title)).select.onClick.Invoke();
            shop.action.onClick.Invoke();
            Check(bag.Gold == gold + clasp.sellPrice, "Sell clasp");
            yield return 0;
            shop.buy.onClick.Invoke();
            shop.rows[game.IsMage ? 0 : 1].select.onClick.Invoke();
            Check(!shop.action.interactable && !shop.hud.Trade(bag.Catalog["inn_frostedge"]), "Class and location lock");
            int index = game.IsMage ? 1 : 0;
            var weapon = stock[index];
            if (BuysWeapons)
            {
                shop.rows[index].select.onClick.Invoke();
                gold = bag.Gold;
                shop.action.onClick.Invoke();
                shop.action.onClick.Invoke();
                Check(bag.Count(weapon.id) == 1 && !bag.Weapon && bag.Gold == gold-weapon.buyPrice, "One purchase, manual equip");
                yield return 0;
            }
            BuyHealing(shop);
            Snap(prefix+"dungeon-potion");
            yield return 0;
            while (bag.Gold >= bag.Catalog["red"].buyPrice)
            {
                BuyHealing(shop);
                yield return 0;
            }
            Check(!shop.action.interactable && !bag.Buy(weapon), "Reject unaffordable purchase");
            shop.close.onClick.Invoke();
            yield return 0;
            Check(game.State == GameState.Exploring && !shop.panel.activeInHierarchy, "Close dungeon shop");
            game.To(GameState.Inventory);
            if (BuysWeapons)
                Check(bag.Equip(weapon) && hero.Attack == weapon.power && !bag.Sell(weapon), "Equip damage and protection");
            else CheckUnarmed(hero);
            if (bag.Count("charm") > 0) Check(bag.Equip(bag.Catalog["charm"]), "Equip defence");
            yield return 0;
            Snap(prefix+"dungeon-inventory");
            yield return 0;
            game.Cancel();
            traded = true;
            Note("PASS unarmed start and chests, merchant Canvas, lore, selling, class lock, potion, armour and funds");
        }
        static IEnumerator<int> TavernRetry()
        {
            var previous = game;
            game.GateOpen = true;
            game.EnterRoom(game.chapter.tavern.index, true);
            foreach (var patron in game.chapter.patrons)
            {
                game.chapter.Speak(patron);
                while (game.State == GameState.Dialogue) game.Advance();
            }
            var bag = game.Hero.Bag;
            var plate = bag.Catalog["inn_stormplate"];
            bag.AddGold(plate.buyPrice);
            Check(bag.Buy(plate) && bag.Equip(plate), "Equip before checkpoint");
            game.EnterRoom(game.castle.bones.index, true);
            while (game.State == GameState.Dialogue) game.Advance();
            game.Room.Places.Single(p => p.kind == UseKind.Supplies).Use();
            Check(bag.Count("red") == 3, "Castle loot collected after checkpoint");
            game.Defeat();
            yield return 0;
            SceneItem<ModalController>().PrimaryAction();
            while (game == previous) yield return 0;
            yield return 0;
            Check(game.State == GameState.Exploring && game.chapter.InTavern && game.chapter.Ready &&
                game.GateOpen && game.Hero.Health == game.Hero.Stats.health && game.Hero.Bag.Armour == plate &&
                game.Hero.Bag.Count("red") == 0 && game.ChestsOpened == 0 && !game.castle.bones.Visited,
                "Retry restores the tavern and resets the castle");
            Note("PASS tavern checkpoint, equipment, patrons and castle reset");
            Note("ALL CHECKS PASSED");
            Finish();
        }

        static void Play()
        {
            var hero=game.Hero;var room=game.Room;
            if(!traded)CheckUnarmed(hero);
            if(!bound){hero.ReadMovement=()=>walk;bound=true;}
            if (run == 2)
            {
                if (room != game.castle.throne) game.EnterRoom(game.castle.throne.index, true);
                else if (Time.timeSinceLevelLoad > 1f) hero.Take(1000);
                return;
            }
            if (run == 3)
            {
                Check(hero.Health == hero.Stats.health && !game.HasKey && room.index == 0 && !game.HasTavernCheckpoint, "Fresh retry");
                Note("PASS same-class restart, fresh health and progression");
                chapterRoute = TavernRetry();
                return;
            }
            if(lastRoom!=room.index){
                // Rooms are recognised by their door rule and contents, not by number, so adding rooms keeps this test working.
                int previous=lastRoom;
                lastRoom=room.index;nextRoute=0;walk=Vector2.zero;Note(hero.Stats.role+" entered "+(lastRoom+1)+" "+room.roomName);
                int shop=Array.FindIndex(game.rooms,r=>r.doorRule==DoorRule.Merchant);
                if (room.doorRule == DoorRule.CellGate)
                {
                    var gate = room.Places.Single(p => p.kind == UseKind.CellGate);
                    Check(!game.CanAdvance && !game.GateOpen && gate.barrier.enabled && gate.closedSprite &&
                        gate.visual.sprite == gate.closedSprite && gate.openSprite, "Cell starts locked with the new door");
                }
                if(previous>=0 && previous<lastRoom && game.rooms[previous].doorRule==DoorRule.CellGate){
                    var gate=game.rooms[previous].Places.First(p=>p.kind==UseKind.CellGate);
                    Check(!gate.barrier.enabled && gate.Used && gate.visual.enabled && gate.visual.sprite == gate.openSprite,
                        "The open doorway stays visible and passable");
                }
                if(room.doorRule==DoorRule.ClearEnemies && previous<lastRoom && room.Alive>0)
                    Check(!game.CanAdvance,"Door sealed while enemies remain in "+room.roomName);
                if(traded && !backtracked && lastRoom==shop-1){
                    Check(room.Alive==0,"Return trip preserves "+room.roomName);
                    backtracked=true;Note("PASS return door and persistent cleared room");
                }
                if(room.doorRule==DoorRule.Merchant)Check(game.CanAdvance==game.MetMerchant && room.Alive==0,"Safe shop and audience gate");
                if(room.doorRule==DoorRule.Boss){Check(!game.BossDead && !room.Places.First(p=>p.kind==UseKind.Vault).Available,"Boss reward is gated");Check(room.DungeonStage==6 && game.DungeonStages==6,"Sanctum is 6/6");
                    CheckStairs("Locked! Defeat the Necromancer first.");Snap("06-sanctum");}
            }
            if(room.Alive>0){Fight();return;}
            if(room.doorRule==DoorRule.Boss && game.BossDead && !checkedCoffer)
            {
                CheckStairs("Open the ritual chest before you go.");
                checkedCoffer=true;
            }
            if(hero.Health<hero.Stats.health*.75f && hero.Bag.Count("red")>1)hero.Drink(false);
            if(!checkedChest && game.Nearest && game.Nearest.kind==UseKind.Chest && game.Nearest.Used){
                int gold=hero.Bag.Gold,opened=game.ChestsOpened;game.Nearest.Use();
                Check(gold==hero.Bag.Gold && opened==game.ChestsOpened,"Chest cannot pay twice");checkedChest=true;
            }
            UseKind next;
            if(room.doorRule==DoorRule.CellGate && !game.HasKey)next=UseKind.Key;
            else if(room.doorRule==DoorRule.CellGate && !game.GateOpen)next=UseKind.CellGate;
            else if(room.Places.Any(p=>p.kind==UseKind.Chest && !p.Used))next=UseKind.Chest;
            else if(room.Places.Any(p=>p.kind==UseKind.HiddenChest && !p.Used))next=UseKind.HiddenChest;
            else if(room.doorRule==DoorRule.Merchant && !traded)next=UseKind.Merchant;
            else if(room.doorRule==DoorRule.Merchant && !backtracked)next=UseKind.Return;
            else if(room.doorRule==DoorRule.Boss)next=game.VaultClaimed?UseKind.Escape:UseKind.Vault;
            else next=UseKind.Forward;
            var place=room.Places.First(p=>p.kind==next && !p.Used);
            if(game.Nearest==place && Time.unscaledTime>lastAction+.08f){walk=Vector2.zero;lastAction=Time.unscaledTime;
                if(next==UseKind.Escape)chapterRoute=Journey();
                else if (next == UseKind.Vault)
                {
                    var bag = hero.Bag;
                    int gold = bag.Gold;
                    place.Use();
                    Check(bag.Gold == gold+90 && bag.Count("heart") == 1, "Coffer rewards");
                    if (BuysWeapons)
                        Check(bag.Counts.Where(pair => bag.Catalog[pair.Key].kind == ItemKind.Weapon).Sum(pair => pair.Value) == 1 &&
                              bag.Weapon.id == (game.IsMage ? "moonstaff" : "sunsword"), "Only purchased weapon after coffer");
                    else CheckUnarmed(hero);
                    Note("PASS coffer grants 90 G and Graveheart, " + (BuysWeapons ? "kept merchant weapon" : "still unarmed"));
                }
                else place.Use();
                return;}
            Navigate(place.transform.position);
        }
        static void Fight()
        {
            var hero=game.Hero;var room=game.Room;
            var enemy=room.Enemies.OrderBy(e=>Vector2.Distance(e.Centre,hero.Centre)).First();
            Vector2 aim=enemy.Centre-hero.Centre;float dist=aim.magnitude;Vector2 dir=aim.normalized;
            if(hero.Health<hero.Stats.health*.54f)hero.Drink(false);
            if(game.IsMage && hero.Mana<28)hero.Drink(true);
            if(game.Boss && game.Boss.SecondPhase){phase=true;if(room.Alive>1)sawSummon=true;}
            bool clear=room.LineOpen(hero.Centre,enemy.Centre);
            float range=game.IsMage?4.0f:1.06f;
            if(!clear||dist>range)Navigate(enemy.transform.position);
            else if(game.IsMage && dist<2.1f)walk=room.Steer(hero.Feet,-dir,1);
            else walk=Vector2.zero;
            foreach(var hazard in room.GetComponentsInChildren<DarkRitual>())
                if(Vector2.Distance(hazard.transform.position,hero.Feet)<1.48f){
                    Vector2 away=hero.Feet-(Vector2)hazard.transform.position;
                    walk=room.Steer(hero.Feet,away.sqrMagnitude>.01f?away.normalized:Vector2.Perpendicular(dir),1);break;}
            if(clear && dist<(game.IsMage?7f:1.5f))hero.AttackBasic(dir);
            if(clear && dist<(game.IsMage?7f:1.87f))skills[0]|=hero.Ability(0,dir);
            if(dist<(game.IsMage?2.48f:2.1f))skills[1]|=hero.Ability(1,dir);
            if(game.IsMage || (clear && dist<2.8f && dist>.5f))skills[2]|=hero.Ability(2,dir);
        }
        // Find a corridor for the same Rigidbody2D motor used by keyboard input.
        static void Navigate(Vector2 target)
        {
            Vector2 from=game.Hero.Feet;var room=game.Room;
            if(room.LineOpen(from,target,.27f)){walk=(target-from).normalized;return;}
            if(Time.time<nextRoute && Vector2.Distance(target,toPoint)<.28f && Vector2.Distance(from,routed)>.17f){
                walk=(routed-from).normalized;return;}
            nextRoute=Time.time+.27f;toPoint=target;
            const float spacing=.42f;var origin=room.Origin-room.halfSize+Vector2.one*.29f;
            int nx=Mathf.FloorToInt((2*room.halfSize.x-.58f)/spacing)+1,ny=Mathf.FloorToInt((2*room.halfSize.y-.58f)/spacing)+1;
            Func<int,Vector2> world=id=>origin+new Vector2(id%nx,id/nx)*spacing;
            int sx=Mathf.Clamp(Mathf.RoundToInt((from.x-origin.x)/spacing),0,nx-1),sy=Mathf.Clamp(Mathf.RoundToInt((from.y-origin.y)/spacing),0,ny-1);
            int start=sy*nx+sx,best=start;float bestDist=(target-world(start)).sqrMagnitude;
            var prev=new int[nx*ny];for(int i=0;i<prev.Length;i++)prev[i]=-1;prev[start]=start;
            var q=new Queue<int>();q.Enqueue(start);
            int[] dx={1,0,-1,0},dy={0,1,0,-1};
            while(q.Count>0){
                int cur=q.Dequeue();Vector2 p=world(cur);float d=(p-target).sqrMagnitude;
                if(d<bestDist){best=cur;bestDist=d;if(d<.11f)break;}
                for(int i=0;i<4;i++){
                    int x=cur%nx+dx[i],y=cur/nx+dy[i];if(x<0||x>=nx||y<0||y>=ny)continue;
                    int n=y*nx+x;if(prev[n]>=0||!room.LineOpen(p,world(n),.265f))continue;
                    prev[n]=cur;q.Enqueue(n);
                }
            }
            if(best==start){walk=(target-from).normalized;return;}
            while(prev[best]!=start && !room.LineOpen(from,world(best),.265f))best=prev[best];
            routed=world(best);walk=(routed-from).normalized;
        }
    }
}
