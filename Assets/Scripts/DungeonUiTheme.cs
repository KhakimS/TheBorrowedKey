using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BorrowedKey
{
    [PreferBinarySerialization]
    public sealed class DungeonUiTheme : ScriptableObject
    {
        [Serializable]
        public struct Region
        {
            public string name;
            public RectInt pixels;
            public int left, top, right, bottom;
            public bool tile;
        }

        [Serializable]
        public struct Glyph
        {
            public RectInt pixels;
            public int advance;
        }

        public Texture2D atlas, pointer, crosshair;
        public Region[] regions;
        public Glyph[] glyphs;
    }

    // All coordinates are in the artwork's logical pixels. Surfaces are tiled once at
    // their requested size, so large panels keep their original masonry or wood grain.
    internal sealed class FantasyGui : IDisposable
    {
        readonly DungeonUiTheme theme;
        readonly Texture2D pointer, crosshair;
        readonly Dictionary<string,DungeonUiTheme.Region> regions = new Dictionary<string,DungeonUiTheme.Region>();
        readonly Dictionary<(string,int,int),Texture2D> surfaces = new Dictionary<(string,int,int),Texture2D>();
        readonly Color32[] pixels;
        readonly List<string> lines = new List<string>();
        readonly StringBuilder buffer = new StringBuilder();

        public FantasyGui(DungeonUiTheme theme)
        {
            this.theme=theme;
            foreach (var region in theme.regions) regions.Add(region.name,region);
            pixels=theme.atlas.GetPixels32();
            pointer=CursorTexture(theme.pointer);
            crosshair=CursorTexture(theme.crosshair);
        }

        // The atlas stores ARGB32 subassets. Unity's hardware cursor requires readable RGBA32.
        static Texture2D CursorTexture(Texture2D source)
        {
            var texture=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
#if UNITY_EDITOR
            texture.alphaIsTransparency=true;
#endif
            texture.SetPixels32(source.GetPixels32());
            texture.Apply(false,false);
            return texture;
        }

        Rect Uv(RectInt p) => new Rect((float)p.x/theme.atlas.width,(float)p.y/theme.atlas.height,
            (float)p.width/theme.atlas.width,(float)p.height/theme.atlas.height);

        public void Image(Rect dest,string name,Color? tint=null)
        {
            if (Event.current.type!=EventType.Repaint) return;
            var old=GUI.color;
            if (tint.HasValue) GUI.color=tint.Value;
            GUI.DrawTextureWithTexCoords(dest,theme.atlas,Uv(regions[name].pixels),true);
            GUI.color=old;
        }

        public void FillBar(Rect dest,string name,float fraction,Color? tint=null)
        {
            if (Event.current.type!=EventType.Repaint || fraction<=0) return;
            fraction=Mathf.Clamp01(fraction);
            var uv=Uv(regions[name].pixels);
            dest.width=Mathf.Round(dest.width*fraction);
            uv.width*=fraction;
            var old=GUI.color;
            if (tint.HasValue) GUI.color=tint.Value;
            GUI.DrawTextureWithTexCoords(dest,theme.atlas,uv,true);
            GUI.color=old;
        }

        static int[] Axis(int length,int source,int near,int far,bool tile)
        {
            var result=new int[length];
            float fit=Mathf.Min(1f,length/(float)Mathf.Max(1,near+far));
            int lead=Mathf.RoundToInt(near*fit),tail=Mathf.Min(length-lead,Mathf.RoundToInt(far*fit));
            int middle=length-lead-tail,pattern=source-near-far;
            for (int i=0;i<length;i++)
            {
                if (i<lead) result[i]=i*near/lead;
                else if (i>=length-tail) result[i]=source-far+(i-length+tail)*far/tail;
                else if (pattern<=0) result[i]=Mathf.Clamp(near,0,source-1);
                else result[i]=near+(tile?(i-lead)%pattern:(i-lead)*pattern/Mathf.Max(1,middle));
            }
            return result;
        }

        Texture2D Surface(string name,int width,int height)
        {
            var key=(name,width,height);
            if (surfaces.TryGetValue(key,out var ready)) return ready;
            var part=regions[name];
            var p=part.pixels;
            var xs=Axis(width,p.width,part.left,part.right,part.tile);
            var ys=Axis(height,p.height,part.bottom,part.top,part.tile);
            var result=new Color32[width*height];
            for (int y=0;y<height;y++)
            {
                int src=(p.y+ys[y])*theme.atlas.width+p.x;
                for(int x=0;x<width;x++) result[y*width+x]=pixels[src+xs[x]];
            }
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false)
                {name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            texture.SetPixels32(result);
            texture.Apply(false,true);
            surfaces.Add(key,texture);
            return texture;
        }

        public void Box(Rect dest,string name)
        {
            if(Event.current.type!=EventType.Repaint) return;
            GUI.DrawTexture(dest,Surface(name,Mathf.Max(1,Mathf.RoundToInt(dest.width)),
                Mathf.Max(1,Mathf.RoundToInt(dest.height))),ScaleMode.StretchToFill,true);
        }

        static int Index(char c)
        {
            if(c>='A' && c<='Z')return c-'A';
            if(c>='a' && c<='z')return 26+c-'a';
            if(c>='0' && c<='9')return 52+c-'0';
            switch(c)
            {
                case '.':return 110;case ',':return 111;case '!':return 112;case '?':return 113;
                case ':':return 114;case ';':return 115;case '\'':case '’':return 116;case '"':case '“':case '”':return 117;
                case '-':case '—':case '–':return 118;case '+':return 119;case '/':return 120;
                case '(':return 121;case ')':return 122;case '%':return 123;case '#':return 124;
                case '=':return 125;case '*':return 126;case '<':return 127;case '>':return 128;
                case '&':return 129;case '_':return 130;case '[':return 131;case ']':return 132;
                case '@':return 135;case '$':return 136;case '~':return 137;case '\\':return 138;case '|':return 139;
                case '•':case '·':return 147;case '…':return 148;case '×':return 49;
                case ' ':return -1;default:return 113;
            }
        }

        int Advance(char c)
        {
            int index=Index(c);
            return index<0?3:theme.glyphs[index].advance;
        }

        public float Width(string text,float size)
        {
            int width=0;
            foreach(char c in text) width+=Advance(c);
            return width*size;
        }

        void Wrap(string text,float width,float size,bool wrap)
        {
            lines.Clear();
            foreach(string paragraph in text.Split('\n'))
            {
                if(!wrap){lines.Add(paragraph);continue;}
                buffer.Clear();
                float current=0;
                foreach(string word in paragraph.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
                {
                    float w=Width(word,size);
                    if(buffer.Length>0 && current+3*size+w>width)
                    {lines.Add(buffer.ToString());buffer.Clear();current=0;}
                    if(buffer.Length>0){buffer.Append(' ');current+=3*size;}
                    buffer.Append(word);current+=w;
                }
                lines.Add(buffer.ToString());
            }
        }

        void Line(float x,float y,string value,float size,Color tint)
        {
            GUI.color=tint;
            foreach(char c in value)
            {
                int i=Index(c);
                if(i<0){x+=3*size;continue;}
                var glyph=theme.glyphs[i];
                GUI.DrawTextureWithTexCoords(new Rect(x,y,glyph.pixels.width*size,11*size),
                    theme.atlas,Uv(glyph.pixels),true);
                x+=glyph.advance*size;
            }
        }

        public void Text(Rect area,string value,float size,Color tint,TextAnchor anchor=TextAnchor.MiddleLeft,
                         bool wrap=false,bool shadow=false)
        {
            if(Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(value))return;
            Wrap(value,area.width,size,wrap);
            int column=(int)anchor%3,row=(int)anchor/3;
            float lineHeight=12*size,blockHeight=lines.Count*lineHeight-size;
            float y=area.y+(area.height-blockHeight)*row*.5f;
            var old=GUI.color;
            foreach(string line in lines)
            {
                float x=area.x+(area.width-Width(line,size))*column*.5f;
                if(shadow)Line(x+Mathf.Max(1,size*.55f),y+Mathf.Max(1,size*.55f),line,size,new Color(.10f,.06f,.09f,.92f));
                Line(x,y,line,size,tint);y+=lineHeight;
            }
            GUI.color=old;
        }

        public void CursorFor(bool playing)
        {
            var cursor=playing?crosshair:pointer;
            Vector2 hotspot=playing?new Vector2(cursor.width/2,cursor.height/2):new Vector2(5,1);
            Cursor.SetCursor(cursor,hotspot,CursorMode.Auto);
        }

        public void Dispose()
        {
            foreach(var texture in surfaces.Values) UnityEngine.Object.Destroy(texture);
            surfaces.Clear();
            Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);
            UnityEngine.Object.Destroy(pointer);
            UnityEngine.Object.Destroy(crosshair);
        }
    }
}
