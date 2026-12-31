using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
namespace BorrowedKey
{
    public sealed class DungeonHud : MonoBehaviour
    {
        const TextAnchor Left=TextAnchor.MiddleLeft, Center=TextAnchor.MiddleCenter, Right=TextAnchor.MiddleRight;
        static readonly Color Cream=new Color32(255,244,216,255), Gold=new Color32(255,207,91,255),
            Ash=new Color32(189,196,212,255), Ink=new Color32(47,29,43,255), Mint=new Color32(160,232,183,255),
            Blue=new Color32(134,205,255,255), Violet=new Color32(227,157,245,255);
        [SerializeField] Font inventoryFont;
        [SerializeField] ItemData[] merchantStock;
        [SerializeField] ItemData[] innkeeperStock;
        public ItemData[] Stock => game.chapter.InTavern ? innkeeperStock : merchantStock;
        int lastTradeFrame = -1;

        public bool Trade(ItemData item)
        {
            if (game.State != GameState.Shop || lastTradeFrame == Time.frameCount) return false;
            var bag = game.Hero.Bag;
            bool ok = game.ShopSell ? bag.Sell(item) : Stock.Contains(item) && bag.Buy(item);
            if (!ok) return false;
            lastTradeFrame = Time.frameCount;
            game.Notify((game.ShopSell ? "Sold " : "Bought ") + item.title);
            game.Sound("coins");
            return true;
        }
        static readonly string[] Filters={"All","Gear","Potions","Other"};
        static readonly string[] Hotkeys={"LMB","Q","E","R","H","M"};
        static readonly Rect BagButton=new Rect(554,5,35,27), PauseButton=new Rect(595,5,35,27);

        DungeonGame game;
        FantasyGui ui;
        Texture2D title;
        GameState previous;
        bool cursorSet,aimCursor;
        string selected;
        int category,firstRow;
        float scrollGrab;

        void Awake()
        {
            game=GetComponent<DungeonGame>();
            var theme=Resources.Load<DungeonUiTheme>("Themes/DungeonFantasy");
            if(!theme)throw new InvalidOperationException("Missing dungeon UI theme: Themes/DungeonFantasy");
            ui=new FantasyGui(theme, inventoryFont);
            title=Resources.Load<Texture2D>("Art/Shell/title");
        }

        void OnDestroy(){if(ui!=null)ui.Dispose();}

        void Update()
        {
            bool aim=game.State==GameState.Exploring && !game.Room.Peaceful && !PointerOnMenuButton();
            if(!cursorSet || aim!=aimCursor){ui.CursorFor(aim);cursorSet=true;aimCursor=aim;}
            bool changed=game.State!=previous;
            if(changed && game.State==GameState.Inventory)
            {
                category=0;firstRow=0;selected=null;
            }
            if(changed && game.Coop && (game.State==GameState.Inventory||game.State==GameState.Shop))
                ResetSides(game.State==GameState.Shop);
            previous=game.State;
            // Skip the frame the screen opened, so the key that opened it does not also pick an item.
            if(!changed)CoopInput();
        }

