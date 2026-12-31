using UnityEngine;

namespace BorrowedKey
{
    [RequireComponent(typeof(Rigidbody2D),typeof(CircleCollider2D),typeof(ActorView))]
    public sealed class Enemy : MonoBehaviour
    {
        public EnemyKind Kind { get; private set; }
        public DarkKing King { get; private set; }
        public CastleCaster Caster { get; private set; }
        public CastleCaster Summoner { get; set; }
        public bool IsBoss => Kind==EnemyKind.Necromancer || Kind==EnemyKind.DarkKing;
        public string BossTitle => King ? King.Title : "Necromancer  ·  Phase " + (SecondPhase ? "II" : "I");
        public bool IsOrc => Kind==EnemyKind.Orc;
        public bool IsGoblin => Kind==EnemyKind.Goblin;
        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public bool SecondPhase { get; private set; }
        public Vector2 Centre => room ? room.AimPoint(transform.position,
            King ? King.scale * .5f : Caster ? Caster.scale * .44f :
            IsBoss ? .75f : IsOrc ? .56f : IsGoblin ? .36f : .44f) : (Vector2)transform.position;
        // Orc: slow, tanky brute with a long, telegraphed axe swing that hits hard.
        const float OrcScale=1.25f, OrcReach=1.1f, OrcHitRange=1.6f, OrcWindup=.58f, OrcRecovery=1.75f;
        // Goblin: small, fast swarmer. Low health, quick jabs that hit lightly, circles in from the side.
        const float GoblinScale=.82f, GoblinReach=.8f, GoblinHitRange=1.1f, GoblinWindup=.2f, GoblinRecovery=1.15f, GoblinSpeed=2.65f;
        DungeonGame game; DungeonRoom room; Rigidbody2D body; ActorView view;
        float attack,windup,slow,bossMove,ritual,summon,patrol; int side,counter;
        Vector2 home, intent, lockedAim;
        bool alert,dying;
        // Training yard: stands still, never attacks, and gets back up instead of dying.
        public bool Dummy { get; private set; }
        public int DummyHits { get; private set; }
        public void StartEnemy(DungeonGame owner,DungeonRoom stage,EnemyKind kind)
        {
            game=owner;room=stage;Kind=kind;home=transform.position;side=home.x<room.Origin.x?-1:1;
            body=GetComponent<Rigidbody2D>();view=GetComponent<ActorView>();
            Dummy = stage.doorRule == DoorRule.Training;
            if (kind == EnemyKind.DarkKing)
            {
                King = GetComponent<DarkKing>();
                MaxHealth = Health = King.health;
                view.StartView("king", new Color(1,.24f,.16f), King.scale);
                King.Begin(game, this, view, body);
                return;
            }
            if (kind == EnemyKind.CastleNecromancer)
            {
                Caster = GetComponent<CastleCaster>();
                MaxHealth = Health = Caster.health;
                view.StartView("necromancer", PixelArt.Hex, Caster.scale);
                Caster.Begin(game, this, view, side);
                return;
            }
            MaxHealth = kind switch
            {
                EnemyKind.Orc => 62 + stage.index * 4,
                _ when stage.InCastle => 30,
                EnemyKind.Necromancer => 215,
                EnemyKind.Archer => 24 + stage.index * 2,
                EnemyKind.Goblin => 16 + stage.index * 2,
                _ => 30 + stage.index * 3
            };
            Health = MaxHealth;
            string art=IsBoss?"necromancer":kind==EnemyKind.Archer?"archer":IsOrc?"orc":IsGoblin?"goblin":"skeleton";
            view.StartView(art,IsBoss?PixelArt.Hex:new Color(.96f,.47f,.39f),IsBoss?1.55f:IsOrc?OrcScale:IsGoblin?GoblinScale:1);
            attack=1.0f+Mathf.Abs(home.x-room.Origin.x)*.13f;bossMove=6;ritual=4;summon=2.9f;patrol=Mathf.Abs(home.x);
        }
        public void Halt(){if(body)body.velocity=Vector2.zero;intent=Vector2.zero;}
        void FixedUpdate(){if(body && !dying && game.State==GameState.Exploring)body.velocity=intent;}
        void Update()
        {
            if(!game || !game.Hero || dying || game.State!=GameState.Exploring || game.InputLocked)return;
            if(Dummy){intent=Vector2.zero;return;}
            float dt=Time.deltaTime;attack-=dt;slow-=dt;patrol+=dt;intent=Vector2.zero;
            // In co-op this is the closest hero still standing; in single player it is always the hero.
            var hero=game.Target(transform.position);
            Vector2 feet=transform.position, to=hero.Feet-feet;
            float dist=to.magnitude;Vector2 dir=to.normalized;
            if (King) { intent = King.Tick(dt, to); return; }
            if (Caster) { Caster.Tick(dt); return; }
            if(Kind == EnemyKind.Necromancer){BossBrain(dt,dir,hero);return;}
            if(!alert)alert=dist<5.9f && room.LineOpen(Centre,hero.Centre);
            if(!alert){
                Vector2 post=home+Vector2.right*(Mathf.Sin(patrol*.78f)*.65f);
                Walk(post-feet,.64f);return;
            }
            if(windup>0){
                windup-=dt;view.Look(lockedAim);
                if(windup<=0){
                    if(Kind==EnemyKind.Archer){game.Shoot(Centre,lockedAim,ShotKind.Arrow,10+room.index);game.Sound("arrow",.28f);}
                    else if(IsOrc){
                        if(dist<OrcHitRange && room.LineOpen(Centre,hero.Centre))hero.Take(19+room.index);
                        game.Sound("hit",.5f);
                    }
                    else if(IsGoblin){
                        if(dist<GoblinHitRange && room.LineOpen(Centre,hero.Centre))hero.Take(4+room.index);
                        game.Sound("slash",.25f);
                    }
                    else if(dist<1.28f && room.LineOpen(Centre,hero.Centre))hero.Take(Summoner ? 12 : 12+room.index);
                }return;
            }
            bool clear=room.LineOpen(Centre,hero.Centre);
            if(Kind==EnemyKind.Archer){
                if(attack<=0 && dist<7.8f && clear){Prepare(dir,.46f,1.9f);return;}
                Vector2 strafe=Vector2.Perpendicular(dir)*side;
                if(dist<2.7f)Walk(-dir+strafe*.38f,1.45f);
                else if(dist>4.7f || !clear)Walk(dir+strafe*.15f,1.45f);
                else{view.Motion(Vector2.zero);view.Look(dir);}
            }else if(IsOrc){
                if(dist>OrcReach || !clear)Walk(dir,1.2f+.06f*room.index);
                else if(attack<=0)Prepare(dir,OrcWindup,OrcRecovery);
                else{view.Motion(Vector2.zero);view.Look(dir);}
            }else if(IsGoblin){
                // Swarm: run in at an angle (left- and right-side goblins flank from opposite sides).
                if(dist>GoblinReach || !clear)Walk(dir+Vector2.Perpendicular(dir)*side*(dist>2f?.45f:0),GoblinSpeed+.05f*room.index);
                else if(attack<=0)Prepare(dir,GoblinWindup,GoblinRecovery);
                else{view.Motion(Vector2.zero);view.Look(dir);}
            }else if(dist>.88f || !clear)Walk(dir,Summoner ? 1.8f : 1.65f+.08f*room.index);
            else if(attack<=0)Prepare(dir,.30f,1.12f);
            else{view.Motion(Vector2.zero);view.Look(dir);}
        }
        void Walk(Vector2 dir,float speed)
        {
            intent=room.Steer(transform.position,dir,side)*speed*(slow>0?.42f:1);
            view.Motion(intent);
        }
        void Prepare(Vector2 dir,float lead,float recovery)
        {
            lockedAim=dir;windup=lead;attack=recovery;view.Look(dir);view.Play("attack",lead+.12f);
            VisualPulse.Show(room.transform,Centre+dir*(IsOrc?.4f:.24f),"aura",new Color(1,.53f,.26f,.76f),Vector2.one*(IsOrc?1.2f:IsGoblin?.55f:.75f),lead,246);
        }
        void BossBrain(float dt,Vector2 dir,PlayerHero hero)
        {
            bossMove-=dt;ritual-=dt;summon-=dt;view.Motion(Vector2.zero);view.Look(dir);
            if(bossMove<=0){
                Vector2[] posts={new Vector2(-3.8f,1.65f),new Vector2(3.8f,.9f),new Vector2(0,2.10f),new Vector2(-2.7f,-.35f)};
                VisualPulse.Show(room.transform,Centre,"aura",PixelArt.Hex,Vector2.one*2,.32f,264,true);
                Vector2 to=room.Origin+posts[counter++%posts.Length];body.position=to;transform.position=to;
                bossMove=SecondPhase?4.8f:6.2f;
            }
            if(attack<=0){
                Vector2 aim=(hero.Centre-Centre).normalized;view.Look(aim);view.Play("attack",.38f);game.Shoot(Centre,aim,ShotKind.Hex,SecondPhase?19:15);
                if(SecondPhase)for(int sign=-1;sign<=1;sign+=2)game.Shoot(Centre,Quaternion.Euler(0,0,17*sign)*aim,ShotKind.Hex,16);
                attack=SecondPhase?1.0f:1.62f;game.Sound("dark",.48f);
            }
            if(ritual<=0){DarkRitual.Cast(game,hero.Feet,SecondPhase?1.28f:1.06f,SecondPhase?.93f:1.23f,SecondPhase?27:21);ritual=SecondPhase?3.0f:4.6f;}
            if(SecondPhase && summon<=0 && room.Alive<3){
                Vector2 at=room.Origin+new Vector2(counter%2==0?-2.8f:2.8f,-.7f);
                room.Spawn(game,EnemyKind.Skeleton,at);summon=6.8f;
            }
        }
        public void Chill(float duration){slow=Mathf.Max(slow,duration);}
        public void Take(int damage)
        {
            if(dying || (King && King.Protected))return;
            if (Dummy)
            {
                DummyHits++;
                Health = Mathf.Max(0, Health - damage);
                view.Hurt();
                VisualPulse.Show(room.transform,Centre,"impact",Color.white,new Vector2(.55f,.55f),.19f,275,false,5);
                if (Health == 0) { Health = MaxHealth; VisualPulse.Show(room.transform,Centre,"heal",Color.white,new Vector2(1,1.35f),.42f,265,false,5); }
                return;
            }
            alert = true;
            Health = King ? King.ApplyDamage(Health, damage) : Mathf.Max(0,Health-damage);
            view.Hurt();
            VisualPulse.Show(room.transform,Centre,"impact",Color.white,new Vector2(.55f,.55f),.19f,275,false,5);
            if(Health==0){
                dying=true;Halt();GetComponent<CircleCollider2D>().enabled=false;room.Enemies.Remove(this);
                if (Caster) Caster.CancelCasts();
                if (King) King.Stop();
                view.Play("death",.42f);
                game.EnemyDied(this);
                if (!King) Destroy(gameObject,.43f);
                return;
            }
            if(Kind == EnemyKind.Necromancer && !SecondPhase && Health*2<=MaxHealth){SecondPhase=true;attack=.82f;summon=.85f;game.Talk(Story.Phase);}
        }
        public void Dismiss(){dying=true;room.Enemies.Remove(this);gameObject.SetActive(false);Destroy(gameObject);}
    }
}
