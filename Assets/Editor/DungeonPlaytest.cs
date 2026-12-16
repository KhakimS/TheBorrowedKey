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
        static string Dir=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"Temp","DungeonPlaytest");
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
        public static void Begin()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            EditorSceneManager.OpenScene(DungeonEditorTools.ScenePath);
            Directory.CreateDirectory(Dir);File.WriteAllText(Log,"Unity Play Mode / dungeon acceptance run\n");
            SessionState.SetBool(Flag,true);SessionState.SetInt("Dungeon.Run",0);
            EditorApplication.isPlaying=true;
        }
        static void Note(string s){File.AppendAllText(Log,s+Environment.NewLine);}
        static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
        static void Snap(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Dir,name+".png"));}
        static void ResetRun()
        {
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
                if(Time.realtimeSinceStartup-started>180f)throw new Exception("Timeout in "+(game.Room?game.Room.roomName:game.State.ToString())+" at "+(game.Hero?game.Hero.Feet.ToString():"menu"));
                if(Time.realtimeSinceStartup<captureAt)return;
                if(reportedState!=(int)game.State){reportedState=(int)game.State;
                    if(game.State==GameState.Waking || game.State==GameState.Shop || game.State==GameState.Complete)Note(game.State.ToString());}
                switch(game.State){
                    case GameState.Title:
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
                        if(!traded){Trade();Snap("05-merchant");traded=true;captureAt=Time.realtimeSinceStartup+.25f;return;}
                        game.To(GameState.Exploring);break;
                    case GameState.Exploring:
                        Time.timeScale=4;Play();break;
                    case GameState.Complete:
                        if(lastTag!="finished"){
                            Check(game.BossDead && game.VaultClaimed,"Boss rewards");
                            int chests=game.rooms.Sum(r=>r.GetComponentsInChildren<WorldInteract>(true).Count(p=>p.kind==UseKind.Chest||p.kind==UseKind.HiddenChest||p.kind==UseKind.Vault));
                            Check(phase && skills.All(x=>x) && traded && backtracked && checkedChest && game.ChestsOpened==chests,"Level coverage ("+game.ChestsOpened+"/"+chests+" chests)");
                            Check(game.Hero.Bag.Count(run==1?"lastlight":"oath")==1 && game.Hero.Bag.Count("heart")==1 && game.Hero.Bag.Count("key")==1,"Quest item and epic reward");
                            Note("PASS "+game.Hero.Stats.role+" | "+game.rooms.Length+" rooms, three skills, merchant, "+game.ChestsOpened+" chests, phase II, reward, victory | health "+game.Hero.Health+" | summon seen "+sawSummon);
                            if(run==0)Snap("07-escape");
                            lastTag="finished";captureAt=Time.realtimeSinceStartup+.25f;return;
                        }
                        run++;SessionState.SetInt("Dungeon.Run",run);game.Restart(false);ResetRun();break;
                    case GameState.Defeated:
                        Check(run==2,"Unexpected death in "+game.Room.roomName);
                        Note("PASS defeat");game.Restart(true);run=3;SessionState.SetInt("Dungeon.Run",run);ResetRun();break;
                }
            }catch(Exception ex){Note("FAIL "+ex);Finish();}
        }
        static void Finish()
        {
            SessionState.SetBool(Flag,false);EditorApplication.update-=Tick;EditorApplication.isPlaying=false;
        }
        static void Trade()
        {
            var bag=game.Hero.Bag;
            var stock=bag.Catalog;int before=bag.Gold;
            Check(bag.Sell(stock["scrap"]) && bag.Gold==before+stock["scrap"].sellPrice,"Selling a drop");
            string id=game.IsMage?"moonstaff":"sunsword";before=bag.Gold;
            Check(bag.Buy(stock[id]) && bag.Gold==before-stock[id].buyPrice,"Unique purchase");
            int attack=game.Hero.Attack;Check(bag.Equip(stock[id]) && game.Hero.Attack>attack,"Equip changes damage");
            Check(!bag.Sell(stock[id]),"Protect equipped item");
            Check(!bag.Buy(stock[game.IsMage?"sunsword":"moonstaff"]),"Other-class purchase");
            if(bag.Count("charm")>0)Check(bag.Equip(stock["charm"]),"Equip defence");
            while(bag.Gold>=stock["red"].buyPrice)Check(bag.Buy(stock["red"]),"Buy a potion");
            Check(!bag.Buy(stock[id]),"Reject unaffordable purchase");
            game.To(GameState.Inventory);Check(game.State==GameState.Inventory,"Inventory opens");game.To(GameState.Shop);
            Note("PASS merchant pricing, selling, class lock, weapon stats, armour and insufficient funds");
        }
        static void Play()
        {
            var hero=game.Hero;var room=game.Room;
            if(!bound){hero.ReadMovement=()=>walk;bound=true;}
            if(run==2){if(Time.timeSinceLevelLoad>1f)hero.Take(1000);return;}
            if(run==3){Check(hero.Health==hero.Stats.health && !game.HasKey && room.index==0,"Fresh retry");
                Note("PASS same-class restart, fresh health and progression");Note("ALL CHECKS PASSED");Finish();return;}
            if(lastRoom!=room.index){
                // Rooms are recognised by their door rule and contents, not by number, so adding rooms keeps this test working.
                int previous=lastRoom;
                lastRoom=room.index;nextRoute=0;walk=Vector2.zero;Note(hero.Stats.role+" entered "+(lastRoom+1)+" "+room.roomName);
                int shop=Array.FindIndex(game.rooms,r=>r.doorRule==DoorRule.Merchant);
                if(room.doorRule==DoorRule.CellGate)Check(!game.CanAdvance && !game.GateOpen,"Locked cell");
                if(previous>=0 && previous<lastRoom && game.rooms[previous].doorRule==DoorRule.CellGate){
                    var gate=game.rooms[previous].Places.First(p=>p.kind==UseKind.CellGate);
                    Check(!gate.barrier.enabled && !gate.visual.enabled,"The unlocked cell gate stays open");
                }
                if(room.doorRule==DoorRule.ClearEnemies && previous<lastRoom && room.Alive>0)
                    Check(!game.CanAdvance,"Door sealed while enemies remain in "+room.roomName);
                if(traded && !backtracked && lastRoom==shop-1){
                    Check(room.Alive==0,"Return trip preserves "+room.roomName);
                    backtracked=true;Note("PASS return door and persistent cleared room");
                }
                if(room.doorRule==DoorRule.Merchant)Check(game.CanAdvance==game.MetMerchant && room.Alive==0,"Safe shop and audience gate");
                if(room.doorRule==DoorRule.Boss){Check(!game.BossDead && !room.Places.First(p=>p.kind==UseKind.Vault).Available,"Boss reward is gated");Snap("06-sanctum");}
            }
            if(room.Alive>0){Fight();return;}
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
            if(game.Nearest==place && Time.unscaledTime>lastAction+.08f){walk=Vector2.zero;lastAction=Time.unscaledTime;place.Use();return;}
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