        static Rect R(float x,float y,float w,float h)=>new Rect(x,y,w,h);
        static float ScreenScale=>Mathf.Min(Screen.width/640f,Screen.height/360f);
        static Vector2 ScreenOrigin(float scale)=>new Vector2(Mathf.Round((Screen.width-640*scale)/2),Mathf.Round((Screen.height-360*scale)/2));
        internal static bool PointerOnMenuButton()
        {
            return EventSystem.current != null
                && EventSystem.current.IsPointerOverGameObject();
        }
        static void Fill(Rect r,Color c)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
        }
        static void Shade(float alpha)=>Fill(R(-2000,-2000,4640,4360),new Color(.035f,.035f,.085f,alpha));
        void Text(Rect r,string s,float size,Color color,TextAnchor align=Left,bool wrap=false,bool shadow=false)
            =>ui.Text(r,s,size,color,align,wrap,shadow);
        static void SpriteAt(Rect r,Sprite sprite)
        {
            if(!sprite || Event.current.type!=EventType.Repaint)return;
            Rect p=sprite.rect;Texture2D tex=sprite.texture;
            float scale=Mathf.Min(r.width/p.width,r.height/p.height);
            var dest=R(r.center.x-p.width*scale/2,r.center.y-p.height*scale/2,p.width*scale,p.height*scale);
            GUI.DrawTextureWithTexCoords(dest,tex,R(p.x/tex.width,p.y/tex.height,p.width/tex.width,p.height/tex.height));
        }
        static void ItemIcon(Rect r,string id)=>SpriteAt(r,PixelArt.Get("Icons/"+id));
        static bool Hit(Rect r,bool enabled=true)=>enabled && GUI.Button(r,GUIContent.none,GUIStyle.none);
        static string ButtonState(Rect r,bool enabled)
        {
            if(!enabled)return "disabled";
            if(!r.Contains(Event.current.mousePosition))return "normal";
            return Input.GetMouseButton(0)?"pressed":"hover";
        }
        bool Button(Rect r,string text,bool enabled=true,string icon=null,float size=1.35f)
        {
            string state=ButtonState(r,enabled);
            ui.Box(r,"button_"+state);
            float drop=state=="pressed"?1:0;
            float reserve=icon==null?0:18;
            float left=r.center.x-(ui.Width(text,size)+reserve)/2;
            if(icon!=null)ui.Image(R(left,r.center.y-8+drop,16,16),icon);
            var bounds=R(r.x+reserve,r.y-1+drop,r.width-reserve,r.height);
            Color color=enabled?(state=="hover"?Ink:Cream):Ash;
            Text(bounds,text,size,color,Center,false,enabled && state!="hover");
            return Hit(r,enabled);
        }
        bool Square(Rect r,string icon,bool enabled=true)
        {
            string state=ButtonState(r,enabled);
            ui.Box(r,"button_square_"+state);
            float size=Mathf.Min(17,Mathf.Min(r.width,r.height)-5);
            ui.Image(R(r.center.x-size/2,r.center.y-size/2+(state=="pressed"?1:0),size,size),icon,enabled?Color.white:Ash);
            return Hit(r,enabled);
        }
        bool Tab(Rect r,string title,bool active)
        {
            bool hover=r.Contains(Event.current.mousePosition);
            ui.Box(r,active||hover?"tab_active":"tab_inactive");
            Text(r,title,1.2f,Cream,Center,false,true);
            return Hit(r);
        }
        void Ribbon(Rect r,string label,float size)
        {
            ui.Box(r,"banner_title");
            Text(R(r.x+24,r.y-3,r.width-48,r.height),label,size,Gold,Center,false,true);
        }
        void Portrait(Rect r,string art)
        {
            ui.Image(r,"portrait_frame");
            var inner=R(r.x+r.width*.16f,r.y+r.height*.14f,r.width*.68f,r.height*.72f);
            SpriteAt(inner,PixelArt.Get("Shell/portrait_"+art));
        }
        void OnGUI()
        {
            if(ui==null||!game)return;
            var old=GUI.matrix;
            float scale=ScreenScale;
            GUI.matrix=Matrix4x4.TRS(ScreenOrigin(scale),
                Quaternion.identity,new Vector3(scale,scale,1));
            try
            {
                switch(game.State)
                {
                    case GameState.Title: break;
                    case GameState.ChooseClass: break;
                    case GameState.Guide: Guide(); break;
                    case GameState.Waking: Shade(game.WakeAlpha);break;
                    case GameState.Dialogue:break;
                    case GameState.Inventory: if(game.Coop)CoopScreen(false);else Bag();break;
                    case GameState.Shop: if(game.Coop)CoopScreen(true);break;
                    case GameState.Paused:
                    case GameState.Defeated:
                        break;
                    case GameState.Exploring: break;
                }
            }
            finally {GUI.matrix=old;}
        }

        void Title()
        {
            Shade(1);
            if(title)GUI.DrawTexture(R(0,0,640,360),title,ScaleMode.StretchToFill);
            Shade(.22f);
            Ribbon(R(97,15,446,52),"The Borrowed Key",3.25f);
            ui.Box(R(40,87,266,205),"panel_stone");
            ui.Box(R(57,103,232,74),"tooltip");
            Text(R(69,110,208,18),"Escape from the Dungeon",1.6f,Gold,Center);
            Text(R(72,130,202,40),"Someone slipped a key through the bars. The guards haven't noticed yet.",1.25f,Cream,Center,true);
            if(Button(R(69,187,208,29),"Enter the dungeon",true,"icon_play",1.65f))game.Choose();
            Text(R(69,217,208,16),"or press Enter",1,Ash,Center,false,true);
            if(Button(R(95,244,156,24),game.Muted?"Sound off":"Sound on",true,game.Muted?"toggle_off":"toggle_on"))game.ToggleSound();
            Text(R(14,336,360,16),"Dungeon art by Nika Studio",1,Ash,Left,false,true);
        }

