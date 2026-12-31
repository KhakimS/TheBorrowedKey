using UnityEngine;

namespace BorrowedKey
{
    // Keyboard layout for one player in local co-op. Edit the keys on DungeonGame in the Inspector.
    [System.Serializable]
    public sealed class HeroKeys
    {
        public string label = "Player 1";
        public KeyCode up = KeyCode.W, down = KeyCode.S, left = KeyCode.A, right = KeyCode.D;
        public KeyCode attack = KeyCode.Z;
        public KeyCode skill1 = KeyCode.Q, skill2 = KeyCode.E, skill3 = KeyCode.R;
        public KeyCode interact = KeyCode.F;
        [Tooltip("Optional second key for attack (None = not used). Laptops often have no Right Ctrl.")]
        public KeyCode attackAlt = KeyCode.None;
        [Tooltip("Optional second key for interact (None = not used), e.g. the numpad Enter.")]
        public KeyCode interactAlt = KeyCode.None;
        public KeyCode healPotion = KeyCode.Alpha1, manaPotion = KeyCode.Alpha2;

        public bool AttackHeld => Input.GetKey(attack) || attackAlt != KeyCode.None && Input.GetKey(attackAlt);
        public bool InteractPressed => Input.GetKeyDown(interact) || interactAlt != KeyCode.None && Input.GetKeyDown(interactAlt);
        // What the hotbar and hints show, e.g. "/" or "Enter".
        public string AttackName => Name(attack);
        public string InteractName => Name(interact);
        // Keys in brackets, so "." or "/" are never mistaken for separators.
        public string Hint => "[" + MoveName + "] move   [" + Name(attack) + "] attack   ["
            + Name(skill1) + " " + Name(skill2) + " " + Name(skill3) + "] skills   [" + Name(interact) + "] use";

        public Vector2 Move() => new Vector2(
            (Input.GetKey(right) ? 1 : 0) - (Input.GetKey(left) ? 1 : 0),
            (Input.GetKey(up) ? 1 : 0) - (Input.GetKey(down) ? 1 : 0));

        public static HeroKeys Player1() => new HeroKeys();

