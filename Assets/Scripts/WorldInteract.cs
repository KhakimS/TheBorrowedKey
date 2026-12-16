using UnityEngine;

namespace BorrowedKey
{
    public sealed class WorldInteract : MonoBehaviour
    {
        public UseKind kind;
        public int lootTier;
        public SpriteRenderer visual;
        public Collider2D barrier;
        public bool Used { get; private set; }
        DungeonGame game;
        SpriteRenderer halo;
        public void Setup(DungeonGame owner)
        {
            game=owner;
            if(kind==UseKind.Merchant) gameObject.AddComponent<ActorView>().StartView("merchant",PixelArt.Gold,1);
            if(kind==UseKind.Key || kind==UseKind.Chest || kind==UseKind.Vault || kind==UseKind.Forward || kind==UseKind.Escape)
            {
                halo=PixelArt.Child(transform,"Interaction glow",PixelArt.Get("Effects/aura"),new Vector2(0,.28f),3);
                PixelArt.Resize(halo,kind==UseKind.Key?1.75f:2,1.1f);
            }
            Refresh();
        }
        public void Refresh()
        {
            if(!game) return;
            if(kind==UseKind.Vault && !game.BossDead) { if(visual)visual.enabled=false; if(halo)halo.enabled=false; return; }
            if(visual)visual.enabled=!Used || (kind!=UseKind.Key && kind!=UseKind.CellGate);
            if(halo) { halo.enabled=!Used; halo.color=kind==UseKind.Vault?PixelArt.Hex*.72f:PixelArt.Gold*.60f; }
            if(kind==UseKind.Forward || kind==UseKind.Escape)
            {
                bool open=kind==UseKind.Escape?game.BossDead:game.CanAdvance;
                if(visual)visual.sprite=PixelArt.Get("Props/"+(open?"open":"door"));
                if(halo)halo.color=open?new Color(.48f,.87f,.77f,.69f):new Color(.74f,.40f,.21f,.49f);
            }
        }
        public bool Available => game && !(kind==UseKind.Key && Used) && !(kind==UseKind.Vault && !game.BossDead) &&
            !(kind==UseKind.CellGate && Used) && !(kind==UseKind.HiddenChest && Used);
        public string Prompt
        {
            get { switch(kind) {
                case UseKind.Key: return "Take the brass key";
                case UseKind.CellGate: return game.HasKey?"Unlock the cell":"Inspect the cell lock";
                case UseKind.Forward: return game.CanAdvance?"Enter the next room":"Inspect the sealed door";
                case UseKind.Return: return game.Room.Alive>0?"Inspect the sealed stair":"Return to the previous room";
                case UseKind.Merchant: return "Speak to the Merchant";
                case UseKind.HiddenChest: return "Search the loose stone";
                case UseKind.Escape: return game.BossDead?"Take the stairs outside":"Inspect the ward";
                default: return Used?"Inspect empty chest":kind==UseKind.Vault?"Open the ritual coffer":"Open the chest";
            }}
        }
        public void Use()
        {
            if(!Available || game.State!=GameState.Exploring) return;
            switch(kind) {
                case UseKind.Key:
                    Used=true; game.HasKey=true; game.Hero.Bag.Add("key"); game.Sound("key"); Refresh(); game.Talk(Story.Key); break;
                case UseKind.CellGate:
                    if(!game.HasKey){game.Notify("The iron lock has three narrow teeth.");return;}
                    Used=true; game.GateOpen=true; if(barrier)barrier.enabled=false; if(visual)visual.enabled=false;
                    game.Hero.Bag.RecoverKit(game.Hero.Stats); game.Sound("door"); game.RefreshDoors(); game.Talk(Story.Gate(game.IsMage)); break;
                case UseKind.Forward:
                    if(!game.CanAdvance){game.Notify(game.Room.index==RoomIndex.Cell?"Unlock the cell gate first.":game.Room.index==RoomIndex.Merchant?"Speak to the Merchant before you go.":"The guard ward holds while enemies remain.");return;}
                    game.EnterRoom(game.Room.index+1,true); break;
                case UseKind.Return:
                    if(game.Room.Alive>0){game.Notify("The ward has sealed both doors.");return;}
                    game.EnterRoom(game.Room.index-1,false); break;
                case UseKind.Merchant: game.OpenMerchant(); break;
                case UseKind.Escape:
                    if(!game.BossDead){game.Notify("The Necromancer's ward binds these steps.");return;}
                    if(!game.VaultClaimed){game.Notify("The ritual coffer is open. Claim what he took first.");return;}
                    game.Talk(Story.End(game.IsMage),game.Complete); break;
                default:
                    if(Used){game.Notify("The chest is empty.");return;}
                    Used=true; if(visual){visual.sprite=PixelArt.Get("Props/openchest");visual.color=Color.white;}
                    game.Loot(kind==UseKind.Vault?4:lootTier); Refresh(); break;
            }
        }
    }
}
