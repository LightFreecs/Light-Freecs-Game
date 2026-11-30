using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LightMMORPG.Characters
{
    /// <summary>
    /// Outfits modelled in Blender on the base body (overhaul T7, <c>tools/outfit_blender.py</c>), baked to
    /// <c>Resources/Outfits/&lt;Model&gt;.bytes</c> ("LOF1"). An outfit is a few pieces (a top, a bottom, shoes), each with its
    /// material parts skinned like the body (the same 42 bones, plus the outfit's own cloth bones that <see cref="ClothSway"/>
    /// swings), and the body triangles it covers (not drawn under it). Positions are the base body's (game coordinates, before
    /// the recipe's height), so the body sliders and the height reshape the clothes with the body.
    /// </summary>
    public static class OutfitModels
    {
        public const string ResourceFolder = "Outfits/";

        public enum PieceSlot : byte { Top = 0, Bottom = 1, Feet = 2 }

        /// <summary>A spring bone of the outfit (a sash tail, the loose cloth of a pant leg).</summary>
        public sealed class ClothBone
        {
            public string Name;
            /// <summary>0-41: a <see cref="CharacterBone"/>; 42 + j: the outfit's cloth bone j (always an earlier one).</summary>
            public int Parent;
            public Vector3 Head, Tip;
            /// <summary>Springs back to the animated pose at this rate (1/s); velocity damping (1/s); gravity (m/s²); max angle off the pose (°).</summary>
            public float Stiffness, Damping, Gravity, MaxAngle;
        }

        public sealed class Part
        {
            /// <summary>Material slot key (one ToonLit material per key and colour).</summary>
            public string Key;
            /// <summary>sRGB colour, as the recipe's slot colours.</summary>
            public Color Color;
            /// <summary>0 = cloth, 1 = dark cloth (black sash, shoes).</summary>
            public byte Kind;
            /// <summary>The mesh: <see cref="BaseBody.Part.BoneIndex"/> holds the body bone each weight deforms with (cloth bones
            /// mapped to their body bone) for the sliders, <see cref="BaseBody.Part.SkinBones"/> the real ones.</summary>
            public BaseBody.Part Mesh;
        }

        public sealed class Piece
        {
            public string Name;
            public PieceSlot Slot;
            /// <summary>The trunks and waistband come off under it.</summary>
            public bool CoversHips;
            /// <summary>Indices into the body part's triangles (triangle t = Triangles[3t..3t+2]) hidden under this piece.</summary>
            public int[] HiddenBodyTriangles;
            public Part[] Parts;
        }

        public sealed class Model
        {
            public string Name;
            public ClothBone[] ClothBones;
            public Piece[] Pieces;
            public bool CoversHips;
        }

        private static readonly Dictionary<string, Model> Loaded = new(StringComparer.Ordinal);
        private static readonly HashSet<string> Missing = new(StringComparer.Ordinal);

        /// <summary>Loads an outfit (main thread: Resources). "" / null = no outfit. A missing or broken file is logged once and skipped.</summary>
        public static void EnsureLoaded(string model)
        {
            if (string.IsNullOrEmpty(model)) return;
            lock (Loaded)
                if (Loaded.ContainsKey(model) || Missing.Contains(model)) return;
            Model m = null;
            try
            {
                var asset = Resources.Load<TextAsset>(ResourceFolder + model);
                if (asset != null) m = Parse(model, asset.bytes);
                else Debug.LogWarning("[Outfits] No Resources/" + ResourceFolder + model + ".bytes; the fighter wears the trunks.");
            }
            catch (Exception e) { Debug.LogWarning("[Outfits] " + model + " is unreadable (" + e.Message + "); the fighter wears the trunks."); }
            lock (Loaded)
            {
                if (m != null) Loaded[model] = m;
                else Missing.Add(model);
            }
        }

        /// <summary>The loaded outfit, or null (none, not loaded or missing). Thread safe once <see cref="EnsureLoaded"/> ran.</summary>
        public static Model Get(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            lock (Loaded) return Loaded.TryGetValue(model, out var m) ? m : null;
        }

        public static Model Parse(string name, byte[] bytes)
        {
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (new string(r.ReadChars(4)) != "LOF1") throw new InvalidDataException("Not an outfit (LOF1).");
            int version = r.ReadInt32();
            if (version != 1) throw new InvalidDataException("Outfit version " + version + " (expected 1).");
            int nb = r.ReadInt32();
            var bones = new ClothBone[nb];
            for (int i = 0; i < nb; i++)
            {
                var b = new ClothBone { Name = ReadString(r), Parent = r.ReadInt32(), Head = ReadV3(r), Tip = ReadV3(r) };
                b.Stiffness = r.ReadSingle(); b.Damping = r.ReadSingle(); b.Gravity = r.ReadSingle(); b.MaxAngle = r.ReadSingle();
                if (b.Parent < 0 || b.Parent >= CharacterBones.Count + i) throw new InvalidDataException("Cloth bone " + b.Name + " has a bad parent.");
                bones[i] = b;
            }
            // each cloth bone's body bone (what the body sliders move it with)
            var bodyBone = new byte[CharacterBones.Count + nb];
            for (int i = 0; i < CharacterBones.Count; i++) bodyBone[i] = (byte)i;
            for (int i = 0; i < nb; i++) bodyBone[CharacterBones.Count + i] = bodyBone[bones[i].Parent];
            int np = r.ReadInt32();
            var pieces = new Piece[np];
            bool hips = false;
            for (int p = 0; p < np; p++)
            {
                var piece = new Piece { Name = ReadString(r), Slot = (PieceSlot)r.ReadByte() };
                piece.CoversHips = (r.ReadByte() & 1) != 0;
                hips |= piece.CoversHips;
                int nh = r.ReadInt32();
                piece.HiddenBodyTriangles = new int[nh];
                for (int i = 0; i < nh; i++) piece.HiddenBodyTriangles[i] = r.ReadInt32();
                int parts = r.ReadInt32();
                piece.Parts = new Part[parts];
                for (int k = 0; k < parts; k++)
                {
                    var part = new Part { Key = ReadString(r) };
                    var c = ReadV3(r);
                    part.Color = new Color(c.x, c.y, c.z, 1f);
                    part.Kind = r.ReadByte();
                    int nv = r.ReadInt32(), nt = r.ReadInt32();
                    var m = new BaseBody.Part
                    {
                        Positions = new Vector3[nv], BoneIndex = new byte[nv * 4], SkinBones = new byte[nv * 4], Weights = new float[nv * 4],
                        Triangles = new int[nt * 3], Anchors = new int[nv],
                    };
                    for (int i = 0; i < nv; i++) m.Positions[i] = ReadV3(r);
                    r.Read(m.SkinBones, 0, m.SkinBones.Length);
                    for (int i = 0; i < m.SkinBones.Length; i++)
                    {
                        int b = m.SkinBones[i];
                        if (b >= bodyBone.Length) throw new InvalidDataException("Outfit vertex weight on bone " + b + ".");
                        m.BoneIndex[i] = bodyBone[b];
                    }
                    for (int i = 0; i < m.Weights.Length; i++) m.Weights[i] = r.ReadSingle();
                    for (int i = 0; i < m.Triangles.Length; i++)
                    {
                        int t = r.ReadInt32();
                        if ((uint)t >= (uint)nv) throw new InvalidDataException("Outfit triangle index out of range.");
                        m.Triangles[i] = t;
                    }
                    for (int i = 0; i < nv; i++) m.Anchors[i] = r.ReadInt32();
                    part.Mesh = m;
                    piece.Parts[k] = part;
                }
                pieces[p] = piece;
            }
            return new Model { Name = name, ClothBones = bones, Pieces = pieces, CoversHips = hips };
        }

        private static string ReadString(BinaryReader r)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > 256) throw new InvalidDataException("Bad string in outfit.");
            return Encoding.UTF8.GetString(r.ReadBytes(n));
        }

        private static Vector3 ReadV3(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
