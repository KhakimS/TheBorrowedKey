using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.Build.Reporting;

namespace BorrowedKey.Editor
{
    public static class DungeonAuthoring
    {
        public const string ScenePath="Assets/Scenes/EscapeFromTheDungeon.unity";
        const string PrefabDir="Assets/Prefabs/", DataDir="Assets/Resources/";
        static WorldInteract[] usePrefabs;
        // One entry per room, in RoomIndex order. halfSize must match the playable floor of the background art.
        static readonly string[] roomNames={"Prison Cell","Guard Corridor","Abandoned Storehouse","The Crypt","Orc Warren","Merchant's Chamber","Necromancer's Sanctum"};
        static readonly Vector2[] sizes={new Vector2(5.2f,2.58f),new Vector2(6.85f,3.12f),new Vector2(7.25f,3.2f),
            new Vector2(6.95f,3.32f),new Vector2(7.25f,3.2f),new Vector2(6,2.93f),new Vector2(8.35f,3.85f)};
        // Background art per room (Rooms/roomN.png). The Orc Warren reuses the storehouse floor with a mossy tint
        // until it gets its own art: drop in room7.png, set its entry here to 7 and its tint to white.
        static readonly int[] roomArt={1,2,3,4,3,5,6};
        static readonly Color[] roomTint={Color.white,Color.white,Color.white,Color.white,new Color(.80f,.92f,.72f),Color.white,Color.white};