        void Classes()
        {
            Shade(.96f);
            Ribbon(R(124,8,392,43),"Choose your adventurer",2.2f);
            if(Square(R(16,16,25,25),"icon_back"))game.To(GameState.Title);
            for(int i=0;i<game.classes.Length;i++)
            {
                var data=game.classes[i];bool mage=data.role==HeroClass.Mage;float x=15+i*310;
                ui.Box(R(x,65,300,274),mage?"panel_stone":"panel_wood");
                ui.Box(R(x+14,80,272,122),"tooltip");
                Portrait(R(x+22,92,68,68),data.actor);
                Text(R(x+99,88,177,20),mage?"Ranged / Magic":"Melee / Defence",1.15f,Gold);
                Text(R(x+98,110,179,30),data.role.ToString(),2.6f,Cream);
                Text(R(x+99,140,174,36),mage?"Cast at range and spend mana to control the fight.":"Get close with a sword and use your shield to hold the line.",1.15f,Ash,Left,true);
                Text(R(x+24,176,251,19),data.health+" HP"+(mage?"   /   "+data.mana+" MP":"")+"   /   "+data.defence+" defence",1.15f,mage?Blue:Mint,Center);
                for(int j=0;j<3;j++)
                {
                    float slotX=x+26+j*84;
                    ui.Image(R(slotX+17,213,37,37),"slot_normal");
                    ItemIcon(R(slotX+23,219,25,25),data.icons[j]);
                    Text(R(slotX-5,252,82,20),data.abilities[j],1.1f,Cream,Center,false,true);
                }
                if(Button(R(x+28,287,244,28),"["+(i+1)+"] Choose "+data.role,true,null,1.5f))game.StartRun(data.role);
            }
        }

        void Meter(Rect rect,float fraction,bool mana,Color? tint=null)
        {
            ui.Box(rect,mana?"bar_frame_mana":"bar_frame_health");
            float scale=rect.height/18f;
            ui.FillBar(R(rect.x+15,rect.y+6*scale,rect.width-22,6*scale),mana?"bar_fill_mana":"bar_fill_health",fraction,tint);
        }
        void Status()
        {
            var h=game.Hero;if(!h||!game.Room)return;
            bool mage=game.IsMage;float boxHeight=mage?56:42;
            ui.Box(R(6,5,157,boxHeight),"tooltip");
            Portrait(R(10,10,32,32),h.Stats.actor);
            Text(R(47,9,105,11),h.Stats.role.ToString(),1.15f,Gold);
            Meter(R(44,21,77,15),h.Health/(float)h.Stats.health,false);
            Text(R(120,21,37,15),h.Health+"/"+h.Stats.health,1,Cream,Right);
            if(mage)
            {
                Meter(R(44,38,77,15),h.Mana/h.Stats.mana,true);
                Text(R(120,38,37,15),Mathf.FloorToInt(h.Mana)+"/"+h.Stats.mana,1,Blue,Right);
            }
            ui.Box(R(173,5,288,37),"tooltip");
            ui.Image(R(180,15,16,16),"icon_quest");
            Text(R(199,9,255,11),game.Room.DungeonStage+" / "+game.DungeonStages+"  ·  "+game.Room.roomName,1,Gold,Center);
            Text(R(197,21,257,16),game.Objective,1.17f,Cream,Center);
            ui.Box(R(475,5,73,27),"tooltip");ItemIcon(R(482,11,16,16),"coin");
            Text(R(502,10,40,17),h.Bag.Gold.ToString(),1.45f,Gold);
            if(Square(BagButton,"icon_inventory",game.State==GameState.Exploring))game.To(GameState.Inventory);
            if(Square(PauseButton,"icon_pause",game.State==GameState.Exploring))game.To(GameState.Paused);
            var boss=game.Boss;
            if(boss && game.State==GameState.Exploring)
            {
                ui.Box(R(209,46,217,34),"tooltip");
                Text(R(216,48,203,12),boss.BossTitle,1.15f,Violet,Center);
                Meter(R(224,62,187,15),boss.Health/(float)boss.MaxHealth,false,new Color(1,.60f,1));
            }
        }

        void Hotbar()
        {
            var h=game.Hero;if(!h)return;
            int count=game.IsMage?6:5;float first=(640-(count*38+(count-1)*3))*.5f;
            string hovered=null;
            for(int i=0;i<count;i++)
            {
                Rect slot=R(first+i*41,318,38,38);
                bool over=slot.Contains(Event.current.mousePosition);
                bool ability=i>=1 && i<=3;
                float cooldown=ability?h.ReadyIn[i-1]:0;
                string id=i==0?(game.IsMage?"staff":"blade"):ability?h.Stats.icons[i-1]:i==4?"potion":"mana";
                string name=i==0?(game.IsMage?"Arcane Bolt":"Strike"):ability?h.Stats.abilities[i-1]:i==4?"Healing potion":"Mana potion";
                ui.Image(slot,over?"slot_selected":"slot_normal");
                ItemIcon(R(slot.x+6,slot.y+6,26,26),id);
                if(cooldown>0)
                {
                    Fill(R(slot.x+3,slot.y+3,slot.width-6,slot.height-6),new Color(.06f,.05f,.16f,.72f));
                    Text(slot,cooldown.ToString("0.0"),1.3f,Cream,Center,false,true);
                }
                Text(R(slot.x+3,slot.y+2,32,11),Hotkeys[i],1,Cream,Right,false,true);
                if(i>=4)Text(R(slot.x+3,slot.y+23,30,12),h.Bag.Count(i==4?"red":"blue").ToString(),1.1f,Gold,Right,false,true);
                if(over)hovered=name;
            }
            string hint=game.Nearest?"[F] "+game.Nearest.Prompt:game.Room.ControlsHint;
            ui.Box(R(164,293,312,21),"tooltip");
            Text(R(169,295,302,16),hovered??hint,1.15f,game.Nearest?Gold:Cream,Center);
            if(Time.unscaledTime<game.NoticeUntil)
            {
                ui.Box(R(142,266,356,21),"tooltip");
                Text(R(148,268,344,16),game.Notice,1.05f,Gold,Center);
            }
        }

