using System.Collections.Generic;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// The few materials Ironclad makes at runtime, all on the Frontier shader (Resources/Shaders, so builds keep it):
    /// one for the game's own vertex-coloured shapes, one for the free kit models, and tinted or hue-turned copies of
    /// that for liveries, wear and the regions' colours.
    /// </summary>
    public static class Paints
    {
        const string ShaderPath = "Shaders/Frontier", ShaderName = "Ironclad/Frontier";

        static Material _primer, _lacquer;
        static readonly Dictionary<(Color, float), Material> Tinted = new Dictionary<(Color, float), Material>();

        /// <summary>For shapes built by <see cref="Lathe"/>: vertex colours, with a finish per vertex.</summary>
        public static Material Primer
        {
            get
            {
                if (_primer == null)
                {
                    var shader = Resources.Load<Shader>(ShaderPath) ?? Shader.Find(ShaderName);
                    _primer = new Material(shader) { name = "Frontier world", enableInstancing = true };
                }
                return _primer;
            }
        }

        /// <summary>For the free kit meshes, which carry no finish channel: always matte.</summary>
        public static Material Lacquer
        {
            get
            {
                if (_lacquer == null)
                {
                    _lacquer = new Material(Primer) { name = "Frontier kit" };
                    _lacquer.SetFloat("_Unfinished", 1);
                }
                return _lacquer;
            }
        }

        /// <summary>The kit material with its colours multiplied by <paramref name="tint"/> and turned round the colour wheel
        /// by <paramref name="hue"/> (in turns). One material per combination, so they still batch.</summary>
        public static Material Dye(Color tint, float hue = 0)
        {
            var key = (tint, hue);
            if (Tinted.TryGetValue(key, out var m)) return m;
            m = new Material(Lacquer) { name = "Frontier kit " + ColorUtility.ToHtmlStringRGB(tint) + " " + hue.ToString("0.###") };
            m.SetColor("_Wash", tint);
            m.SetFloat("_HueShift", hue);
            Tinted[key] = m;
            return m;
        }

        /// <summary>A colour from 0xRRGGBB.</summary>
        public static Color Hex(uint rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }
}
