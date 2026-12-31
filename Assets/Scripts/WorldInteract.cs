using UnityEngine;

namespace BorrowedKey
{
    public sealed class WorldInteract : MonoBehaviour
    {
        public UseKind kind;
        public int lootTier;
        public LanternSpeaker speaker;
        public GameObject highlight;
        public SpriteRenderer visual;
        public Sprite closedSprite, openSprite;
        public GameObject seal;
        public Collider2D barrier;
        public bool Used { get; private set; }
        DungeonGame game;
        SpriteRenderer halo;
        public void OpenEntrance()
        {
            if (kind == UseKind.InnDoor && visual && openSprite) visual.sprite = openSprite;
        }
        public void Setup(DungeonGame owner)
        {
            game=owner;
            if(kind==UseKind.Merchant) gameObject.AddComponent<ActorView>().StartView("merchant",PixelArt.Gold,1);
            if(kind==UseKind.Key || kind==UseKind.Chest || kind==UseKind.Vault || kind==UseKind.Supplies || kind==UseKind.Forward || kind==UseKind.Escape)
            {
                halo=PixelArt.Child(transform,"Interaction glow",PixelArt.Get("Effects/aura"),new Vector2(0,.28f),3);
                PixelArt.Resize(halo,kind==UseKind.Key?1.75f:2,1.1f);
            }
            Refresh();
        }
        public void Refresh()
        {
            if(!game) return;
            if (kind == UseKind.Patron)
                speaker.marker.SetActive(!game.chapter.Heard(speaker.id));
            if (kind == UseKind.NorthRoad)
            {
                highlight.SetActive(game.chapter.Ready);
                visual.sprite = game.chapter.Ready ? openSprite : closedSprite;
            }
            if (seal) seal.SetActive(!game.CanAdvance);
            if(kind==UseKind.Vault && !game.BossDead) { if(visual)visual.enabled=false; if(halo)halo.enabled=false; return; }
            if (kind == UseKind.CellGate && visual && openSprite)
            {
                visual.enabled = true;
                visual.sprite = Used ? openSprite : closedSprite;
                if (Used) visual.sortingOrder = 70;
            }
            else if(visual)visual.enabled=!Used || (kind!=UseKind.Key && kind!=UseKind.CellGate);
            if(halo) { halo.enabled=!Used; halo.color=kind==UseKind.Vault?PixelArt.Hex*.72f:PixelArt.Gold*.60f; }
            if(kind==UseKind.Forward || kind==UseKind.Escape)
            {
                bool open=kind==UseKind.Escape?game.BossDead:game.CanAdvance;
                if (visual) visual.sprite = closedSprite && openSprite
                    ? (open ? openSprite : closedSprite) : PixelArt.Get("Props/"+(open?"open":"door"));
                if(halo)halo.color=open?new Color(.48f,.87f,.77f,.69f):new Color(.74f,.40f,.21f,.49f);
            }
        }
        public bool Available => game && isActiveAndEnabled && !(kind==UseKind.Key && Used) && !(kind==UseKind.Vault && !game.BossDead) &&
            !(kind==UseKind.CellGate && Used) && !((kind==UseKind.HiddenChest || kind==UseKind.Supplies) && Used);
        public string Prompt
        {
            get { switch(kind) {
                case UseKind.Kenny:
                case UseKind.Patron: return "Talk to " + speaker.displayName;
                case UseKind.Innkeeper: return game.chapter.MetInnkeeper ? "Trade with the Innkeeper" : "Talk to the Innkeeper";
                case UseKind.InnDoor: return "Enter The Last Lantern";
                case UseKind.NorthRoad: return game.chapter.Ready ? "Set out for battle" : "Check the north door";
                case UseKind.Key: return "Take the brass key";
                case UseKind.CellGate: return game.HasKey?"Unlock the cell":"Check the cell lock";
                case UseKind.Forward:
                    if (game.InTraining) return "Leave training and start the escape";
                    if (game.CanAdvance && game.Room.InCastle) return game.Room.objectiveDone;
                    return game.CanAdvance?"Enter the next room":"Check the locked door";
                case UseKind.Return: return game.Room.Alive>0 ? "Check the locked stairs" :
                    game.Room.InCastle ? "Return to the Entrance Hall" : "Return to the previous room";
                case UseKind.Merchant: return "Talk to the Merchant";
                case UseKind.HiddenChest: return "Search the loose stone";
                case UseKind.Escape: return game.BossDead?"Take the stairs out":"Check the locked stairs";
                default: return Used?"Check the empty chest":kind==UseKind.Vault?"Open the ritual chest":"Open the chest";
            }}
        }
        public void Use()
        {
            if(!Available || game.State!=GameState.Exploring) return;
            switch(kind) {
                case UseKind.Key:
                    Used=true; game.HasKey=true; foreach(var bag in game.Bags)bag.Add("key"); game.Sound("key"); Refresh(); game.Talk(Story.Key); break;
                case UseKind.CellGate:
                    if(!game.HasKey){game.Notify("It's locked. Find the key first.");return;}
                    Used = true;
                    game.GateOpen = true;
                    if (barrier) barrier.enabled = false;
                    foreach(var bag in game.Bags)bag.RecoverSupplies();
                    game.Sound("door");
                    game.RefreshDoors();
                    game.Talk(Story.Gate(game.SpeakerIsMage));
                    var cell = GetComponentInParent<PrisonCell>();
                    if (cell && visual) cell.Unlock(visual);
                    break;
                case UseKind.Forward:
                    if(game.InTraining){game.EndTraining();return;}
                    if(!game.CanAdvance){game.Notify(game.Room.lockedMessage);return;}
                    game.EnterRoom(game.Room.index+1,true); break;
                case UseKind.Return:
                    if(game.InTraining){game.Notify("The way into the dungeon is the north door.");return;}
                    if(game.Room.Alive>0){game.Notify("Locked! Defeat every enemy first.");return;}
                    game.EnterRoom(game.Room.index-1,false); break;
                case UseKind.Merchant: game.OpenMerchant(); break;
                case UseKind.Escape:
                    if(!game.BossDead){game.Notify("Locked! Defeat the Necromancer first.");return;}
                    if(!game.VaultClaimed){game.Notify("Open the ritual chest before you go.");return;}
                    game.chapter.Travel(game.chapter.forest); break;
                case UseKind.Kenny:
                case UseKind.Patron:
                case UseKind.Innkeeper: game.chapter.Speak(speaker); break;
                case UseKind.InnDoor: game.chapter.Travel(game.chapter.tavern); break;
                case UseKind.NorthRoad: game.chapter.InspectDoor(); break;
                case UseKind.Supplies:
                    Used=true;
                    visual.sprite=openSprite;
                    game.ClaimSupplies();
                    Refresh();
                    break;
                default:
                    if(Used){game.Notify("The chest is empty.");return;}
                    Used=true; if(visual){visual.sprite=PixelArt.Get("Props/openchest");visual.color=Color.white;}
                    game.Loot(kind==UseKind.Vault?4:lootTier); Refresh(); break;
            }
        }
    }
}