        void Dialogue()
        {
            var line=game.CurrentLine;
            bool npc=line.speaker=="Merchant"||line.speaker=="Necromancer";
            string actor=npc?line.speaker.ToLowerInvariant():game.Speaker.Stats.actor;
            ui.Box(R(21,244,598,110),"panel_dialog");
            if(line.speaker=="Recovered")
            {
                ui.Image(R(38,267,61,61),"portrait_frame");
                ItemIcon(R(51,280,35,35),"gem");
            }
            else Portrait(R(38,267,61,61),actor);
            ui.Box(R(109,254,492,66),"tooltip");
            Text(R(120,257,469,15),line.speaker=="You"?game.SpeakerName:line.speaker,1.35f,Gold);
            Text(R(120,274,468,41),line.text,1.32f,Cream,Left,true);
            Text(R(114,325,294,18),game.LineNumber+" / "+game.LineCount+"   ·   F or Enter",1.05f,Cream,Left,false,true);
            if(Button(R(491,321,104,23),"Continue",true,"icon_play"))game.Advance();
        }

        static string SlotArt(ItemData item)
        {
            if(item.rarity==Rarity.Epic)return "slot_epic";
            if(item.rarity==Rarity.Rare)return "slot_rare";
            return item.rarity==Rarity.Common?"slot_common":"slot_normal";
        }
        static Color RarityColor(Rarity rarity)=>rarity==Rarity.Epic?Violet:rarity==Rarity.Rare?Blue:rarity==Rarity.Uncommon?Mint:Cream;
        static bool InCategory(ItemData item,int tab)
        {
            bool gear=item.kind==ItemKind.Weapon||item.kind==ItemKind.Armour;
            bool potion=item.kind==ItemKind.Healing||item.kind==ItemKind.Mana;
            return tab==0 || (tab==1 && gear) || (tab==2 && potion) || (tab==3 && !gear && !potion);
        }
        void Bag()
        {
            Shade(.88f);
            var h=game.Hero;var bag=h.Bag;
            Ribbon(R(164,2,312,41),"Inventory",2.2f);
            if(Square(R(599,10,28,28),"icon_close")){game.To(GameState.Exploring);return;}
            ui.Box(R(12,48,208,99),"panel_wood");
            ui.Box(R(22,58,188,79),"tooltip");
            Portrait(R(27,66,37,37),h.Stats.actor);
            Text(R(71,62,127,18),h.Stats.role.ToString(),1.5f,Gold);
            ItemIcon(R(72,82,14,14),"coin");Text(R(91,80,103,17),bag.Gold+" gold",1.2f,Cream);
            string weapon="Weapon: "+(bag.Weapon?bag.Weapon.title:"None ("+h.Attack+" ATK)");
            Text(R(28,103,176,14),weapon,Mathf.Min(1.05f,176f/ui.Width(weapon,1)),Cream);
            string armour = "Armour: " + (bag.Armour ? bag.Armour.title : "Unequipped") + " (" + h.Defence + " DEF)";
            Text(R(28,118,176,13),armour,Mathf.Min(1.05f,176f/ui.Width(armour,1)),Ash);
            ui.Box(R(226,48,401,298),"panel_parchment");
            for(int i=0;i<Filters.Length;i++)
                if(Tab(R(246+i*89,62,84,22),Filters[i],i==category) && i!=category){category=i;selected=null;firstRow=0;}
            var list=bag.Counts.Keys.Select(id=>bag.Catalog[id]).Where(it=>InCategory(it,category))
                    .OrderBy(it=>it.kind).ThenBy(it=>it.title).ToArray();
            var chosen=list.FirstOrDefault(it=>it.id==selected)??list.FirstOrDefault();
            selected=chosen?chosen.id:null;
            int maxRow=Mathf.Max(0,(list.Length+3)/4-3);
            firstRow=Mathf.Clamp(firstRow,0,maxRow);
            if(Event.current.type==EventType.ScrollWheel && R(235,87,383,219).Contains(Event.current.mousePosition) && maxRow>0)
            {
                firstRow=Mathf.Clamp(firstRow+(Event.current.delta.y>0?1:-1),0,maxRow);Event.current.Use();
            }
            for(int i=0;i<12;i++)
            {
                Rect r=R(250+i%4*87,93+i/4*67,58,58);int index=firstRow*4+i;
                ItemData item=index<list.Length?list[index]:null;
                bool active=item && item.id==selected;
                ui.Image(r,active?"slot_selected":item?SlotArt(item):"slot_normal");
                if(!item)continue;
                if(active && item.rarity>=Rarity.Rare)Fill(R(r.x+10,r.yMax-5,r.width-20,2),RarityColor(item.rarity));
                ItemIcon(R(r.x+8,r.y+8,42,42),item.icon);
                string count=bag.Count(item.id)>1?"x"+bag.Count(item.id):"";
                Text(R(r.x+3,r.yMax-14,r.width-7,12),count,1.05f,Gold,Right,false,true);
                if(bag.Equipped(item))Text(R(r.x+4,r.y+3,24,10),"E",1,Mint,Left,false,true);
                if(Hit(r)){selected=item.id;chosen=item;game.Sound("select",.4f);}
            }
            if(maxRow>0)ScrollRows(maxRow);
            ui.Box(R(12,152,208,194),"panel_stone");
            if(chosen)Details(chosen);
            else Text(R(32,178,168,124),"No items in this section.",1.3f,Cream,Center,true,true);
            if(!chosen)Text(R(249,305,353,25),"This section is empty.",1.2f,Ink,Center);
            else if(Time.unscaledTime<game.NoticeUntil)Text(R(245,301,361,30),game.Notice,1.1f,Ink,Center,true);
            else Text(R(245,301,361,30),"Select an item to inspect, equip or use it.",1.1f,Ink,Center,true);
        }

