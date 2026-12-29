using System;
using System.Collections.Generic;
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
        const float BasePixels = 12.6f, SmallestFit = .7f;
        readonly GUIStyle textStyle = new GUIStyle();
        readonly GUIContent content = new GUIContent();
        readonly Dictionary<string,DungeonUiTheme.Region> regions = new Dictionary<string,DungeonUiTheme.Region>();
        readonly Dictionary<(string,int,int),Texture2D> surfaces = new Dictionary<(string,int,int),Texture2D>();
        readonly Color32[] pixels;

        public FantasyGui(DungeonUiTheme theme, Font font)
        {
            // The same .ttf font as the Canvas. Size 1 is 12.6 pixels at 640 x 360.
            textStyle.font = font;
            textStyle.normal.textColor = Color.white;
            textStyle.clipping = TextClipping.Overflow;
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

        // OnGUI draws at 640 x 360 and scales up. Text is drawn at the real screen size so it stays sharp.
        static float ScreenScale => Mathf.Max(.01f, GUI.matrix.m00);

        static int FontPixels(float size, float scale) => Mathf.Max(1, Mathf.RoundToInt(size * BasePixels * scale));

        public float Width(string text, float size)
        {
            float scale = ScreenScale;
            textStyle.wordWrap = false;
            textStyle.fontSize = FontPixels(size, scale);
            content.text = text;
            return textStyle.CalcSize(content).x / scale;
        }

        bool Fits(Rect area, bool wrap)
        {
            if (!wrap) return textStyle.CalcSize(content).x <= area.width + 1;
            return textStyle.CalcHeight(content, area.width) <= area.height + 1;
        }

        public void Text(Rect area,string value,float size,Color tint,TextAnchor anchor=TextAnchor.MiddleLeft,
                         bool wrap=false,bool shadow=false)
        {
            if(Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(value))return;
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            float scale = ScreenScale;
            var screen = new Rect(oldMatrix.m03 + area.x * scale, oldMatrix.m13 + area.y * scale,
                area.width * scale, area.height * scale);

            content.text = value;
            textStyle.alignment = anchor;
            textStyle.wordWrap = wrap;
            int pixelsHigh = FontPixels(size, scale);
            int smallest = Mathf.Max(1, Mathf.FloorToInt(pixelsHigh * SmallestFit));
            textStyle.fontSize = pixelsHigh;
            // Shrink long text a little instead of letting it leave its box.
            while (pixelsHigh > smallest && !Fits(screen, wrap)) textStyle.fontSize = --pixelsHigh;

            GUI.matrix = Matrix4x4.identity;
            if (shadow)
            {
                float offset = Mathf.Max(1, size * .55f) * scale;
                GUI.color = new Color(.10f, .06f, .09f, .92f);
                textStyle.Draw(new Rect(screen.x + offset, screen.y + offset, screen.width, screen.height), content, false, false, false, false);
            }
            GUI.color = tint;
            textStyle.Draw(screen, content, false, false, false, false);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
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
