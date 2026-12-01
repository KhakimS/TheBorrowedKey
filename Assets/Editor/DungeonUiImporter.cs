using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BorrowedKey.Editor
{
    public static class DungeonUiImporter
    {
        const string AssetPath="Assets/Resources/Themes/DungeonFantasy.asset";
        static readonly string[] Names={
            "panel_wood","panel_parchment","panel_stone","panel_dialog","portrait_frame","tooltip",
            "button_normal","button_hover","button_pressed","button_disabled",
            "button_square_normal","button_square_hover","button_square_pressed","button_square_disabled",
            "bar_frame_health","bar_frame_mana","bar_fill_health","bar_fill_mana",
            "slot_normal","slot_selected","slot_common","slot_rare","slot_epic",
            "tab_active","tab_inactive","scroll_track","scroll_thumb","scroll_arrow_up","scroll_arrow_down",
            "icon_sound","icon_inventory","icon_quest","icon_close","icon_back","icon_pause","icon_play",
            "toggle_on","toggle_off","banner_title","divider_line"
        };

        [MenuItem("Dungeon/Import Fantasy UI Pack...")]
        static void PickPack()
        {
            string path=EditorUtility.OpenFilePanel("Import the Fantasy UI pack","","zip");
            if(!string.IsNullOrEmpty(path)) Import(path);
        }

        static Texture2D ReadTexture(ZipArchive zip,string path)
        {
            var entry=zip.GetEntry(path);
            if(entry==null)throw new InvalidDataException("Missing image: "+path);
            using(var data=new MemoryStream())
            {
                using(var src=entry.Open())src.CopyTo(data);
                var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(t,data.ToArray()))throw new InvalidDataException(path);
                t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;
                t.name=Path.GetFileNameWithoutExtension(path);return t;
            }
        }

        static DungeonUiTheme.Glyph[] FontMetrics(Texture2D source,RectInt location)
        {
            var colors=source.GetPixels32();
            int columns=source.width/6,rows=source.height/11;
            var result=new DungeonUiTheme.Glyph[rows*columns];
            for(int i=0;i<result.Length;i++)
            {
                int x=i%columns*6,y=source.height-(i/columns+1)*11,min=6,max=-1;
                for(int col=0;col<6;col++)
                    for(int row=0;row<11;row++)
                        if(colors[(y+row)*source.width+x+col].a>20){min=Math.Min(min,col);max=Math.Max(max,col);}
                if(max<min){min=0;max=1;}
                result[i]=new DungeonUiTheme.Glyph{pixels=new RectInt(location.x+x+min,location.y+y,max-min+1,11),advance=max-min+2};
            }
            return result;
        }

        public static void Import(string path)
        {
            var sources=new List<Texture2D>();
            using(var zip=ZipFile.OpenRead(path))
            {
                Dictionary<string,string[]> rows;
                using(var reader=new StreamReader(zip.GetEntry("spritesheet/ui_atlas.csv").Open()))
                    rows=reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
                        .Skip(1).Select(line=>line.Split(',')).ToDictionary(row=>row[0]);
                foreach(var name in Names) sources.Add(ReadTexture(zip,"1x/"+rows[name][1]+"/"+name+".png"));
                var font=ReadTexture(zip,"1x/font/pixel_font.png");
                sources.Add(font);
                var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false){name="Dungeon interface atlas",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var uvs=atlas.PackTextures(sources.ToArray(),2,1024,false);
                RectInt RectAt(int i)
                {
                    var uv=uvs[i];
                    var r=new RectInt(Mathf.RoundToInt(uv.x*atlas.width),Mathf.RoundToInt(uv.y*atlas.height),
                        Mathf.RoundToInt(uv.width*atlas.width),Mathf.RoundToInt(uv.height*atlas.height));
                    if(r.width!=sources[i].width||r.height!=sources[i].height)throw new InvalidDataException("UI art was rescaled while packing.");
                    return r;
                }
                var regions=new DungeonUiTheme.Region[Names.Length];
                for(int i=0;i<Names.Length;i++)
                {
                    string name=Names[i];var r=rows[name];
                    int Border(int j) => int.TryParse(r[j],out int v)?v:0;
                    regions[i]=new DungeonUiTheme.Region{name=name,pixels=RectAt(i),left=Border(6),top=Border(7),
                        right=Border(8),bottom=Border(9),tile=name.StartsWith("panel_",StringComparison.Ordinal)||name=="tooltip"};
                }
                var glyphs=FontMetrics(font,RectAt(Names.Length));
                var pointer=ReadTexture(zip,"2x/cursors/cursor_hand.png");
                var crosshair=ReadTexture(zip,"2x/cursors/cursor_crosshair.png");
                Directory.CreateDirectory("Assets/Resources/Themes");AssetDatabase.Refresh();
                var skin=AssetDatabase.LoadAssetAtPath<DungeonUiTheme>(AssetPath);
                if(!skin){skin=ScriptableObject.CreateInstance<DungeonUiTheme>();AssetDatabase.CreateAsset(skin,AssetPath);}
                var previous=AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<Texture2D>().ToArray();
                foreach(var obj in new[]{atlas,pointer,crosshair})AssetDatabase.AddObjectToAsset(obj,skin);
                skin.atlas=atlas;skin.pointer=pointer;skin.crosshair=crosshair;skin.regions=regions;skin.glyphs=glyphs;
                EditorUtility.SetDirty(skin);AssetDatabase.SaveAssets();
                foreach(var old in previous)UnityEngine.Object.DestroyImmediate(old,true);
                foreach(var input in sources)UnityEngine.Object.DestroyImmediate(input);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceSynchronousImport);
            }
        }
    }
}