        void ScrollRows(int maxRow)
        {
            const float x=593,y=96,h=180;
            if(Hit(R(x,y,13,13)))firstRow=Mathf.Max(0,firstRow-1);
            ui.Image(R(x,y,13,13),"scroll_arrow_up");
            if(Hit(R(x,y+h-13,13,13)))firstRow=Mathf.Min(maxRow,firstRow+1);
            ui.Image(R(x,y+h-13,13,13),"scroll_arrow_down");
            var track=R(x+2,y+14,9,h-28);
            ui.Box(track,"scroll_track");
            float thumb=Mathf.Max(16,track.height*3/(maxRow+3));
            var handle=R(track.x,track.y+firstRow*(track.height-thumb)/maxRow,9,thumb);
            ui.Box(handle,"scroll_thumb");
            var input=Event.current;
            int control=GUIUtility.GetControlID("DungeonInventoryScroll".GetHashCode(),FocusType.Passive,track);
            var type=input.GetTypeForControl(control);
            if(type==EventType.MouseDown && input.button==0 && track.Contains(input.mousePosition))
            {
                GUIUtility.hotControl=control;
                scrollGrab=handle.Contains(input.mousePosition)?input.mousePosition.y-handle.y:thumb/2;
            }
            if(GUIUtility.hotControl!=control)return;
            if(type==EventType.MouseDown || type==EventType.MouseDrag || type==EventType.MouseUp)
            {
                firstRow=Mathf.Clamp(Mathf.RoundToInt((input.mousePosition.y-track.y-scrollGrab)*maxRow/(track.height-thumb)),0,maxRow);
                if(type==EventType.MouseUp)GUIUtility.hotControl=0;
                input.Use();
            }
        }
        void Details(ItemData item)
        {
            var h=game.Hero;var bag=h.Bag;
            ui.Box(R(22,164,188,131),"tooltip");
            ui.Image(R(29,172,32,32),SlotArt(item));
            ItemIcon(R(34,177,22,22),item.icon);
            Text(R(68,169,135,37),item.title,1.4f,RarityColor(item.rarity),Left,true);
            ui.Box(R(34,209,164,9),"divider_line");
            Text(R(32,219,168,15),item.rarity+"   ·   "+item.Stat,1.1f,RarityColor(item.rarity));
            Text(R(32,236,168,33),item.description,1.12f,Cream,Left,true);
            string info="Owned "+bag.Count(item.id)+(bag.Equipped(item)?"   ·   Equipped":"")+(item.affinity!=Affinity.Any?"   ·   "+item.affinity:"");
            Text(R(32,275,169,14),info,1.02f,Ash);
            bool potion=item.kind==ItemKind.Healing||item.kind==ItemKind.Mana;
            string caption=bag.Equipped(item)?"Equipped":potion?"Use potion":item.kind==ItemKind.Treasure?"Trade good":item.kind==ItemKind.Quest?"Quest item":"Equip";
            bool enabled=!bag.Equipped(item) && item.kind!=ItemKind.Treasure && item.kind!=ItemKind.Quest && item.Fits(bag.Hero) &&
                !(item.kind==ItemKind.Mana && !game.IsMage);
            if(!Button(R(30,304,172,25),caption,enabled))return;
            if(potion)h.Drink(item.kind==ItemKind.Mana);
            else if(bag.Equip(item)){game.Notify("Equipped "+item.title);game.Sound("guard");}
        }

