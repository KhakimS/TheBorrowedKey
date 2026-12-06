
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BorrowedKey.Editor
{
    public static class CanvasSpriteExporter
    {
        private const string ThemePath =
            "Assets/Resources/Themes/DungeonFantasy.asset";

        private const string OutputPath =
            "Assets/CanvasUI/Sprites";

        [MenuItem("Dungeon/Canvas UI/Generate Sprites")]
        public static void GenerateSprites()
        {
            var theme = AssetDatabase
                .LoadAssetAtPath<DungeonUiTheme>(ThemePath);

            if (theme == null || theme.atlas == null)
            {
                Debug.LogError("Dungeon UI theme not found.");
                return;
            }

            Directory.CreateDirectory(OutputPath);

            int count = 0;

            foreach (var region in theme.regions)
            {
                var p = region.pixels;

                var sprite = Sprite.Create(
                    theme.atlas,
                    new Rect(p.x, p.y, p.width, p.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(
                        region.left,
                        region.bottom,
                        region.right,
                        region.top
                    )
                );

                sprite.name = region.name;

                string path =
                    $"{OutputPath}/{region.name}.asset";

                if (AssetDatabase.LoadAssetAtPath<Sprite>(path))
                {
                    Object.DestroyImmediate(sprite);
                    continue;
                }

                AssetDatabase.CreateAsset(sprite, path);
                count++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"Generated {count} UI sprites.");
        }
    }
}
