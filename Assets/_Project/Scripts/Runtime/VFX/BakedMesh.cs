using System.Collections.Generic;
using UnityEngine;

namespace LightMMORPG.VFX
{
    /// <summary>
    /// A model baked in Blender to Resources/&lt;folder&gt;/&lt;name&gt;.bytes ('LMW1': tools/weapon_blender.py for weapons, tools/prop_blender.py
    /// for item props): one mesh with a colour per submesh, drawn with the fighter's toon material tinted.
    /// </summary>
    public sealed class BakedMesh
    {
        public Mesh Mesh;
        public Color[] Colors;

        private static readonly Dictionary<string, BakedMesh> Cache = new();

        /// <summary>
        /// Reads the file: "LMW1", vertex count, submesh count, then per vertex position + normal (6 floats, metres for the default
        /// hero), then per submesh its colour (3 floats), index count and indices. Null (and one warning) when it's missing or broken.
        /// </summary>
        public static BakedMesh Load(string folder, string name)
        {
            string key = folder + "/" + name;
            if (Cache.TryGetValue(key, out var cached) && (cached == null || cached.Mesh != null)) return cached;
            BakedMesh result = null;
            var asset = Resources.Load<TextAsset>(key);
            if (asset != null)
            {
                try
                {
                    using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes));
                    if (new string(r.ReadChars(4)) != "LMW1") throw new System.IO.InvalidDataException("not a baked mesh");
                    int nv = r.ReadInt32(), ns = r.ReadInt32();
                    if (nv <= 0 || nv > 65535 || ns <= 0 || ns > 8) throw new System.IO.InvalidDataException("bad counts");
                    var pos = new Vector3[nv];
                    var nrm = new Vector3[nv];
                    for (int i = 0; i < nv; i++)
                    {
                        pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    }
                    var mesh = new Mesh { name = folder + "_" + name };
                    mesh.vertices = pos;
                    mesh.normals = nrm;
                    mesh.subMeshCount = ns;
                    var cols = new Color[ns];
                    for (int sm = 0; sm < ns; sm++)
                    {
                        cols[sm] = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        int ni = r.ReadInt32();
                        if (ni < 0 || ni % 3 != 0 || ni > 300000) throw new System.IO.InvalidDataException("bad index count");
                        var idx = new int[ni];
                        for (int i = 0; i < ni; i++)
                        {
                            idx[i] = r.ReadInt32();
                            if ((uint)idx[i] >= (uint)nv) throw new System.IO.InvalidDataException("index out of range");
                        }
                        mesh.SetTriangles(idx, sm);
                    }
                    mesh.RecalculateBounds();
                    result = new BakedMesh { Mesh = mesh, Colors = cols };
                }
                catch (System.Exception e) { Debug.LogWarning("[BakedMesh] " + key + ": " + e.Message); }
            }
            else Debug.LogWarning("[BakedMesh] No model Resources/" + key + ".bytes");
            Cache[key] = result;
            return result;
        }

        /// <summary>A child object drawing this mesh, its submeshes in the given toon material tinted by their colours.</summary>
        public GameObject Spawn(Transform parent, float scale, Material toon, string name = "Model")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mats = new Material[Colors.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i] = new Material(toon);
                if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", Colors[i]);
                if (mats[i].HasProperty("_Color")) mats[i].SetColor("_Color", Colors[i]);
            }
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
