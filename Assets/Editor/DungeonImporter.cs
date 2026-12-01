using System;
using UnityEditor;
using UnityEngine;

namespace BorrowedKey.Editor
{
    public sealed class DungeonImporter : AssetPostprocessor
    {
        public const string Prefix="Assets/Resources/Art/";
        public override uint GetVersion()=>2;
        void OnPreprocessTexture(){if(assetPath.StartsWith(Prefix,StringComparison.Ordinal)) Configure((TextureImporter)assetImporter);}
        public static bool Configure(TextureImporter t)
        {
            string path=t.assetPath;
            bool texture=path.Contains("/Actors/")||path.EndsWith("/title.jpg",StringComparison.Ordinal);
            var type=texture?TextureImporterType.Default:TextureImporterType.Sprite;
            bool change=t.textureType!=type||t.mipmapEnabled||t.filterMode!=FilterMode.Point||
                t.textureCompression!=TextureImporterCompression.Uncompressed||t.npotScale!=TextureImporterNPOTScale.None||
                t.wrapMode!=TextureWrapMode.Clamp||(!texture && (t.spriteImportMode!=SpriteImportMode.Single||Mathf.Abs(t.spritePixelsPerUnit-64)>.01f));
            if(!change)return false;
            t.textureType=type;t.mipmapEnabled=false;t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;
            t.textureCompression=TextureImporterCompression.Uncompressed;t.npotScale=TextureImporterNPOTScale.None;t.maxTextureSize=2048;
            t.alphaIsTransparency=true;
            if(!texture){t.spriteImportMode=SpriteImportMode.Single;t.spritePixelsPerUnit=64;var settings=new TextureImporterSettings();
                t.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;settings.spriteGenerateFallbackPhysicsShape=false;t.SetTextureSettings(settings);}
            return true;
        }
    }
}
