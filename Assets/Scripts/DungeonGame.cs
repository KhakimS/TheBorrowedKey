using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedKey
{
    public enum GameState { Title, ChooseClass, Waking, Exploring, Dialogue, Inventory, Shop, Paused, Defeated, Transition = 10, ConfirmDeparture }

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
        public PlayerHero Hero { get; private set; }
        public WorldInteract Nearest { get; private set; }
        public Enemy Boss => Room ? Room.Enemies.Find(e => e.IsBoss) : null;
        public bool IsMage => Hero && Hero.Stats.role==HeroClass.Mage;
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
        static (HeroClass role, TavernCheckpoint checkpoint)? pendingRetry;
        TavernCheckpoint tavernCheckpoint;
        public bool HasTavernCheckpoint => Room == chapter.tavern || tavernCheckpoint != null;

        sealed class TavernCheckpoint
        {
            readonly Inventory.Snapshot inventory;
            readonly Resident[] patrons;
            readonly bool metKenny, metInnkeeper, hasKey, gateOpen, bossDead, vaultClaimed, metMerchant, chestStory;
            readonly int kills, chests;

            public TavernCheckpoint(DungeonGame game)
            {
                inventory = new Inventory.Snapshot(game.Hero.Bag);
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
            To(GameState.Title);
            if (pendingRetry.HasValue)
            {
                var retry = pendingRetry.Value;
                pendingRetry = null;
                BeginRun(retry.role, retry.checkpoint);
            }
        }
        public void To(GameState value)
        {
            if (value == GameState.Exploring && State != GameState.Exploring) DialogueFrame = Time.frameCount;
            State=value;stateSince=Time.unscaledTime;
            bool ticking=value==GameState.Exploring;
            Time.timeScale=ticking?1:0;
            if(!ticking){if(Hero)Hero.Halt();if(Room)foreach(var e in Room.Enemies)e.Halt();}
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

        void BeginRun(HeroClass role, TavernCheckpoint checkpoint)
        {
            if(Hero)return;
            Hero=Instantiate(heroPrefabs[(int)role]);Hero.StartHero(this,classes[(int)role]);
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
            DialogueFrame = Time.frameCount;
            if(Room){
                // Save after shopping and talking, before any castle loot or damage.
                if (Room == chapter.tavern) tavernCheckpoint = new TavernCheckpoint(this);
                ClearEffects();
                Room.gameObject.SetActive(false);
            }
            ClearNotice();
            Room = rooms[index];
            PlayMusic(Room.InCastle ? castleMusic : Room.InDungeon ? dungeonMusic : lanternMusic);
            bool wasVisited = Room.Visited;
            Room.Enter(this);
            Hero.Warp(Room.Entry(fromSouth));
            // Keep both bosses below the shared health bar when combat begins.
            float framing = Room.doorRule switch
            {
                DoorRule.Boss => .8f,
                DoorRule.Throne => 1.2f,
                DoorRule.Tavern => .35f,
                _ => Room.InCastle ? .55f : 0
            };
            View.transform.position=new Vector3(Room.Origin.x,Room.Origin.y + framing,-10);
            if (Room.Peaceful) Hero.EnterSanctuary(Room.arrival ? (Vector2)Room.arrival.up : Vector2.up);
            if (Room == chapter.forest) chapter.Follow();
            Physics2D.SyncTransforms();
            Nearest=null;
            if (State != GameState.Transition) To(GameState.Exploring);
            RefreshDoors();
            if(index>0)Sound("door");
            if (Room == chapter.tavern && !wasVisited) Notify("Tavern checkpoint reached");
            if (!wasVisited && index > 0 && !Room.Peaceful) Talk(Story.Lines(Room.entryStory, IsMage));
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
            foreach (var pulse in Hero.GetComponentsInChildren<VisualPulse>()) Remove(pulse);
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
            int gold=e.Kind==EnemyKind.Archer?7:e.Kind==EnemyKind.Orc?12:e.Kind==EnemyKind.Goblin?4:5;Hero.Bag.AddGold(gold);
            if(FoesFallen%3==0)Hero.Bag.Add("scrap");
            Notify("+"+gold+" gold"+(FoesFallen%3==0?"  •  Iron clasp":""));
            if(Room.Alive==0){RefreshDoors();Sound("key",.62f);Notify("All clear! The north door is open.");}
        }
        public void ClaimSupplies()
        {
            Nearest = null;
            Hero.Bag.Add("red", 3);
            ChestsOpened++;
            Sound("key");
            Notify("+3 Healing Potions");
        }
        public void Loot(int tier)
        {
            var bag=Hero.Bag;string msg;
            switch(tier){
                case 1:bag.AddGold(11);bag.Add("red");bag.Add("scrap");msg="You found 11 gold, a healing potion and an iron clasp.";break;
                case 2:bag.AddGold(13);bag.Add("blue");msg="You found 13 gold and a mana potion.";break;
                case 3:bag.AddGold(25);bag.Add("charm");bag.Add("ruby");msg="You found 25 gold, a watchman's charm and a ruby.";break;
                default:bag.AddGold(90);bag.Add("heart");VaultClaimed=true;msg="You found 90 gold and the Graveheart, a dark crystal!";break;
            }
            ChestsOpened++;Sound(tier==4?"victory":"coins");Notify(msg);
            Line found=new Line("Recovered",msg);
            if(!chestStory && tier<4){chestStory=true;Talk(new[]{found,Story.Treasure[0]});}
            else Talk(new[]{found});
        }
        public string Objective
        {
            get{
                if(!Room)return "";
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
        public void Restart(bool sameClass)
        {
            pendingRetry = null;
            if (sameClass && Hero)
            {
                var checkpoint = Room == chapter.tavern ? new TavernCheckpoint(this) : tavernCheckpoint;
                pendingRetry = (Hero.Stats.role, checkpoint);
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
            if(State==GameState.Waking){if(WakeAlpha<=0)Talk(Story.Opening(IsMage));return;}
            bool confirm=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            if(State==GameState.Dialogue)
            {
                if (Time.frameCount != DialogueFrame && (confirm || Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Space)))
                    Advance();
                return;
            }
            if(State==GameState.Title){if(confirm)Choose();return;}
            if(State==GameState.ChooseClass){
                if(Input.GetKeyDown(KeyCode.Alpha1))StartRun(HeroClass.Knight);
                else if(Input.GetKeyDown(KeyCode.Alpha2))StartRun(HeroClass.Mage);
                else if(Input.GetKeyDown(KeyCode.Escape))To(GameState.Title);
                return;
            }
            if(State==GameState.Defeated){if(confirm)Restart(true);return;}
            if(Input.GetKeyDown(KeyCode.Escape)){Cancel();return;}
            if(Input.GetKeyDown(KeyCode.I) && (State==GameState.Exploring||State==GameState.Inventory)){
                To(State==GameState.Inventory?GameState.Exploring:GameState.Inventory);return;}
            if(State!=GameState.Exploring)return;
            Nearest=null;float best=1.38f;
            foreach(var p in Room.Places){
                if(!p.Available)continue;
                float d=Vector2.Distance(Hero.Feet,p.transform.position);
                if(d<best){best=d;Nearest=p;}
            }
            if(Input.GetKeyDown(KeyCode.F) && Nearest)Nearest.Use();
        }
    }
}