        // ---------- Local co-op: inventory and shop on a split screen (Player 1 left, Player 2 right) ----------
        // Each player moves their own cursor with their movement keys and confirms with their interact key.
        sealed class Side { public int pick, first; public bool selling; public string note = ""; public float noteUntil; }
        readonly Side[] sides = { new Side(), new Side() };
        const int Columns = 5, GridRows = 2, ShopRows = 4;

        PlayerHero SideHero(int i) => i == 0 ? game.Hero : game.Partner;

        void ResetSides(bool shop)
        {
            for (int i = 0; i < 2; i++)
            {
                var s = sides[i]; var h = SideHero(i);
                s.selling = false; s.first = 0; s.note = ""; s.noteUntil = 0;
                s.pick = shop && h ? Mathf.Max(0, Array.FindIndex(Stock, it => it.Fits(h.Bag.Hero))) : 0;
            }
        }

        ItemData[] SideItems(PlayerHero h, Side s, bool shop)
        {
            if (shop && !s.selling) return Stock;
            var bag = h.Bag;
            return bag.Counts.Keys.Select(id => bag.Catalog[id]).OrderBy(it => it.kind).ThenBy(it => it.title).ToArray();
        }

        static bool IsPotion(ItemData item) => item.kind == ItemKind.Healing || item.kind == ItemKind.Mana;

        // Why this player cannot use / buy / sell the item right now ("" = they can).
        string Blocked(PlayerHero h, Side s, ItemData item, bool shop)
        {
            var bag = h.Bag;
            if (shop)
            {
                if (s.selling) return bag.CanSell(item) ? "" : bag.Equipped(item) ? "You're using this" : "You can't sell this";
                if (!item.Fits(bag.Hero)) return item.affinity + " only";
                return bag.Gold < item.buyPrice ? $"Need {item.buyPrice - bag.Gold} more gold" : "";
            }
            if (bag.Equipped(item)) return "Equipped";
            if (item.kind == ItemKind.Treasure) return "Trade good: sell it at a shop";
            if (item.kind == ItemKind.Quest) return "Quest item";
            if (item.kind == ItemKind.Mana && !h.IsMage) return "Mage only";
            if (!item.Fits(bag.Hero)) return item.affinity + " only";
            return "";
        }

        string Verb(Side s, ItemData item, bool shop) =>
            shop ? (s.selling ? "sell for " + item.sellPrice + " G" : "buy for " + item.buyPrice + " G")
                 : IsPotion(item) ? "drink" : "equip";

        void Note(Side s, string text) { s.note = text; s.noteUntil = Time.unscaledTime + 2.2f; }

        void CoopInput()
        {
            if (!game.Coop) return;
            bool shop = game.State == GameState.Shop;
            if (!shop && game.State != GameState.Inventory) return;
            for (int i = 0; i < 2; i++)
            {
                var h = SideHero(i); var s = sides[i];
                if (!h || h.Keys == null) continue;
                var k = h.Keys;
                if (shop && (Input.GetKeyDown(k.left) || Input.GetKeyDown(k.right)))
                {
                    SwitchTab(h, s);
                    continue;
                }
                var items = SideItems(h, s, shop);
                int step = shop ? 1 : Columns, move = 0;
                if (Input.GetKeyDown(k.up)) move -= step;
                if (Input.GetKeyDown(k.down)) move += step;
                if (!shop && Input.GetKeyDown(k.left)) move -= 1;
                if (!shop && Input.GetKeyDown(k.right)) move += 1;
                if (move != 0 && items.Length > 0)
                {
                    s.pick = Mathf.Clamp(s.pick + move, 0, items.Length - 1);
                    game.Sound("select", .4f);
                }
                if (k.InteractPressed && items.Length > 0)
                    Act(h, s, items[Mathf.Clamp(s.pick, 0, items.Length - 1)], shop);
            }
        }

        void SwitchTab(PlayerHero h, Side s)
        {
            s.selling = !s.selling; s.first = 0;
            s.pick = s.selling ? 0 : Mathf.Max(0, Array.FindIndex(Stock, it => it.Fits(h.Bag.Hero)));
            game.Sound("select", .4f);
        }

        // Mouse: the first click picks an item, a second click on it (or on the action line) uses / buys / sells it.
        void Click(PlayerHero h, Side s, int index, ItemData item, bool shop)
        {
            if (s.pick == index) { Act(h, s, item, shop); return; }
            s.pick = index;
            game.Sound("select", .4f);
        }

