using System;
using UnityEngine;

namespace OutpostZero
{
    public sealed partial class OutpostGame
    {
        [Serializable] sealed class HeroArtFraming { public HeroArtFrame[] frames; }
        [Serializable] sealed class HeroArtFrame { public Rect portrait, splash; public string illustration; }
        Texture2D heroAtlas;
        HeroArtFrame[] heroFraming;
        Texture2D[] heroIllustrations;

        void LoadHeroArt()
        {
            heroAtlas = Resources.Load<Texture2D>("HeroArt/roster");
            var framing = Resources.Load<TextAsset>("HeroArt/framing");
            if (framing == null) return;
            heroFraming = JsonUtility.FromJson<HeroArtFraming>(framing.text).frames;
            heroIllustrations = new Texture2D[heroFraming.Length];
            for (int i = 0; i < heroFraming.Length; i++)
                heroIllustrations[i] = string.IsNullOrEmpty(heroFraming[i].illustration)
                    ? heroAtlas : Resources.Load<Texture2D>("HeroArt/" + heroFraming[i].illustration);
        }

        static Rect ImageUv(Rect crop) => new(crop.x, 1 - crop.yMax, crop.width, crop.height);

        bool DrawHeroPortrait(int index, Rect dest)
        {
            if (!HasHeroIllustration(index)) return false;
            var texture = heroIllustrations[index];
            var crop = heroFraming[index].portrait;
            float ratio = crop.width * texture.width / (crop.height * texture.height);
            float wanted = dest.width / dest.height;
            Vector2 center = crop.center;
            if (ratio > wanted) crop.width *= wanted / ratio;
            else crop.height *= ratio / wanted;
            crop.center = center;
            GUI.DrawTextureWithTexCoords(dest, texture, ImageUv(crop), true);
            return true;
        }

        bool HasHeroIllustration(int index) =>
            heroIllustrations != null && index >= 0 && index < heroIllustrations.Length && heroIllustrations[index] != null;

        void DrawRedesignedCutin(int index, float alpha)
        {
            bool redesigned = HasHeroIllustration(index);
            Texture2D texture = redesigned ? heroIllustrations[index] : null;
            if (!redesigned && !art.TryGetValue("cutin" + index, out texture)) return;
            Rect crop = redesigned ? heroFraming[index].splash : new Rect(0, 0, 1, 1);
            var previous = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha);
            float height = Mathf.Min(Screen.height * .95f, 940 * Zoom);
            float width = height * crop.width * texture.width / (crop.height * texture.height);
            GUI.DrawTextureWithTexCoords(new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height),
                texture, ImageUv(crop), true);
            GUI.color = previous;
        }
    }
}
