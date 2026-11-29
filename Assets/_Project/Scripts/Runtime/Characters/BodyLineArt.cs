using System;
using System.IO;
using UnityEngine;

namespace LightMMORPG.Characters
{
    /// <summary>
    /// The fighter's anatomy line art (collarbones, pecs, abs, knees, spine...): strokes drawn in Blender on the base mesh
    /// (<c>tools/body_lines_blender.py</c>, strokes in <c>ArtSource/Player/body_lines.json</c>), baked to
    /// <c>Resources/Bodies/BodyLines.bytes</c>: "LBL1", the map's rect (1/width, 1/height, side z offset, SDF range, all
    /// in base-mesh metres), then a PNG whose R / G / B are signed distances to the strokes seen from the front, the back
    /// and the side (x mirrored: the body is symmetric). <c>LightMMORPG/ToonLit</c> draws them through mesh uv4
    /// (<see cref="ProceduralCharacterBuilder.GeneratedCharacter.LineCoords"/>).
    /// </summary>
    public static class BodyLineArt
    {
        public const string ResourcePath = "Bodies/BodyLines";

        private static Texture2D _map;
        private static Vector4 _rect;
        private static bool _tried;

        /// <summary>The baked line map and its rect (main thread: Resources). False if it has not been baked.</summary>
        public static bool TryGet(out Texture2D map, out Vector4 rect)
        {
            if (!_tried)
            {
                _tried = true;
                var asset = Resources.Load<TextAsset>(ResourcePath);
                if (asset != null)
                {
                    try { _map = Parse(asset.bytes, out _rect); }
                    catch (Exception e) { Debug.LogWarning("Body line art not loaded: " + e.Message); }
                }
            }
            map = _map;
            rect = _rect;
            return _map != null;
        }

        private static Texture2D Parse(byte[] bytes, out Vector4 rect)
        {
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (new string(r.ReadChars(4)) != "LBL1") throw new InvalidDataException("not a baked line map (LBL1)");
            rect = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            int header = (int)r.BaseStream.Position;
            var png = new byte[bytes.Length - header];
            Array.Copy(bytes, header, png, 0, png.Length);
            // linear (the channels are distances, not colours), no mips (an SDF stays sharp; the shader fades thin lines)
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = "BodyLines" };
            if (!t.LoadImage(png, true)) throw new InvalidDataException("bad PNG");
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }
    }
}