        void Act(PlayerHero h, Side s, ItemData item, bool shop)
        {
            string why = Blocked(h, s, item, shop);
            if (why.Length > 0) { Note(s, why); return; }
            var bag = h.Bag;
            if (shop)
            {
                bool ok = s.selling ? bag.Sell(item) : Stock.Contains(item) && bag.Buy(item);
                if (!ok) return;
                game.Sound("coins");
                Note(s, (s.selling ? "Sold " : "Bought ") + item.title);
                return;
            }
            if (IsPotion(item)) { h.Drink(item.kind == ItemKind.Mana); Note(s, game.Notice); return; }
            if (bag.Equip(item)) { Note(s, "Equipped " + item.title); game.Sound("guard"); }
        }

        void FitText(Rect r, string text, float size, Color color, TextAnchor align = Left, bool shadow = false) =>
            Text(r, text, Mathf.Min(size, r.width / Mathf.Max(1f, ui.Width(text, 1))), color, align, false, shadow);

        void CoopScreen(bool shop)
        {
            Shade(.88f);
            string title = !shop ? "Inventory" : game.chapter.InTavern ? "Innkeeper" : "Merchant";
            Ribbon(R(194, 2, 252, 38), title, 2f);
            Text(R(470, 12, 160, 16), shop ? "[Esc] leave" : "[I] or [Esc] close", 1.05f, Ash, Right, false, true);
            if (Hit(R(470, 8, 160, 24))) game.Cancel();
            for (int i = 0; i < 2; i++) CoopSide(i, shop);
        }

        void CoopSide(int index, bool shop)
        {
            var h = SideHero(index); var s = sides[index];
            if (!h || h.Keys == null) return;
            var bag = h.Bag; var k = h.Keys;
            float x = index * 320;
            ui.Box(R(x + 6, 42, 308, 314), h.IsMage ? "panel_stone" : "panel_wood");

            // Who this side belongs to
            ui.Box(R(x + 16, 52, 288, 46), "tooltip");
            Portrait(R(x + 21, 56, 37, 37), h.Stats.actor);
            Text(R(x + 64, 55, 150, 17), (index == 0 ? "P1  " : "P2  ") + h.Stats.role, 1.4f, Gold);
            ItemIcon(R(x + 64, 77, 13, 13), "coin");
            Text(R(x + 81, 75, 80, 16), bag.Gold + " gold", 1.15f, Cream);
            Text(R(x + 160, 75, 138, 16), h.Attack + " ATK  ·  " + h.Defence + " DEF", 1.1f, Ash, Right);

            var items = SideItems(h, s, shop);
            s.pick = Mathf.Clamp(s.pick, 0, Mathf.Max(0, items.Length - 1));
            var chosen = items.Length > 0 ? items[s.pick] : null;
            float detailTop;
            if (shop)
            {
                if (Tab(R(x + 16, 103, 140, 20), "Buy", !s.selling) && s.selling) SwitchTab(h, s);
                if (Tab(R(x + 164, 103, 140, 20), "Sell", s.selling) && !s.selling) SwitchTab(h, s);
                s.first = Mathf.Clamp(s.first, s.pick - ShopRows + 1, s.pick);
                s.first = Mathf.Clamp(s.first, 0, Mathf.Max(0, items.Length - ShopRows));
                for (int r = 0; r < ShopRows; r++)
                {
                    int n = s.first + r; if (n >= items.Length) break;
                    var item = items[n]; float y = 128 + r * 22;
                    bool active = n == s.pick;
                    if (active) Fill(R(x + 16, y, 288, 21), new Color(1, .81f, .36f, .22f));
                    else if (R(x + 16, y, 288, 21).Contains(Event.current.mousePosition)) Fill(R(x + 16, y, 288, 21), new Color(1, 1, 1, .08f));
                    if (Hit(R(x + 16, y, 288, 21))) Click(h, s, n, item, true);
                    ItemIcon(R(x + 20, y + 2, 17, 17), item.icon);
                    string name = item.title + (s.selling && bag.Count(item.id) > 1 ? " x" + bag.Count(item.id) : "");
                    bool usable = Blocked(h, s, item, true).Length == 0;
                    FitText(R(x + 42, y + 1, 196, 19), name, 1.15f, active ? Gold : usable ? Cream : Ash);
                    Text(R(x + 238, y + 1, 60, 19), (s.selling ? item.sellPrice : item.buyPrice) + " G", 1.1f, usable ? Gold : Ash, Right);
                }
                if (s.first > 0) ui.Image(R(x + 293, 117, 11, 11), "scroll_arrow_up");
                if (s.first + ShopRows < items.Length) ui.Image(R(x + 293, 215, 11, 11), "scroll_arrow_down");
                detailTop = 220;
            }
            else
            {
                int row = s.pick / Columns;
                s.first = Mathf.Clamp(s.first, row - GridRows + 1, row);
                s.first = Mathf.Max(0, s.first);
                for (int i = 0; i < Columns * GridRows; i++)
                {
                    int n = s.first * Columns + i;
                    Rect r = R(x + 24 + i % Columns * 55, 104 + i / Columns * 55, 48, 48);
                    ItemData item = n < items.Length ? items[n] : null;
                    bool active = item && n == s.pick;
                    ui.Image(r, active ? "slot_selected" : item ? SlotArt(item) : "slot_normal");
                    if (!item) continue;
                    if (Hit(r)) Click(h, s, n, item, false);
                    ItemIcon(R(r.x + 7, r.y + 7, 34, 34), item.icon);
                    if (bag.Count(item.id) > 1) Text(R(r.x + 3, r.yMax - 13, r.width - 6, 11), "x" + bag.Count(item.id), 1, Gold, Right, false, true);
                    if (bag.Equipped(item)) Text(R(r.x + 4, r.y + 3, 20, 10), "E", 1, Mint, Left, false, true);
                }
                if (s.first > 0) ui.Image(R(x + 293, 104, 11, 11), "scroll_arrow_up");
                if ((s.first + GridRows) * Columns < items.Length) ui.Image(R(x + 293, 196, 11, 11), "scroll_arrow_down");
                detailTop = 214;
            }

            // The selected item
            ui.Box(R(x + 16, detailTop, 288, 318 - detailTop), "tooltip");
            if (!chosen)
            {
                Text(R(x + 24, detailTop + 8, 272, 80), shop && s.selling ? "Nothing to sell." : "Your bag is empty.", 1.2f, Cream, Center, true);
            }
            else
            {
                FitText(R(x + 24, detailTop + 4, 272, 16), chosen.title, 1.3f, RarityColor(chosen.rarity));
                string info = chosen.rarity + "  ·  " + chosen.Stat + (shop ? "" : "  ·  owned " + bag.Count(chosen.id));
                FitText(R(x + 24, detailTop + 21, 272, 13), info, 1.05f, Ash);
                Text(R(x + 24, detailTop + 35, 272, 46), chosen.description, 1.02f, Cream, Left, true);
                string blocked = Blocked(h, s, chosen, shop);
                string line = Time.unscaledTime < s.noteUntil ? s.note : blocked.Length > 0 ? blocked
                    : "[" + HeroKeys.Name(k.interact) + "] " + Verb(s, chosen, shop);
                FitText(R(x + 24, 318 - 18, 272, 15), line, 1.1f, blocked.Length > 0 && Time.unscaledTime >= s.noteUntil ? Ash : Gold, Center);
                if (Hit(R(x + 16, 296, 288, 22))) Act(h, s, chosen, shop);
            }

            // How to drive this side
            string help = shop
                ? "[" + k.MoveName + "] choose, switch Buy or Sell   [" + HeroKeys.Name(k.interact) + "] confirm"
                : "[" + k.MoveName + "] choose   [" + HeroKeys.Name(k.interact) + "] use";
            FitText(R(x + 16, 326, 288, 20), help, 1.1f, Cream, Center, true);
        }

