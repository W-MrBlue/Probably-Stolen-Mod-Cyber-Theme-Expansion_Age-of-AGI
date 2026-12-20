using HarmonyLib;
using UnityEngine;

namespace AgeOfAgi.Npcs.Stories
{
    internal static class MainlinePortrait
    {
        internal const string SpriteId = ModConstants.ModId + ".story_y_caped_portrait";
        internal const string KarinaSpriteId = ModConstants.ModId + ".story_karina_portrait";
        private static Sprite karina;
        private static Sprite portrait;
        private static Texture2D source;

        internal static Sprite Get(bool uncovered = false)
        {
            if (!Mainline.Ready) return null;
            var mod = ModLoader.Mods.Find(value => value.Manifest.ID == ModConstants.ModId && value.IsEnabled);
            if (mod == null || !mod.Textures.TryGetValue(uncovered ? "Y" : "Y_caped", out var texture)) return null;
            if (uncovered)
            {
                if (karina == null)
                {
                    texture.filterMode = FilterMode.Point;
                    var reference = SpriteDict.Instance?.GetSprite("special_5");
                    karina = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                        reference != null ? reference.pixelsPerUnit : 100f);
                }
                return karina;
            }
            if (portrait == null || source != texture)
            {
                Shutdown();
                source = texture;
                texture.filterMode = FilterMode.Point;
                var reference = SpriteDict.Instance?.GetSprite("special_5");
                portrait = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                    reference != null ? reference.pixelsPerUnit : 100f);
            }
            return portrait;
        }

        internal static void Shutdown()
        {
            if (portrait != null) Object.Destroy(portrait);
            if (karina != null) Object.Destroy(karina);
            karina = null;
            portrait = null;
            source = null;
        }
    }

    [HarmonyPatch(typeof(SpriteDict), nameof(SpriteDict.GetSprite))]
    internal static class MainlinePortraitPatch
    {
        [HarmonyPrefix] internal static bool Prefix(string key, ref Sprite __result)
        {
            if (key != MainlinePortrait.SpriteId && key != MainlinePortrait.KarinaSpriteId) return true;
            var sprite = MainlinePortrait.Get(key == MainlinePortrait.KarinaSpriteId);
            if (sprite == null) return true;
            __result = sprite;
            return false;
        }
    }
}
