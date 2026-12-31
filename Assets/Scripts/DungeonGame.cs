using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedKey
{
    public enum GameState { Title, ChooseClass, Waking, Exploring, Dialogue, Inventory, Shop, Paused, Defeated, Transition = 10, ConfirmDeparture, Guide }

    [DefaultExecutionOrder(-50)]
    public sealed class DungeonGame : MonoBehaviour
    {
        public Camera View;
        public DungeonRoom[] rooms;
        public LanternChapter chapter;
        public CastleChapter castle;
        public bool InputLocked => Time.frameCount == DialogueFrame;
        public int DungeonStages { get; private set; }
        public int DialogueFrame { get; private set; } = -1;
        public PlayerHero[] heroPrefabs;
        public Enemy[] enemyPrefabs;
        public Projectile projectilePrefab;
        public ClassData[] classes;
        [SerializeField] private MenuVolumeBar volumeBar;
        [Header("Location music")]
        [SerializeField] AudioClip dungeonMusic, lanternMusic, castleIntro, castleMusic;
        public GameState State { get; private set; }
        public DungeonRoom Room { get; private set; }
        // Player 1. In single player the only hero; in co-op it also holds the shared gold and items.
        public PlayerHero Hero { get; private set; }
        // Player 2 in local co-op, otherwise null.
        public PlayerHero Partner { get; private set; }
        public bool Coop => Partner;
        public IEnumerable<PlayerHero> Heroes
        {
            get
            {
                if (Hero) yield return Hero;
                if (Partner) yield return Partner;
            }
        }
        // Enemies go after the closest hero who is still standing.
        public PlayerHero Target(Vector2 from)
        {
            PlayerHero best = null; float closest = float.MaxValue;
            foreach (var h in Heroes)
            {
                if (h.Down) continue;
                float d = (h.Feet - from).sqrMagnitude;
                if (d < closest) { closest = d; best = h; }
            }
            return best ? best : Hero;
        }
        public Vector2 PartyFeet => Partner ? (Hero.Feet + Partner.Feet) / 2 : Hero.Feet;
        [Header("Local co-op (keyboard only)")]
        public HeroKeys player1Keys = HeroKeys.Player1();
        public HeroKeys player2Keys = HeroKeys.Player2();
        // Unity keeps the keys an open scene first saw, so changed defaults in HeroKeys would never arrive.
        // Raise this number whenever the defaults change: every copy of the scene then takes the new keys once.
        // (Keys someone changed in the Inspector after that are kept.)
        const int DefaultKeysVersion = 3;
        [SerializeField, HideInInspector] int keysVersion;
        void UpgradeKeys()
        {
            if (keysVersion >= DefaultKeysVersion) return;
            player1Keys = HeroKeys.Player1();
            player2Keys = HeroKeys.Player2();
            keysVersion = DefaultKeysVersion;
        }
        void OnValidate() => UpgradeKeys();
        [Header("Training yard (optional, before the run)")]
        [Tooltip("Room with the TrainingYard script. Not in the Rooms list, so it never counts as a dungeon room.")]
        public DungeonRoom trainingRoom;
        public TrainingYard Training => trainingRoom ? trainingRoom.GetComponent<TrainingYard>() : null;
        public bool InTraining => Room && trainingRoom && Room == trainingRoom;
        // Attacks and skills are off until the cell gate is open, except in the training yard.
        public bool CanFight => GateOpen || InTraining;
        [Tooltip("Seconds a standing hero must stay next to a downed partner to help them up.")]
        public float reviveSeconds = 2f;
        public WorldInteract Nearest { get; private set; }
        // Who is standing next to Nearest, and the key they press to use it.
        public PlayerHero NearestBy { get; private set; }
        public string InteractKey => NearestBy && NearestBy.Keys != null ? HeroKeys.Name(NearestBy.Keys.interact) : "F";
        // Every player's bag. In co-op each player has their own; rewards go into both.
        public IEnumerable<Inventory> Bags => Heroes.Select(h => h.Bag);
        public Enemy Boss => Room ? Room.Enemies.Find(e => e.IsBoss) : null;
        public bool IsMage => Hero && Hero.Stats.role==HeroClass.Mage;
        // Story lines and the dialogue portrait use this hero: in co-op whoever last used something
        // (opened a door, talked to someone), otherwise Player 1.
        PlayerHero speaker;
        public PlayerHero Speaker => Coop && speaker ? speaker : Hero;
        public bool SpeakerIsMage => Speaker && Speaker.IsMage;
        public string SpeakerName => !Speaker ? "You" : Coop ? (Speaker == Hero ? "P1 " : "P2 ") + Speaker.Stats.role : Speaker.Stats.role.ToString();
        public bool HasKey, GateOpen, BossDead, VaultClaimed;
        public bool MetMerchant { get; private set; }
        public bool CanAdvance
        {
            get
            {
                if (!Room) return false;
                switch (Room.doorRule)
                {
                    case DoorRule.CellGate: return GateOpen;
                    case DoorRule.Training: return true;
                    case DoorRule.Merchant: return MetMerchant;
                    case DoorRule.Boss: return BossDead && VaultClaimed;
                    case DoorRule.Forest: return chapter.MetKenny;
                    case DoorRule.Tavern: return chapter.Ready;
                    case DoorRule.Bones: return castle.CastersSlain == 2;
                    case DoorRule.Throne: return false;
                    default: return Room.Alive == 0;
                }
            }
        }
        public Line CurrentLine => lines[line];
        public int LineNumber => line+1;
        public int LineCount => lines.Length;
        public string Notice { get; private set; }
        public float NoticeUntil { get; private set; }
        public float WakeAlpha => Mathf.Clamp01(1-(Time.unscaledTime-stateSince)/1.45f);
        public int MasterVolume { get; private set; }
        public bool Muted => MasterVolume == 0;
        public event Action<int> VolumeChanged;
        public int FoesFallen {get; private set;}
        public int ChestsOpened {get; private set;}
        public bool ShopSell;
        public Vector2 ListScroll;
        // Only an explicit retry carries the current run through the scene reload.
        static (HeroClass role, TavernCheckpoint checkpoint, bool coop)? pendingRetry;
        TavernCheckpoint tavernCheckpoint;
        public bool HasTavernCheckpoint => Room == chapter.tavern || tavernCheckpoint != null;

        sealed class TavernCheckpoint
        {
            readonly Inventory.Snapshot inventory, partnerInventory;
            readonly Resident[] patrons;
            readonly bool metKenny, metInnkeeper, hasKey, gateOpen, bossDead, vaultClaimed, metMerchant, chestStory;
            readonly int kills, chests;

            public TavernCheckpoint(DungeonGame game)
            {
                inventory = new Inventory.Snapshot(game.Hero.Bag);
                partnerInventory = game.Partner ? new Inventory.Snapshot(game.Partner.Bag) : null;
                var inn = game.chapter;
                patrons = inn.patrons.Where(p => inn.Heard(p.id)).Select(p => p.id).ToArray();
                metKenny = inn.MetKenny;
                metInnkeeper = inn.MetInnkeeper;
                hasKey = game.HasKey;
                gateOpen = game.GateOpen;
                bossDead = game.BossDead;
                vaultClaimed = game.VaultClaimed;
                metMerchant = game.MetMerchant;
                chestStory = game.chestStory;
                kills = game.FoesFallen;
                chests = game.ChestsOpened;
            }

            public void Restore(DungeonGame game)
            {
                inventory.Restore(game.Hero.Bag);
                if (partnerInventory != null && game.Partner) partnerInventory.Restore(game.Partner.Bag);
                game.chapter.RestoreConversations(metKenny, metInnkeeper, patrons);
                game.HasKey = hasKey;
                game.GateOpen = gateOpen;
                game.BossDead = bossDead;
                game.VaultClaimed = vaultClaimed;
                game.MetMerchant = metMerchant;
                game.chestStory = chestStory;
                game.FoesFallen = kills;
                game.ChestsOpened = chests;
            }
        }

        float stateSince; int line; Line[] lines=Array.Empty<Line>(); Action after; bool chestStory;
        const string VolumeKey = "Audio.MasterVolume";
        const string MutedKey = "Audio.Muted";
        int lastVolume;
        AudioSource effects, music, intro;
        System.Collections.Generic.Dictionary<string,AudioClip> sounds=new System.Collections.Generic.Dictionary<string,AudioClip>();

        void Awake()
        {
            UpgradeKeys();
            Time.timeScale=1;Application.targetFrameRate=60;
            StartAudio();
            Physics2D.IgnoreLayerCollision(9,10,true);
            for (int i = 0; i < rooms.Length; i++)
            {
                var room = rooms[i];
                room.index = i;
                if (room.InDungeon && !room.subRoom) DungeonStages++;
                room.DungeonStage = DungeonStages;
                room.gameObject.SetActive(false);
            }
            if (trainingRoom) trainingRoom.gameObject.SetActive(false);
            To(GameState.Title);
            if (pendingRetry.HasValue)
            {
                var retry = pendingRetry.Value;
                pendingRetry = null;
                BeginRun(retry.role, retry.checkpoint, retry.coop);
            }
        }
        public void To(GameState value)
        {
            if (value == GameState.Exploring && State != GameState.Exploring) DialogueFrame = Time.frameCount;
            State=value;stateSince=Time.unscaledTime;
            bool ticking=value==GameState.Exploring;
            Time.timeScale=ticking?1:0;
            if(!ticking){foreach(var h in Heroes)h.Halt();if(Room)foreach(var e in Room.Enemies)e.Halt();}
            ListScroll=Vector2.zero;
        }
        void StartAudio()
        {
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            foreach (var clip in Resources.LoadAll<AudioClip>("Sound")) sounds[clip.name] = clip;

            music = gameObject.AddComponent<AudioSource>();
            intro = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = intro.playOnAwake = false;
            intro.clip = castleIntro;
            music.loop = true;
            int initial = volumeBar ? volumeBar.DefaultVolume : 75;
            lastVolume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, initial > 0 ? initial : 75), 1, 100);
            ApplyVolume(PlayerPrefs.GetInt(MutedKey, initial == 0 ? 1 : 0) == 1 ? 0 : lastVolume);
            if (volumeBar) volumeBar.Bind(this);
            PlayMusic(dungeonMusic);
        }

        void PlayMusic(AudioClip track)
        {
            if (music.clip == track) return;
            music.Stop();
            intro.Stop();
            music.clip = track;
            if (track == castleMusic && castleIntro)
            {
                // Track 2 has a one-off opening. Schedule the loop on the audio clock
                // so the handoff stays in time even during a fade or paused dialogue.
                double start = AudioSettings.dspTime + .1;
                intro.PlayScheduled(start);
                music.PlayScheduled(start + (double)castleIntro.samples / castleIntro.frequency);
            }
            else music.Play();
        }

        void ApplyVolume(int percent)
        {
            MasterVolume = percent;
            music.volume = intro.volume = effects.volume = percent / 100f;
            VolumeChanged?.Invoke(percent);
        }

        public void SetMasterVolume(float value)
        {
            int percent = Mathf.Clamp(Mathf.RoundToInt(value), 0, 100);
            if (MasterVolume == percent) return;
            if (percent > 0)
            {
                lastVolume = percent;
                PlayerPrefs.SetInt(VolumeKey, percent);
            }
            PlayerPrefs.SetInt(MutedKey, percent == 0 ? 1 : 0);
            ApplyVolume(percent);
        }

        public void Sound(string name,float level=1){if(!Muted && sounds.TryGetValue(name,out var clip))effects.PlayOneShot(clip,level*.65f);}
        public void ToggleSound()
        {
            SetMasterVolume(Muted ? lastVolume : 0);
            if (!Muted) Sound("select");
        }
        public void Choose(){Sound("select");To(GameState.ChooseClass);}
        public void StartRun(HeroClass role) => BeginRun(role, null);

        // After class select: offer the training yard (solo Knight, solo Mage or co-op).
        // Players can switch the question off on that screen; the choice is remembered on this computer.
        public HeroClass GuideRole { get; private set; }
        public bool GuideCoop { get; private set; }
        // Own key: the earlier "How to play" screen used BorrowedKey.ShowGuide, and an "off" there must not hide training.
        const string GuidePref = "BorrowedKey.AskTraining";
        public bool ShowGuide
        {
            get => PlayerPrefs.GetInt(GuidePref, 1) == 1;
            set { PlayerPrefs.SetInt(GuidePref, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        // Menu buttons and the 1 / 2 / 3 keys come here; StartRun / StartCoop still start straight away (playtest).
        public void PickClass(HeroClass role, bool coop = false)
        {
            if (!trainingRoom) Debug.LogWarning("Training Room is not set on DungeonGame, so the training yard is skipped.", this);
            if (!ShowGuide || !trainingRoom) { BeginRun(role, null, coop); return; }
            GuideRole = role; GuideCoop = coop;
            Sound("select");
            To(GameState.Guide);
        }
        public void StartFromGuide()
        {
            if (State == GameState.Guide) BeginRun(GuideRole, null, GuideCoop);
        }
        public void StartTraining()
        {
            if (State == GameState.Guide) BeginRun(GuideRole, null, GuideCoop, true);
        }
        // Leaving the yard: fresh heroes (training potions, damage and cooldowns don't carry over), then the real start.
        public void EndTraining()
        {
            if (!InTraining) return;
            var role = Hero.Stats.role; bool coop = Coop;
            foreach (var h in Heroes.ToList()) { h.gameObject.SetActive(false); Destroy(h.gameObject); }
            Hero = null; Partner = null; speaker = null;
            BeginRun(role, null, coop);
        }
        // Local co-op: Player 1 is the Knight, Player 2 the Mage, both on one keyboard.
        public void StartCoop() => BeginRun(HeroClass.Knight, null, true);

        void BeginRun(HeroClass role, TavernCheckpoint checkpoint, bool coop = false, bool training = false)
        {
            if(Hero)return;
            Hero=Instantiate(heroPrefabs[(int)role]);Hero.StartHero(this,classes[(int)role]);
            if (coop)
            {
                var other = role == HeroClass.Knight ? HeroClass.Mage : HeroClass.Knight;
                Partner = Instantiate(heroPrefabs[(int)other]);
                Partner.name = "Player 2 (" + other + ")";
                Partner.StartHero(this, classes[(int)other]);
                Hero.Keys = player1Keys;
                Partner.Keys = player2Keys;
            }
            // Heroes walk through each other so they never block a doorway.
            Physics2D.IgnoreLayerCollision(Hero.gameObject.layer, Hero.gameObject.layer, coop);
            if (training && trainingRoom)
            {
                Arrive(trainingRoom, true, 0);
                if (Training) Training.Begin(this);
                return;
            }
            if (checkpoint != null)
            {
                checkpoint.Restore(this);
                EnterRoom(chapter.tavern.index, true);
                Notify("Back at The Last Lantern");
                return;
            }
            EnterRoom(0,true);To(GameState.Waking);
        }
        public void EnterRoom(int index,bool fromSouth)
        {
            if(index<0 || index>=rooms.Length || !Hero)return;
            Arrive(rooms[index], fromSouth, index);
        }
        void Arrive(DungeonRoom target, bool fromSouth, int index)
        {
            DialogueFrame = Time.frameCount;
            if(Room){
                // Save after shopping and talking, before any castle loot or damage.
                if (Room == chapter.tavern) tavernCheckpoint = new TavernCheckpoint(this);
                ClearEffects();
                Room.gameObject.SetActive(false);
            }
            ClearNotice();
            Room = target;
            PlayMusic(Room.InCastle ? castleMusic : Room.InDungeon ? dungeonMusic : lanternMusic);
            bool wasVisited = Room.Visited;
            Room.Enter(this);
            Vector2 entry = Room.Entry(fromSouth);
            Hero.Warp(entry);
            if (Partner)
            {
                // Arrive side by side; anyone who was down gets back up at a new door.
                Vector2 side = Room.LineOpen(entry, entry + Vector2.right * .7f, .24f) ? Vector2.right : Vector2.left;
                Partner.Warp(entry + side * .7f);
                foreach (var h in Heroes) h.Revive(.35f);
            }
            // Keep both bosses below the shared health bar when combat begins.
            float framing = Room.doorRule switch
            {
                DoorRule.Boss => .8f,
                DoorRule.Throne => 1.2f,
                DoorRule.Tavern => .35f,
                _ => Room.InCastle ? .55f : 0
            };
            View.transform.position=new Vector3(Room.Origin.x,Room.Origin.y + framing,-10);
            if (Room.Peaceful) foreach (var h in Heroes) h.EnterSanctuary(Room.arrival ? (Vector2)Room.arrival.up : Vector2.up);
            if (Room == chapter.forest) chapter.Follow();
            Physics2D.SyncTransforms();
            Nearest=null;
            if (State != GameState.Transition) To(GameState.Exploring);
            RefreshDoors();
            if(index>0)Sound("door");
            if (Room == chapter.tavern && !wasVisited) Notify("Tavern checkpoint reached");
            if (!wasVisited && index > 0 && !Room.Peaceful) Talk(Story.Lines(Room.entryStory, SpeakerIsMage));
        }
        public void ClearEffects()
        {
            void Remove(Component effect)
            {
                effect.gameObject.SetActive(false);
                Destroy(effect.gameObject);
            }
            foreach (var shot in Room.GetComponentsInChildren<Projectile>()) Remove(shot);
            foreach (var ritual in Room.GetComponentsInChildren<DarkRitual>()) Remove(ritual);
            foreach (var pulse in Room.GetComponentsInChildren<VisualPulse>()) Remove(pulse);
            foreach (var h in Heroes) foreach (var pulse in h.GetComponentsInChildren<VisualPulse>()) Remove(pulse);
        }
        public void RefreshDoors(){if(Room && Room.Places!=null)foreach(var p in Room.Places)p.Refresh();}
        public void Talk(Line[] text,Action finish=null)
        {
            if(text==null || text.Length==0){finish?.Invoke();return;}
            DialogueFrame=Time.frameCount;
            lines=text;line=0;after=finish;To(GameState.Dialogue);
        }
        public void Advance()
        {
            if(State!=GameState.Dialogue)return;
            Sound("select",.35f);
            DialogueFrame = Time.frameCount;
            if(++line<lines.Length)return;
            var done=after;after=null;To(GameState.Exploring);done?.Invoke();
        }
        public void ClearNotice()
        {
            Notice = null;
            NoticeUntil = 0;
        }
        public void Notify(string text){Notice=text;NoticeUntil=Time.unscaledTime+3.3f;}
        public void OpenMerchant()
        {
            Action open=()=>{ShopSell=false;To(GameState.Shop);};
            if(MetMerchant){open();return;}
            MetMerchant=true;RefreshDoors();Talk(Story.Merchant,open);
        }
        public void AskMerchant(){if(State!=GameState.Shop || Room.doorRule!=DoorRule.Merchant)return;Talk(Story.MerchantLore,()=>To(GameState.Shop));}
        public void Shoot(Vector2 at,Vector2 direction,ShotKind kind,int damage)
        {
            if(direction.sqrMagnitude<.001f)direction=Vector2.down;
            var shot=Instantiate(projectilePrefab,Room.transform);
            shot.Launch(this,at+direction.normalized*.18f,direction,kind,damage);
        }
        public void Area(Vector2 at,float radius,int damage,float slow)
        {
            foreach(var e in Room.Enemies.ToArray())
                if(Vector2.Distance(e.Centre,at)<=radius && Room.LineOpen(at,e.Centre)){
                    if(slow>0)e.Chill(slow);e.Take(damage);}
        }
        public void EnemyDied(Enemy e)
        {
            if (e.Summoner) return;
            FoesFallen++;
            if (e.Kind == EnemyKind.CastleNecromancer)
            {
                castle.CasterFell(this);
                return;
            }
            if (e.Kind == EnemyKind.DarkKing)
            {
                foreach (var guard in Room.Enemies.ToArray()) guard.Dismiss();
                Nearest = null;
                ClearNotice();
                To(GameState.Transition);
                ClearEffects();
                castle.Victory(this, e);
                return;
            }
            if(e.Kind == EnemyKind.Necromancer){
                BossDead=true;
                foreach(var minion in Room.Enemies.ToArray())minion.Dismiss();
                foreach(var p in Room.GetComponentsInChildren<Projectile>()){p.gameObject.SetActive(false);Destroy(p.gameObject);}
                foreach(var ritual in Room.GetComponentsInChildren<DarkRitual>()){ritual.gameObject.SetActive(false);Destroy(ritual.gameObject);}
                RefreshDoors();Sound("victory");Talk(Story.Death);return;
            }
            int gold=e.Kind==EnemyKind.Archer?7:e.Kind==EnemyKind.Orc?12:e.Kind==EnemyKind.Goblin?4:5;foreach(var bag in Bags){bag.AddGold(gold);if(FoesFallen%3==0)bag.Add("scrap");}
            Notify("+"+gold+" gold"+(FoesFallen%3==0?"  •  Iron clasp":""));
            if(Room.Alive==0){RefreshDoors();Sound("key",.62f);Notify("All clear! The north door is open.");}
        }
        public void ClaimSupplies()
        {
            Nearest = null;
            foreach (var bag in Bags) bag.Add("red", 3);
            ChestsOpened++;
            Sound("key");
            Notify("+3 Healing Potions");
        }
        public void Loot(int tier)
        {
            string msg="";
            foreach(var bag in Bags)switch(tier){
                case 1:bag.AddGold(11);bag.Add("red");bag.Add("scrap");msg="You found 11 gold, a healing potion and an iron clasp.";break;
                case 2:bag.AddGold(13);bag.Add("blue");msg="You found 13 gold and a mana potion.";break;
                case 3:bag.AddGold(25);bag.Add("charm");bag.Add("ruby");msg="You found 25 gold, a watchman's charm and a ruby.";break;
                default:bag.AddGold(90);bag.Add("heart");VaultClaimed=true;msg="You found 90 gold and the Graveheart, a dark crystal!";break;
            }
            if(Coop)msg+=" Both heroes get the same.";
            ChestsOpened++;Sound(tier==4?"victory":"coins");Notify(msg);
            Line found=new Line("Recovered",msg);
            if(!chestStory && tier<4){chestStory=true;Talk(new[]{found,Story.Treasure[0]});}
            else Talk(new[]{found});
        }
        public string Objective
        {
            get{
                if(!Room)return "";
                if (InTraining) return Training ? Training.Objective : Room.objective;
                if (Room == chapter.forest) return chapter.MetKenny ? Room.objectiveDone : Room.objective;
                if (Room == chapter.tavern) return chapter.Ready ? Room.objectiveDone : chapter.Progress;
                if (Room.InCastle) return castle.Step(Room);
                // Texts come from the room's Inspector fields; the door rule decides which one is shown.
                switch(Room.doorRule){
                    case DoorRule.CellGate:return !HasKey?Room.objective:!GateOpen?Room.objectiveMiddle:Room.objectiveDone;
                    case DoorRule.Merchant:return MetMerchant?Room.objectiveDone:Room.objective;
                    case DoorRule.Boss:return !BossDead?Room.objective:!VaultClaimed?Room.objectiveMiddle:Room.objectiveDone;
                    default:return Room.Alive>0?Room.objective:Room.objectiveDone;
                }
            }
        }
        public void Defeat(){Sound("loss");To(GameState.Defeated);}
        // A hero reached 0 health. The run is lost only when nobody is left standing.
        public void HeroDown(PlayerHero hero)
        {
            if (Heroes.All(h => h.Down)) { Defeat(); return; }
            Notify(hero.Label + " is down! Stand next to them to help them up.");
        }
        void UpdateRevive()
        {
            if (!Coop) return;
            foreach (var downed in Heroes)
            {
                if (!downed.Down) continue;
                bool helped = Heroes.Any(h => !h.Down && Vector2.Distance(h.Feet, downed.Feet) < 1.1f);
                downed.ReviveProgress = helped ? downed.ReviveProgress + Time.deltaTime : 0;
                if (downed.ReviveProgress >= reviveSeconds)
                {
                    downed.Revive(.35f);
                    Sound("key", .6f);
                    Notify(downed.Label + " is back on their feet!");
                }
                else if (helped) Notify("Helping " + downed.Label + " up...");
            }
        }
        public WorldInteract NearestTo(PlayerHero hero)
        {
            if (!hero || hero.Down) return null;
            WorldInteract found = null; float best = 1.38f;
            foreach (var p in Room.Places)
            {
                if (!p.Available) continue;
                float d = Vector2.Distance(hero.Feet, p.transform.position);
                if (d < best) { best = d; found = p; }
            }
            return found;
        }
        public void Restart(bool sameClass)
        {
            pendingRetry = null;
            if (sameClass && Hero)
            {
                var checkpoint = Room == chapter.tavern ? new TavernCheckpoint(this) : tavernCheckpoint;
                pendingRetry = (Hero.Stats.role, checkpoint, Coop);
            }
            Time.timeScale=1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        public void Cancel()
        {
            switch (State)
            {
                case GameState.Exploring: To(GameState.Paused); break;
                case GameState.Inventory:
                case GameState.Shop:
                case GameState.Paused:
                case GameState.ConfirmDeparture: To(GameState.Exploring); break;
            }
        }
        void OnDestroy(){Time.timeScale=1;}
        void Update()
        {
            if (View)
            {
                float height = Room && Room.InCastle ? 5.95f : 5.55f;
                if (Room && Room.doorRule == DoorRule.Boss) height = 6.8f;
                if (Room && Room.doorRule == DoorRule.Throne) height = 6.55f;
                View.orthographicSize = Mathf.Max(height, 9.78f / Mathf.Max(.4f, View.aspect));
            }
            if(State==GameState.Transition || InputLocked)return;
            if(State==GameState.Waking){if(WakeAlpha<=0)Talk(Story.Opening(SpeakerIsMage));return;}
            bool confirm=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            if(State==GameState.Dialogue)
            {
                if (Time.frameCount != DialogueFrame && (confirm || Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Space)))
                    Advance();
                return;
            }
            if(State==GameState.Title){if(confirm)Choose();return;}
            if(State==GameState.Guide){
                // Short delay so the key that picked the class does not also skip the guide.
                bool ready=Time.unscaledTime-stateSince>.2f;
                if(ready && Input.GetKeyDown(KeyCode.T))StartTraining();
                else if(ready && (confirm||Input.GetKeyDown(KeyCode.Space)))StartFromGuide();
                else if(Input.GetKeyDown(KeyCode.Escape))To(GameState.ChooseClass);
                return;
            }
            if(State==GameState.ChooseClass){
                if(Input.GetKeyDown(KeyCode.Alpha1))PickClass(HeroClass.Knight);
                else if(Input.GetKeyDown(KeyCode.Alpha2))PickClass(HeroClass.Mage);
                else if(Input.GetKeyDown(KeyCode.Alpha3))PickClass(HeroClass.Knight, true);
                else if(Input.GetKeyDown(KeyCode.Escape))To(GameState.Title);
                return;
            }
            if(State==GameState.Defeated){if(confirm)Restart(true);return;}
            if(Input.GetKeyDown(KeyCode.Escape)){Cancel();return;}
            if(Input.GetKeyDown(KeyCode.I) && (State==GameState.Exploring||State==GameState.Inventory)){
                To(State==GameState.Inventory?GameState.Exploring:GameState.Inventory);return;}
            if(State!=GameState.Exploring)return;
            UpdateRevive();
            var first=NearestTo(Hero);
            if(!Coop){Nearest=first;NearestBy=Hero;if(Input.GetKeyDown(KeyCode.F) && Nearest)Nearest.Use();return;}
            // Co-op: either player can use what stands next to them with their own key.
            var second=NearestTo(Partner);
            Nearest=first?first:second;NearestBy=first?Hero:Partner;
            if(first && Hero.Keys.InteractPressed){Nearest=first;NearestBy=Hero;speaker=Hero;first.Use();}
            else if(second && Partner.Keys.InteractPressed){Nearest=second;NearestBy=Partner;speaker=Partner;second.Use();}
        }
    }
}