        // ---------- After class select: offer the training yard (every mode), can be switched off ----------
        void Guide()
        {
            Shade(.9f);
            bool coop = game.GuideCoop;
            var data = game.classes[(int)game.GuideRole];
            var box = R(130, 70, 380, 220);
            ui.Box(box, data.role == HeroClass.Mage && !coop ? "panel_stone" : "panel_wood");
            Ribbon(R(190, 52, 260, 38), "Training yard", 1.8f);
            string who = coop ? "Two players" : "The " + data.role;
            string text = coop
                ? "Before the escape, try it out together in a safe yard: move, attack the dummies, use your skills, drink a potion and help your partner back up."
                : "Before the escape, try it out in a safe yard: move, attack the dummies, use your skills and drink a potion.";
            Text(R(box.x + 20, box.y + 40, box.width - 40, 18), who, 1.35f, Gold, Center, false, true);
            Text(R(box.x + 24, box.y + 62, box.width - 48, 70), text, 1.15f, Cream, Center, true, true);
            Text(R(box.x + 24, box.y + 128, box.width - 48, 18), "Takes about a minute. You can leave by the north door at any time.", 1.0f, Ash, Center, false, true);

            if (Button(R(box.x + 24, box.y + 154, 160, 28), "Training  [T]", true, null, 1.3f)) game.StartTraining();
            if (Button(R(box.xMax - 184, box.y + 154, 160, 28), "Skip  [Enter]", true, null, 1.3f)) game.StartFromGuide();

            if (Button(R(box.x + 24, box.yMax - 30, 110, 22), "Back  [Esc]", true, null, 1.05f)) game.To(GameState.ChooseClass);
            bool ask = game.ShowGuide;
            if (Button(R(box.xMax - 174, box.yMax - 30, 150, 22), "Ask every run", true, ask ? "toggle_on" : "toggle_off", 1.0f))
            {
                game.ShowGuide = !ask;
                game.Sound("select", .4f);
            }

        }
    }
}