        // Short key names for the hotbar and on-screen hints.
        public static string Name(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftControl: return "LCtrl";
                case KeyCode.RightControl: return "RCtrl";
                case KeyCode.LeftShift: return "LShift";
                case KeyCode.RightShift: return "RShift";
                case KeyCode.LeftAlt: return "LAlt";
                case KeyCode.RightAlt: return "RAlt";
                case KeyCode.KeypadEnter: return "NumEnter";
                case KeyCode.Return: return "Enter";
                case KeyCode.Period: return ".";
                case KeyCode.Comma: return ",";
                case KeyCode.Slash: return "/";
                case KeyCode.Semicolon: return ";";
                case KeyCode.Quote: return "'";
                case KeyCode.UpArrow: return "Up";
                case KeyCode.DownArrow: return "Down";
                case KeyCode.LeftArrow: return "Left";
                case KeyCode.RightArrow: return "Right";
            }
            string name = key.ToString();
            return name.StartsWith("Alpha") ? name.Substring(5) : name.StartsWith("Keypad") ? "Num" + name.Substring(6) : name;
        }
        public string MoveName => up == KeyCode.W && left == KeyCode.A && down == KeyCode.S && right == KeyCode.D ? "WASD"
            : up == KeyCode.UpArrow && left == KeyCode.LeftArrow && down == KeyCode.DownArrow && right == KeyCode.RightArrow ? "Arrows"
            : Name(up) + Name(left) + Name(down) + Name(right);
        public static HeroKeys Player2() => new HeroKeys
        {
            label = "Player 2",
            up = KeyCode.UpArrow, down = KeyCode.DownArrow, left = KeyCode.LeftArrow, right = KeyCode.RightArrow,
            // Only keys every keyboard has next to the arrows (many laptops have no Right Ctrl or Right Alt).
            // Attack is not on Shift: tapping Shift 5 times opens the Windows Sticky Keys popup.
            attack = KeyCode.Slash, attackAlt = KeyCode.RightControl,
            skill1 = KeyCode.Comma, skill2 = KeyCode.Period, skill3 = KeyCode.RightShift,
            interact = KeyCode.Return, interactAlt = KeyCode.KeypadEnter,
            healPotion = KeyCode.Semicolon, manaPotion = KeyCode.Quote
        };
    }

    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(ActorView))]
    public sealed class PlayerHero : MonoBehaviour
    {
        public ClassData Stats { get; private set; }
        public Inventory Bag { get; private set; }
        public int Health { get; private set; }
        public float Mana { get; private set; }
        public float[] ReadyIn { get; } = new float[3];
        public Vector2 Feet => transform.position;
        public Vector2 Centre => game && game.Room ? game.Room.AimPoint(Feet, .44f) : Feet + Vector2.up * .44f;
        public int Attack => Bag.Weapon ? Bag.Weapon.power : Stats.baseAttack;
        public int Defence => Stats.defence + (Bag.Armour ? Bag.Armour.power : 0);
        public Vector2 Facing => view.Facing;
        public System.Func<Vector2> ReadMovement { private get; set; }
        // Co-op: keyboard-only controls (null = single player with mouse aiming).
        public HeroKeys Keys { get; set; }
        public string Label => Keys != null ? Keys.label : "You";
        public bool IsMage => Stats && Stats.role == HeroClass.Mage;
        // A downed hero waits for the partner to help them up (co-op only).
        public bool Down { get; private set; }
        public float ReviveProgress { get; set; }
        DungeonGame game; Rigidbody2D body; ActorView view;
        float basic,immune,block,dash,barrierTime; int barrier; Vector2 move,dashDir;
        readonly System.Collections.Generic.HashSet<Enemy> dashed = new System.Collections.Generic.HashSet<Enemy>();
        public void StartHero(DungeonGame owner, ClassData data)
        {
            game=owner; Stats=data; Bag=new Inventory(data); Health=data.health; Mana=data.mana;
            ReadMovement=()=>new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
            body=GetComponent<Rigidbody2D>(); view=GetComponent<ActorView>();
            view.StartView(data.actor,PixelArt.Ice,1.03f);
        }
        public void Warp(Vector2 to){body.velocity=Vector2.zero;body.position=to;transform.position=to;move=Vector2.zero;dash=0;immune=.55f;}
        public void EnterSanctuary(Vector2 facing)
        {
            foreach (var pulse in GetComponentsInChildren<VisualPulse>())
            {
                pulse.gameObject.SetActive(false);
                Destroy(pulse.gameObject);
            }
            block = barrierTime = 0;
            barrier = 0;
            dashed.Clear();
            view.FaceIdle(facing);
        }
        public void Halt(){move=Vector2.zero;if(body)body.velocity=Vector2.zero;}
        void Update()
        {
            if(!game || game.State!=GameState.Exploring || game.InputLocked || Down) return;
            float dt=Time.deltaTime;
            basic-=dt;immune-=dt;block-=dt;barrierTime-=dt;if(barrierTime<=0)barrier=0;
            for(int i=0;i<3;i++)ReadyIn[i]=Mathf.Max(0,ReadyIn[i]-dt);
            if (!game.Room.Peaceful) Mana=Mathf.Min(Stats.mana,Mana+4.7f*dt);
            if(Keys!=null){KeyboardControls();return;}
            move=Vector2.ClampMagnitude(ReadMovement(),1);
            if(dash<=0)view.Motion(move);
            Vector2 aim=(Vector2)game.View.ScreenToWorldPoint(Input.mousePosition)-Centre;
            if(aim.sqrMagnitude<.01f)aim=view.Facing;
            if(Input.GetKeyDown(KeyCode.H))Drink(false);
            if(Input.GetKeyDown(KeyCode.M))Drink(true);
            if(game.Room.Peaceful) return;
            if(Input.GetMouseButton(0) && !DungeonHud.PointerOnMenuButton())AttackBasic(aim);
            if(Input.GetKeyDown(KeyCode.Q))Ability(0,aim);
            if(Input.GetKeyDown(KeyCode.E))Ability(1,aim);
            if(Input.GetKeyDown(KeyCode.R))Ability(2,aim);
        }
        // Co-op: no mouse. Attacks go where the hero faces, nudged towards the closest enemy in front.
        void KeyboardControls()
        {
            move=Vector2.ClampMagnitude(Keys.Move(),1);
            if(dash<=0)view.Motion(move);
            Vector2 aim=AutoAim(move.sqrMagnitude>.02f?move:view.Facing);
            if(Input.GetKeyDown(Keys.healPotion))Drink(false);
            if(Input.GetKeyDown(Keys.manaPotion))Drink(true);
            if(game.Room.Peaceful) return;
            if(Keys.AttackHeld)AttackBasic(aim);
            if(Input.GetKeyDown(Keys.skill1))Ability(0,aim);
            if(Input.GetKeyDown(Keys.skill2))Ability(1,aim);
            if(Input.GetKeyDown(Keys.skill3))Ability(2,aim);
        }
        const float AimCone=.77f, AimRange=9f;   // cos 40 degrees, in world units
        Vector2 AutoAim(Vector2 facing)
        {
            facing=facing.normalized;
            Vector2 best=facing;float closest=AimRange;
            foreach(var e in game.Room.Enemies){
                Vector2 to=e.Centre-Centre;float d=to.magnitude;
                if(d<.01f || d>=closest || Vector2.Dot(facing,to/d)<AimCone || !game.Room.LineOpen(Centre,e.Centre))continue;
                closest=d;best=to/d;
            }
            return best;
        }
        // Co-op: back on their feet with part of their health, briefly protected.
        public void Revive(float share)
        {
            if(!Down)return;
            Down=false;ReviveProgress=0;
            Health=Mathf.Max(1,Mathf.RoundToInt(Stats.health*share));
            immune=1.2f;view.FaceIdle(view.Facing);
            VisualPulse.Show(transform,Centre,"heal",Color.white,new Vector2(1,1.35f),.42f,265,false,5);
        }
        void FixedUpdate()
        {
            if(!game || game.State!=GameState.Exploring || !body) return;
            if(Down){body.velocity=Vector2.zero;return;}
            if(dash>0){
                dash-=Time.fixedDeltaTime;
                Vector2 next=body.position+dashDir*11*Time.fixedDeltaTime;
                if(!game.Room.LineOpen(body.position,next,.24f)){dash=0;body.velocity=Vector2.zero;return;}
                body.velocity=dashDir*11;
                foreach(var enemy in game.Room.Enemies.ToArray())
                    if (Vector2.Distance(enemy.Centre, Centre) < 1.16f &&
                        game.Room.LineOpen(body.position, enemy.transform.position) && dashed.Add(enemy))
                        enemy.Take(Attack + 13);
                return;
            }
            Vector2 velocity = move * Stats.speed * (block > 0 ? .72f : 1);
body.velocity = game.chapter.LimitCoopMovement(this, velocity);
        }
        void Swing(Vector2 dir,float reach,int damage)
        {
            Vector2 at=Centre; Vector2 facing=dir.normalized;
            foreach(var e in game.Room.Enemies.ToArray()){
                Vector2 offset=e.Centre-at;
                if(offset.magnitude<reach+(e.IsBoss?.25f:0) && (offset.magnitude<.52f || Vector2.Dot(facing,offset.normalized)>.03f) && game.Room.LineOpen(at,e.Centre))
                    e.Take(damage);
            }
            float angle=Mathf.Atan2(facing.y,facing.x)*Mathf.Rad2Deg;
            VisualPulse.Show(game.Room.transform,at+facing*.57f,"slash",Color.white,new Vector2(reach,reach*.76f),.22f,270,false,3,angle-90);
        }
        public bool AttackBasic(Vector2 dir)
        {
            if(!game || game.State!=GameState.Exploring || game.InputLocked || basic>0 || dash>0 || !game.CanFight || game.Room.Peaceful)return false;
            AttacksMade++;
            basic=IsMage?.34f:.35f;view.Look(dir);view.Play("attack",.29f);
            if(IsMage)game.Shoot(Centre,dir,ShotKind.Bolt,Attack);
            else Swing(dir,1.5f,Attack);
            game.Sound(IsMage?"magic":"slash",.58f);return true;
        }
        public bool Ability(int slot,Vector2 aim)
        {
            if(slot<0 || slot>2 || game.State!=GameState.Exploring || game.InputLocked || ReadyIn[slot]>0 || !game.CanFight || game.Room.Peaceful)return false;
            if(Mana<Stats.costs[slot]){game.Notify("You need more mana.");return false;}
            Mana-=Stats.costs[slot]; ReadyIn[slot]=Stats.cooldowns[slot]; aim=aim.sqrMagnitude>.001f?aim.normalized:Facing; view.Look(aim);
            if(IsMage){
                if(slot==0){view.Play("attack",.33f);game.Shoot(Centre,aim,ShotKind.Fireball,Attack+12);game.Sound("magic");}
                if(slot==1){game.Area(Centre,2.55f,Attack+5,3.2f);VisualPulse.Show(game.Room.transform,Centre,"ring",PixelArt.Ice,Vector2.one*5.1f,.46f,260,true);game.Sound("magic");}
                if(slot==2){barrier=32;barrierTime=5f;ShieldVisual(4.9f,PixelArt.Ice);}
            }else{
                if(slot==0){view.Play("attack",.36f);Swing(aim,1.98f,Attack+11);game.Sound("slash");}
                if(slot==1){block=2.4f;ShieldVisual(2.3f,PixelArt.Gold);}
                if(slot==2){dash=.23f;dashDir=aim;dashed.Clear();immune=.33f;view.Play("attack",.30f);Swing(aim,1.12f,Attack+5);game.Sound("slash");}
            }
            return true;
        }
        void ShieldVisual(float duration,Color color)
        {
            color.a=.67f;VisualPulse.Show(transform,Centre,"ring",color,new Vector2(1.3f,1.45f),duration,267);game.Sound("guard");
        }
        public void Take(int raw)
        {
            if(Down || immune>0 || game.State!=GameState.Exploring || game.Room.Peaceful)return;
            int hit=Mathf.Max(1,raw-Defence);
            if(block>0)hit=Mathf.Max(1,Mathf.CeilToInt(hit*.23f));
            int absorbed=Mathf.Min(hit,barrier);barrier-=absorbed;hit-=absorbed;
            immune=.34f;if(hit==0){game.Sound("guard",.6f);return;}
            Health=Mathf.Max(0,Health-hit);view.Hurt();game.Sound("hit",.75f);
            if(Health==0)GoDown();
        }
        void GoDown(){Down=true;move=Vector2.zero;body.velocity=Vector2.zero;view.Play("death",1);game.HeroDown(this);}

        // Training yard helpers
        public int AttacksMade { get; private set; }
        public void Wound(float share) { if (!Down) Health = Mathf.Clamp(Mathf.RoundToInt(Stats.health * share), 1, Stats.health); }
        public void KnockDown() { if (Down) return; Health = 0; GoDown(); }
        public bool Drink(bool mana)
        {
            string id=mana?"blue":"red";
            if(Down)return false;
            var bag=Bag;   // each player drinks from their own bag
            if(mana && !IsMage){game.Notify("The Knight does not use mana.");return false;}
            if(mana?Mana>=Stats.mana:Health>=Stats.health){game.Notify(mana?"Mana is full.":"Health is full.");return false;}
            if(!bag.Take(id)){game.Notify(mana?"No mana potions left.":"No healing potions left.");return false;}
            int amount=bag.Catalog[id].power;
            if(mana)Mana=Mathf.Min(Stats.mana,Mana+amount);else Health=Mathf.Min(Stats.health,Health+amount);
            VisualPulse.Show(transform,Centre,"heal",mana?PixelArt.Ice:Color.white,new Vector2(1,1.35f),.42f,265,false,5);
            game.Notify(mana?"Mana restored.":"Health restored.");game.Sound("key",.5f);return true;
        }
    }
}