        // HAND-BUILT ROOMS. A room with a name here is NOT generated: it lives in Assets/Prefabs/Rooms/<name>.prefab,
        // you edit it by hand in Unity, and "Build level scene" only places that prefab. Rebuilding never touches it.
        // The first build creates the prefab from the layout below as a starting point; after that, the code layout,
        // roomArt and roomTint entries for that room are ignored. To hand-build another room, put its name here.
        static readonly string[] handBuilt={null,null,null,null,"OrcWarren",null,null};
        const string RoomPrefabDir=PrefabDir+"Rooms/", PropPrefabDir=PrefabDir+"Props/", SpawnPrefabDir=PrefabDir+"Spawns/";
        // Props you walk through instead of bumping into.
        static readonly string[] flatProps={"bones","coins","web","rail","torch","banner"};
        // Sprites that belong to doors/chests/keys: use the real prefabs in Assets/Prefabs for those.
        static readonly string[] notProps={"open","openchest","door","key","stairs"};

        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            if(Application.isBatchMode)return;
            EditorApplication.delayCall+=()=>{
                if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)return;
                var active=SceneManager.GetActiveScene();
                if(active.isDirty || active.path.Length!=0)return;
                if(File.Exists(ScenePath))EditorSceneManager.OpenScene(ScenePath);
            };
        }
        static void Dir(string path){Directory.CreateDirectory(path);}
        static GameObject Child(Transform parent,string name,Vector2 pos)
        {
            var obj=new GameObject(name);if(parent)obj.transform.SetParent(parent,false);obj.transform.localPosition=pos;return obj;
        }
        static T Data<T>(string dir,string name) where T:ScriptableObject
        {
            string path=DataDir+dir+"/"+name+".asset";
            var result=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!result){result=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(result,path);}
            EditorUtility.SetDirty(result);return result;
        }
        static void Item(string id,string name,string icon,ItemKind kind,Rarity rarity,Affinity who,int power,int buy,int sell,string desc)
        {
            var i=Data<ItemData>("Items",id);i.id=id;i.title=name;i.icon=icon;i.kind=kind;i.rarity=rarity;i.affinity=who;
            i.power=power;i.buyPrice=buy;i.sellPrice=sell;i.description=desc;
        }
        static ClassData[] MakeData()
        {
            const ItemKind w=ItemKind.Weapon,t=ItemKind.Treasure;const Rarity c=Rarity.Common,u=Rarity.Uncommon,r=Rarity.Rare,e=Rarity.Epic;
            const Affinity any=Affinity.Any,k=Affinity.Knight,m=Affinity.Mage;
            Item("key","Brass cell key","key",ItemKind.Quest,c,any,0,0,0,"Three teeth and a loop of black thread.");
            Item("red","Healing potion","potion",ItemKind.Healing,c,any,45,12,5,"A bitter tonic sealed with red wax.");
            Item("blue","Mana potion","mana",ItemKind.Mana,c,any,42,10,4,"Clear blue spirit distilled from moonwort.");
            Item("iron","Notched sword","blade",w,c,k,12,0,2,"An old blade salvaged from the guard rack.");
            Item("twig","Ash wand","staff",w,c,m,10,0,2,"A broken staff with a spark left in the grain.");
            Item("guardsword","Watch sword","uniqueblade",w,u,k,17,0,12,"The guard captain kept the edge sharp.");
            Item("ashstaff","Copper crook","staff",w,u,m,15,0,12,"Copper wire guides each bolt down the shaft.");
            Item("sunsword","Sunward, the ward blade","uniqueblade",w,r,k,25,54,25,"A single brass word is set into its fuller.");
            Item("moonstaff","Vesper, the moon staff","uniquestaff",w,r,m,22,54,25,"Its silver tip drinks the torchlight.");
            Item("coat","Riveted mantle","guard",ItemKind.Armour,u,any,3,22,10,"Overlapping rings protect the shoulders.");
            Item("charm","Watchman's charm","charm",ItemKind.Armour,r,any,5,0,20,"Warm brass bears the mark of the old watch.");
            Item("scrap","Iron clasp","scrap",t,c,any,0,0,6,"A small fitting a smith can use again.");
            Item("ruby","Burial ruby","gem",t,r,any,0,0,24,"A cut stone lifted from a loose tomb slab.");
            Item("heart","Graveheart","shard",t,e,any,0,0,60,"A violet crystal from the heart of the ritual.");
            Item("oath","Oath at Daybreak","epicblade",w,e,k,36,0,54,"The jailer's oath runs in gold along the edge.");
            Item("lastlight","Lastlight Crozier","epicstaff",w,e,m,33,0,54,"The last light of dawn holds inside its ring.");
            var knight=Data<ClassData>("Classes","Knight");knight.role=HeroClass.Knight;knight.actor="hero";knight.startingWeapon="iron";
            knight.health=125;knight.mana=0;knight.defence=3;knight.speed=3.55f;knight.abilities=new[]{"Sword Slash","Shield Block","Dash Strike"};
            knight.icons=new[]{"blade","guard","dash"};knight.costs=new[]{0,0,0};knight.cooldowns=new[]{2.2f,6f,4.3f};
            var mage=Data<ClassData>("Classes","Mage");mage.role=HeroClass.Mage;mage.actor="mage";mage.startingWeapon="twig";
            mage.health=88;mage.mana=95;mage.defence=1;mage.speed=3.8f;mage.abilities=new[]{"Fireball","Frost Blast","Arcane Shield"};
            mage.icons=new[]{"fire","frost","ward"};mage.costs=new[]{12,18,21};mage.cooldowns=new[]{2.3f,5f,7f};
            return new[]{knight,mage};
        }
        static T SavePrefab<T>(GameObject obj,string path) where T:Component
        {
            var asset=PrefabUtility.SaveAsPrefabAsset(obj,PrefabDir+path+".prefab");UnityEngine.Object.DestroyImmediate(obj);return asset.GetComponent<T>();
        }
        static T Actor<T>(string name,bool hero) where T:Component
        {
            var go=new GameObject(name);go.layer=hero?9:10;
            var rb=go.AddComponent<Rigidbody2D>();rb.gravityScale=0;rb.constraints=RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode=CollisionDetectionMode2D.Continuous;rb.interpolation=RigidbodyInterpolation2D.Interpolate;
            var col=go.AddComponent<CircleCollider2D>();col.radius=name=="Necromancer"?.46f:name=="Orc"?.34f:.25f;
            go.AddComponent<ActorView>();go.AddComponent<T>();return SavePrefab<T>(go,name);
        }
        static Sprite Art(string key)=>AssetDatabase.LoadAssetAtPath<Sprite>(DungeonImporter.Prefix+key+".png");
        static WorldInteract Interactive(UseKind kind)
        {
            var go=new GameObject(kind.ToString());var p=go.AddComponent<WorldInteract>();p.kind=kind;
            string art=kind==UseKind.Key?"key":kind==UseKind.CellGate?"rail":kind==UseKind.Forward||kind==UseKind.Escape?"door":
                kind==UseKind.Return?"stairs":kind==UseKind.HiddenChest?"coffin":kind==UseKind.Merchant?null:"chest";
            if(art!=null){
                var sp=Art("Props/"+art);float off=kind==UseKind.Return?.1f:sp.bounds.extents.y-.03f;
                p.visual=PixelArt.Child(go.transform,"Artwork",sp,new Vector2(0,off),200);
                if(kind==UseKind.Return){p.visual.transform.localScale=new Vector3(.79f,.47f,1);p.visual.color=new Color(.68f,.69f,.70f);}
                if(kind==UseKind.Vault){p.visual.color=new Color(.91f,.69f,1);p.visual.transform.localScale=Vector3.one*1.24f;}
            }
            if(kind==UseKind.CellGate){
                var solid=Child(go.transform,"Iron gate collision",Vector2.zero);solid.layer=8;
                p.barrier=solid.AddComponent<BoxCollider2D>();((BoxCollider2D)p.barrier).size=new Vector2(1.49f,.19f);
            }
            return SavePrefab<WorldInteract>(go,kind.ToString());
        }
        static void Box(Transform root,string name,Vector2 at,Vector2 size)
        {var obj=Child(root,name,at);obj.layer=8;obj.AddComponent<BoxCollider2D>().size=size;}
        static void Furnish(DungeonRoom room,string name,float x,float y,float width=0,bool solid=true)
        {
            var go=Child(room.transform,name,new Vector2(x,y));var sp=Art("Props/"+name);float scale=width>0?width/sp.bounds.size.x:1;
            var visual=PixelArt.Child(go.transform,"Artwork",sp,new Vector2(0,sp.bounds.extents.y*scale-.05f),PixelArt.Depth(y));
            visual.transform.localScale=Vector3.one*scale;
            if(solid){go.layer=8;var c=go.AddComponent<BoxCollider2D>();c.size=new Vector2(sp.bounds.size.x*scale*.75f,Mathf.Min(.56f,sp.bounds.size.y*scale*.4f));c.offset=new Vector2(0,.12f);}
        }
        static void Place(DungeonRoom room,UseKind kind,float x,float y,int tier=0)
        {
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(usePrefabs[(int)kind].gameObject,room.transform);
            obj.transform.localPosition=new Vector3(x,y,0);var point=obj.GetComponent<WorldInteract>();point.lootTier=tier;
            if(point.visual){point.visual.sortingOrder=kind==UseKind.Return?2:PixelArt.Depth(y);
                PrefabUtility.RecordPrefabInstancePropertyModifications(point.visual);}
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(point);
        }
        static void Spawn(DungeonRoom r,EnemyKind kind,float x,float y){Child(r.transform,kind+" spawn",new Vector2(x,y)).AddComponent<SpawnPoint>().kind=kind;}
        static DungeonRoom HandBuiltRoom(int i,Transform root)
        {
            string path=RoomPrefabDir+handBuilt[i]+".prefab";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!asset){
                // First time only: start from the code layout, make every prop draggable, save it as the room prefab.
                Dir(RoomPrefabDir);
                var starter=MakeRoom(i,root);starter.transform.localPosition=Vector3.zero;
                foreach(Transform child in starter.transform){
                    var art=child.Find("Artwork");if(!art)continue;
                    var use=child.GetComponent<WorldInteract>();if(use && use.kind==UseKind.Return)continue;
                    child.gameObject.AddComponent<DepthSort>().target=art.GetComponent<SpriteRenderer>();
                }
                asset=PrefabUtility.SaveAsPrefabAsset(starter.gameObject,path);UnityEngine.Object.DestroyImmediate(starter.gameObject);
                Debug.Log("Created hand-built room "+path+". Edit it by hand from now on; Build level scene will not overwrite it.");
            }
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(asset,root);
            obj.transform.localPosition=new Vector3(i*22,0,0);
            var room=obj.GetComponent<DungeonRoom>();
            if(!room)throw new InvalidOperationException(path+" needs a DungeonRoom component on its root object");
            room.index=i;
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(room);
            return room;
        }
        // Drag-and-drop building blocks: one prefab per prop sprite and per enemy spawn. Only missing ones are created,
        // so your own changes to these prefabs are kept.
        [MenuItem("Dungeon/Make prop and spawn prefabs")]
        public static void MakeBuildingBlocks()
        {
            Dir(PropPrefabDir);Dir(SpawnPrefabDir);AssetDatabase.Refresh();
            foreach(string id in AssetDatabase.FindAssets("t:Sprite",new[]{DungeonImporter.Prefix+"Props"})){
                string name=Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(id));
                string path=PropPrefabDir+name+".prefab";
                if(Array.IndexOf(notProps,name)>=0 || File.Exists(path))continue;
                var sp=Art("Props/"+name);if(!sp)continue;
                float scale=1f/sp.bounds.size.x;   // 1 unit wide; resize with the Transform scale
                var go=new GameObject(name);
                var visual=PixelArt.Child(go.transform,"Artwork",sp,new Vector2(0,sp.bounds.extents.y*scale-.05f),200);
                visual.transform.localScale=Vector3.one*scale;
                go.AddComponent<DepthSort>().target=visual;
                if(Array.IndexOf(flatProps,name)<0){
                    go.layer=8;var c=go.AddComponent<BoxCollider2D>();
                    c.size=new Vector2(sp.bounds.size.x*scale*.75f,Mathf.Min(.56f,sp.bounds.size.y*scale*.4f));c.offset=new Vector2(0,.12f);
                }
                PrefabUtility.SaveAsPrefabAsset(go,path);UnityEngine.Object.DestroyImmediate(go);
            }
            foreach(EnemyKind kind in Enum.GetValues(typeof(EnemyKind))){
                string path=SpawnPrefabDir+kind+" spawn.prefab";if(File.Exists(path))continue;
                var go=new GameObject(kind+" spawn");go.AddComponent<SpawnPoint>().kind=kind;
                PrefabUtility.SaveAsPrefabAsset(go,path);UnityEngine.Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
        }
        static DungeonRoom MakeRoom(int i,Transform root)
        {
            var room=Child(root,(i+1).ToString("00")+"  "+roomNames[i],new Vector2(i*22,0)).AddComponent<DungeonRoom>();
            room.index=i;room.roomName=roomNames[i];room.halfSize=sizes[i];float w=sizes[i].x,h=sizes[i].y;
            PixelArt.Child(room.transform,"Dungeon masonry",Art("Rooms/room"+roomArt[i]),Vector2.zero,-50).color=roomTint[i];
            Box(room.transform,"West wall",new Vector2(-w-.16f,0),new Vector2(.32f,2*h+1));
            Box(room.transform,"East wall",new Vector2(w+.16f,0),new Vector2(.32f,2*h+1));
            Box(room.transform,"North wall",new Vector2(0,h+.17f),new Vector2(2*w+.6f,.34f));
            Box(room.transform,"South wall",new Vector2(0,-h-.17f),new Vector2(2*w+.6f,.34f));
            Place(room,i==RoomIndex.Sanctum?UseKind.Escape:UseKind.Forward,0,h-.12f);
            if(i>0)Place(room,UseKind.Return,0,-h+.15f);
            const EnemyKind sk=EnemyKind.Skeleton,ar=EnemyKind.Archer,orc=EnemyKind.Orc;
            switch(i){
                case RoomIndex.Cell:
                    Place(room,UseKind.Key,.62f,-1.42f);Place(room,UseKind.CellGate,0,.13f);
                    for(int sign=-1;sign<=1;sign+=2){
                        float width=w-.745f;float centre=sign*(.745f+width/2);
                        Box(room.transform,"Iron partition",new Vector2(centre,.13f),new Vector2(width,.19f));
                        int count=Mathf.CeilToInt(width/1.5f);
                        for(int n=0;n<count;n++)Furnish(room,"rail",sign*(.745f+(n+.5f)*width/count),.13f,width/count,false);
                    }
                    Furnish(room,"bed",-3.65f,-1.9f,1.12f);Furnish(room,"pot",3.85f,-1.48f,.63f);Furnish(room,"weapons",3.45f,1.55f,1.1f);break;
                case RoomIndex.Corridor:
                    Furnish(room,"weapons",-4.9f,1.62f,1.23f);Furnish(room,"barrel",4.6f,-.7f,.79f);Furnish(room,"crate",4.95f,.12f,.85f);
                    Spawn(room,sk,-1.85f,.75f);Spawn(room,ar,3.15f,1.62f);break;
                case RoomIndex.Storehouse:
                    Furnish(room,"crate",-4.7f,-.15f,1.1f);Furnish(room,"crate",-5.68f,.20f,.90f);Furnish(room,"barrel",4.65f,.4f,.88f);
                    Furnish(room,"barrel",5.35f,1.3f,.82f);Furnish(room,"sack",-4.8f,2,.62f);Furnish(room,"shelf",2.45f,2.1f,1.2f);
                    Place(room,UseKind.Chest,-3.65f,1.35f,1);Place(room,UseKind.Chest,3.86f,-1.58f,2);
                    Spawn(room,sk,-1.65f,.54f);Spawn(room,ar,3.5f,1.64f);break;
                case RoomIndex.Crypt:
                    Furnish(room,"coffin",-3.3f,1.02f,1.18f);Furnish(room,"coffin",3.3f,1.02f,1.18f);
                    Furnish(room,"bones",-4.55f,-1.72f,.71f,false);Furnish(room,"bones",4.72f,-1.8f,.60f,false);
                    Place(room,UseKind.HiddenChest,-5.47f,1.05f,3);
                    Spawn(room,sk,-1.48f,.27f);Spawn(room,sk,1.12f,.95f);Spawn(room,ar,-4.75f,2f);Spawn(room,ar,4.7f,1.7f);break;
                case RoomIndex.OrcWarren:
                    Furnish(room,"weapons",-5.4f,1.9f,1.2f);Furnish(room,"sack",-3.9f,2.1f,.62f);Furnish(room,"crate",-5.3f,.35f,.95f);
                    Furnish(room,"barrel",-5.7f,-1.2f,.82f);Furnish(room,"table",4.3f,1.45f,1.6f);Furnish(room,"barrel",5.6f,-.4f,.85f);
                    Furnish(room,"bones",-2.6f,-1.9f,.75f,false);Furnish(room,"bones",3.1f,-1.6f,.7f,false);
                    Spawn(room,orc,-2.4f,1.1f);Spawn(room,orc,2.6f,.6f);Spawn(room,sk,-.9f,1.9f);Spawn(room,ar,1.6f,2.35f);break;
                case RoomIndex.Merchant:
                    Furnish(room,"flasks",-3.65f,1.55f,1.25f);Furnish(room,"shelf",-2.25f,1.7f,1.24f);
                    Furnish(room,"anvil",3.1f,1.43f,1.02f);Furnish(room,"weapons",4.32f,1.68f,1.02f);
                    Furnish(room,"table",-2.12f,.23f,1.7f);Furnish(room,"lantern",-4.38f,-.12f,.48f);Place(room,UseKind.Merchant,-2.1f,.94f);break;
                case RoomIndex.Sanctum:
                    Furnish(room,"crystal",-6.0f,2.31f,1.19f);Furnish(room,"crystal",6.0f,2.31f,1.19f);
                    Furnish(room,"bones",-5.45f,-1.9f,.9f,false);Furnish(room,"bones",5.36f,-1.65f,.86f,false);
                    Spawn(room,EnemyKind.Necromancer,0,1.84f);Place(room,UseKind.Vault,2.12f,2.25f,4);break;
            }
            return room;
        }
        // RETIRED (2026-12-16): the scene is now edited by hand (Canvas UI, hand-built room prefabs).
        // Rebuilding would delete all of that, so the "Dungeon/Build level scene" menu was removed.
        // Do not call Create(). This code is kept only until the generator is deleted for good.
        static void Create()
        {
            Dir(PrefabDir);Dir(DataDir+"Items");Dir(DataDir+"Classes");Dir("Assets/Scenes");
            AssetDatabase.Refresh();
            foreach(string id in AssetDatabase.FindAssets("t:Texture2D",new[]{DungeonImporter.Prefix.TrimEnd('/')})){
                var t=AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(id)) as TextureImporter;
                if(t && DungeonImporter.Configure(t))t.SaveAndReimport();
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.position=new Vector3(0,0,-10);
            var view=cam.AddComponent<Camera>();view.orthographic=true;view.orthographicSize=5.55f;
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.047f,.063f,.086f);cam.AddComponent<AudioListener>();
            var root=new GameObject("Escape from the Dungeon");var game=root.AddComponent<DungeonGame>();root.AddComponent<DungeonHud>();
            game.View=view;game.classes=MakeData();
            game.heroPrefabs=new[]{Actor<PlayerHero>("Knight",true),Actor<PlayerHero>("Mage",true)};
            // Same order as EnemyKind.
            game.enemyPrefabs=new[]{Actor<Enemy>("Skeleton",false),Actor<Enemy>("Archer",false),Actor<Enemy>("Necromancer",false),Actor<Enemy>("Orc",false)};
            var projectile=new GameObject("Projectile");projectile.AddComponent<Projectile>();game.projectilePrefab=SavePrefab<Projectile>(projectile,"Projectile");
            usePrefabs=new WorldInteract[Enum.GetValues(typeof(UseKind)).Length];
            foreach(UseKind kind in Enum.GetValues(typeof(UseKind)))usePrefabs[(int)kind]=Interactive(kind);
            if(roomNames.Length!=RoomIndex.Count||sizes.Length!=RoomIndex.Count||roomArt.Length!=RoomIndex.Count||roomTint.Length!=RoomIndex.Count||handBuilt.Length!=RoomIndex.Count)
                throw new InvalidOperationException("DungeonAuthoring room tables must have "+RoomIndex.Count+" entries");
            MakeBuildingBlocks();
            game.rooms=new DungeonRoom[RoomIndex.Count];
            for(int i=0;i<RoomIndex.Count;i++)game.rooms[i]=handBuilt[i]!=null?HandBuiltRoom(i,root.transform):MakeRoom(i,root.transform);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            PlayerSettings.productName="The Borrowed Key";PlayerSettings.companyName="Dungeon Escape";
            PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;PlayerSettings.usePlayerLog=true;
            EditorSettings.defaultBehaviorMode=EditorBehaviorMode.Mode2D;AssetDatabase.SaveAssets();
        }
        [MenuItem("Dungeon/Build Windows player")]
        public static void BuildWindows()
        {
            string project=Path.GetDirectoryName(Application.dataPath);
            string folder=Path.Combine(project,"Builds","Windows");Directory.CreateDirectory(folder);
            var rep=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=Path.Combine(folder,"TheBorrowedKey.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
            if(rep.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Windows build: "+rep.summary.result);
        }
    }
}
