using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedKey
{
    public enum GameState { Title, ChooseClass, Waking, Exploring, Dialogue, Inventory, Shop, Paused, Defeated, Complete }

    [DefaultExecutionOrder(-50)]
    public sealed class DungeonGame : MonoBehaviour
    {
        public Camera View;
        public DungeonRoom[] rooms;
        public PlayerHero[] heroPrefabs;
        public Enemy[] enemyPrefabs;
        public Projectile projectilePrefab;
        public ClassData[] classes;
        [SerializeField] private MenuVolumeBar volumeBar;
        public GameState State { get; private set; }
        public DungeonRoom Room { get; private set; }
        public PlayerHero Hero { get; private set; }
        public WorldInteract Nearest { get; private set; }
        public Enemy Boss => Room ? Room.Enemies.Find(e => e.IsBoss) : null;
        public bool IsMage => Hero && Hero.Stats.role==HeroClass.Mage;
        public bool HasKey, GateOpen, BossDead, VaultClaimed;
        public bool MetMerchant { get; private set; }
        public bool CanAdvance => Room && (Room.doorRule==DoorRule.CellGate ? GateOpen : Room.doorRule==DoorRule.Merchant ? MetMerchant : Room.Alive==0);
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
        static HeroClass? restartAs;
        float stateSince; int line; Line[] lines=Array.Empty<Line>(); Action after; bool chestStory;
        const string VolumeKey = "Audio.MasterVolume";
        const string MutedKey = "Audio.Muted";
        int lastVolume;
        AudioSource effects, music;
        System.Collections.Generic.Dictionary<string,AudioClip> sounds=new System.Collections.Generic.Dictionary<string,AudioClip>();

        void Awake()
        {
            Time.timeScale=1;Application.targetFrameRate=60;
            StartAudio();
            Physics2D.IgnoreLayerCollision(9,10,true);
            for(int i=0;i<rooms.Length;i++){rooms[i].index=i;rooms[i].gameObject.SetActive(false);}   // room number = position in Rooms
            To(GameState.Title);
            if(restartAs.HasValue){var chosen=restartAs.Value;restartAs=null;StartRun(chosen);}
        }
        public void To(GameState value)
        {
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
            music.playOnAwake = false;
            music.clip = Resources.Load<AudioClip>("Music/10 - Well Youre Dead Now");
            music.loop = true;
            int initial = volumeBar ? volumeBar.DefaultVolume : 75;
            lastVolume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, initial > 0 ? initial : 75), 1, 100);
            ApplyVolume(PlayerPrefs.GetInt(MutedKey, initial == 0 ? 1 : 0) == 1 ? 0 : lastVolume);
            if (volumeBar) volumeBar.Bind(this);
            music.Play();
        }

        void ApplyVolume(int percent)
        {
            MasterVolume = percent;
            music.volume = effects.volume = percent / 100f;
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
        public void StartRun(HeroClass role)
        {
            if(Hero)return;
            Hero=Instantiate(heroPrefabs[(int)role]);Hero.StartHero(this,classes[(int)role]);
            EnterRoom(0,true);To(GameState.Waking);
        }
        public void EnterRoom(int index,bool fromSouth)
        {
            if(index<0 || index>=rooms.Length || !Hero)return;
            if(Room){
                foreach(var p in Room.GetComponentsInChildren<Projectile>()) {p.gameObject.SetActive(false);Destroy(p.gameObject);}
                foreach(var r in Room.GetComponentsInChildren<DarkRitual>()) {r.gameObject.SetActive(false);Destroy(r.gameObject);}
                Room.gameObject.SetActive(false);
            }
            NoticeUntil=0;Room=rooms[index];bool wasVisited=Room.Visited;Room.Enter(this);Hero.Warp(Room.Entry(fromSouth));
            View.transform.position=new Vector3(Room.Origin.x,Room.Origin.y,-10);
            Physics2D.SyncTransforms();Nearest=null;To(GameState.Exploring);RefreshDoors();
            if(index>0)Sound("door");
            if(!wasVisited && index>0)Talk(Array.ConvertAll(Room.entryStory??new StoryLine[0],s=>s.ToLine(IsMage)));
        }
        public void RefreshDoors(){if(Room && Room.Places!=null)foreach(var p in Room.Places)p.Refresh();}
        public void Talk(Line[] text,Action finish=null)
        {
            if(text==null || text.Length==0){finish?.Invoke();return;}
            lines=text;line=0;after=finish;To(GameState.Dialogue);
        }
        public void Advance()
        {
            if(State!=GameState.Dialogue)return;
            Sound("select",.35f);
            if(++line<lines.Length)return;
            var done=after;after=null;To(GameState.Exploring);done?.Invoke();
        }
        public void Notify(string text){Notice=text;NoticeUntil=Time.unscaledTime+3.3f;}
        public void OpenMerchant()
        {
            Action open=()=>{ShopSell=false;To(GameState.Shop);};
            if(MetMerchant){open();return;}
            MetMerchant=true;RefreshDoors();Talk(Story.Merchant,open);
        }
        public void AskMerchant(){Talk(Story.MerchantLore,()=>To(GameState.Shop));}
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
            FoesFallen++;
            if(e.IsBoss){
                BossDead=true;
                foreach(var minion in Room.Enemies.ToArray())minion.Dismiss();
                foreach(var p in Room.GetComponentsInChildren<Projectile>()){p.gameObject.SetActive(false);Destroy(p.gameObject);}
                foreach(var ritual in Room.GetComponentsInChildren<DarkRitual>()){ritual.gameObject.SetActive(false);Destroy(ritual.gameObject);}
                RefreshDoors();Sound("victory");Talk(Story.Death);return;
            }
            int gold=e.Kind==EnemyKind.Archer?7:e.Kind==EnemyKind.Orc?12:e.Kind==EnemyKind.Goblin?4:5;Hero.Bag.AddGold(gold);
            if(FoesFallen%3==0)Hero.Bag.Add("scrap");
            Notify("+"+gold+" gold"+(FoesFallen%3==0?"  •  Iron clasp":""));
            if(Room.Alive==0){RefreshDoors();Sound("key",.62f);Notify("The ward breaks. The north door is open.");}
        }
        public void Loot(int tier)
        {
            var bag=Hero.Bag;string msg;
            switch(tier){
                case 1:bag.AddGold(11);bag.Add("red");bag.Add("scrap");msg="11 gold, a healing potion and an iron clasp.";break;
                case 2:bag.AddGold(13);bag.Add(IsMage?"ashstaff":"guardsword");bag.Add("blue");msg="13 gold, a spare weapon and a mana potion.";break;
                case 3:bag.AddGold(25);bag.Add("charm");bag.Add("ruby");msg="25 gold, a watchman's charm and a ruby.";break;
                default:bag.AddGold(90);bag.Add(IsMage?"lastlight":"oath");bag.Add("heart");VaultClaimed=true;msg="90 gold, the Graveheart and "+bag.Catalog[IsMage?"lastlight":"oath"].title+".";break;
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
                // Texts come from the room's Inspector fields; the door rule decides which one is shown.
                switch(Room.doorRule){
                    case DoorRule.CellGate:return !HasKey?Room.objective:!GateOpen?Room.objectiveMiddle:Room.objectiveDone;
                    case DoorRule.Merchant:return MetMerchant?Room.objectiveDone:Room.objective;
                    case DoorRule.Boss:return !BossDead?Room.objective:!VaultClaimed?Room.objectiveMiddle:Room.objectiveDone;
                    default:return Room.Alive>0?Room.objective:Room.objectiveDone;
                }
            }
        }
        public void Complete(){Sound("victory");To(GameState.Complete);}
        public void Defeat(){Sound("loss");To(GameState.Defeated);}
        public void Restart(bool sameClass)
        {
            restartAs=sameClass && Hero?(HeroClass?)Hero.Stats.role:null;Time.timeScale=1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        void OnDestroy(){Time.timeScale=1;}
        void Update()
        {
            if(View)View.orthographicSize=Mathf.Max(5.55f,9.78f/Mathf.Max(.4f,View.aspect));
            if(State==GameState.Waking){if(WakeAlpha<=0)Talk(Story.Opening(IsMage));return;}
            bool confirm=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            if(State==GameState.Dialogue){if(confirm||Input.GetKeyDown(KeyCode.F)||Input.GetKeyDown(KeyCode.Space))Advance();return;}
            if(State==GameState.Title){if(confirm)Choose();return;}
            if(State==GameState.ChooseClass){
                if(Input.GetKeyDown(KeyCode.Alpha1))StartRun(HeroClass.Knight);
                else if(Input.GetKeyDown(KeyCode.Alpha2))StartRun(HeroClass.Mage);
                else if(Input.GetKeyDown(KeyCode.Escape))To(GameState.Title);
                return;
            }
            if(State==GameState.Defeated || State==GameState.Complete){if(confirm)Restart(State==GameState.Defeated);return;}
            if(Input.GetKeyDown(KeyCode.Escape)){
                To(State==GameState.Exploring?GameState.Paused:GameState.Exploring);return;}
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
