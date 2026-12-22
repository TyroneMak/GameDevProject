using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class MeshOptimizer
{
    const string OutDir = "Assets/Performance/Optimised Meshes";

    struct Job
    {
        public string source, output;
        public int maxTris;
        public Job(string source, string output, int maxTris) { this.source = source; this.output = output; this.maxTris = maxTris; }
    }

    static readonly Job[] Jobs =
    {
        // Seen up close at the start: keep more detail.
        new Job("Assets/SpaceShip_other/Meshy_AI_Spaceship_with_lab_ha_1016224402_image-to-3d-texture.obj", "SpaceShip_2 (optimised).asset", 220000),
        // Small decoration, nine copies.
        new Job("Assets/lowres crystal/Meshy_AI_alien_rock_model_1018171215_image-to-3d-texture.obj", "Crystal (optimised).asset", 30000),
    };

    [MenuItem("Tools/Performance/Build Optimised Meshes and Use Them")]
    public static void BuildAndUse()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        if (!AssetDatabase.IsValidFolder("Assets/Performance")) AssetDatabase.CreateFolder("Assets", "Performance");
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Performance", "Optimised Meshes");

        foreach (var job in Jobs)
        {
            var src = SourceMesh(job.source);
            if (src == null) { Debug.LogWarning($"[MeshOptimizer] No mesh in {job.source}"); continue; }
            string path = $"{OutDir}/{job.output}";
            var optimised = Build(src, job.maxTris, path);
            int swapped = Swap(src, optimised);
            Debug.Log($"[MeshOptimizer] {src.name} from {job.source}: {Tris(src)} -> {Tris(optimised)} triangles, " +
                      $"{src.vertexCount} -> {optimised.vertexCount} vertices, {swapped} renderers now use {path}");
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Performance/Use Original Meshes")]
    public static void UseOriginals()
    {
        foreach (var job in Jobs)
        {
            var src = SourceMesh(job.source);
            var opt = AssetDatabase.LoadAssetAtPath<Mesh>($"{OutDir}/{job.output}");
            if (src != null && opt != null) Swap(opt, src);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static Mesh SourceMesh(string path)
    {
        Mesh best = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Mesh m && (best == null || m.vertexCount > best.vertexCount)) best = m;
        return best;
    }

    static long Tris(Mesh m)
    {
        long t = 0;
        for (int i = 0; i < m.subMeshCount; i++) t += (long)m.GetIndexCount(i) / 3;
        return t;
    }

    static int Swap(Mesh from, Mesh to)
    {
        int n = 0;
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf.sharedMesh != from) continue;
            Undo.RecordObject(mf, "Swap mesh");
            mf.sharedMesh = to;
            n++;
        }
        foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mc.sharedMesh != from) continue;
            Undo.RecordObject(mc, "Swap collider mesh");
            mc.sharedMesh = to;
        }
        return n;
    }

    public static Mesh Build(Mesh src, int maxTris, string path)
    {
        var copy = Object.Instantiate(src);
        MeshLodUtility.GenerateMeshLods(copy, 8);

        var outMesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var uvs = new List<Vector2>();
        var submeshIndices = new List<List<int>>();

        using (var data = Mesh.AcquireReadOnlyMeshData(copy))
        {
            var md = data[0];
            int vc = md.vertexCount;
            var pos = new NativeArray<Vector3>(vc, Allocator.Temp);
            md.GetVertices(pos);
            bool hasN = md.HasVertexAttribute(VertexAttribute.Normal);
            bool hasT = md.HasVertexAttribute(VertexAttribute.Tangent);
            bool hasUV = md.HasVertexAttribute(VertexAttribute.TexCoord0);
            var nrm = new NativeArray<Vector3>(hasN ? vc : 0, Allocator.Temp);
            var tan = new NativeArray<Vector4>(hasT ? vc : 0, Allocator.Temp);
            var uv = new NativeArray<Vector2>(hasUV ? vc : 0, Allocator.Temp);
            if (hasN) md.GetNormals(nrm);
            if (hasT) md.GetTangents(tan);
            if (hasUV) md.GetUVs(0, uv);

            var remap = new int[vc];
            for (int i = 0; i < vc; i++) remap[i] = -1;

            for (int s = 0; s < copy.subMeshCount; s++)
            {
                // Pick the level: the first one at or under the budget (or the last level).
                int level = copy.lodCount - 1;
                for (int l = 0; l < copy.lodCount; l++)
                    if (copy.GetLod(s, l).indexCount / 3 <= maxTris) { level = l; break; }
                var range = copy.GetLod(s, level);

                var list = new List<int>((int)range.indexCount);
                bool wide = md.indexFormat == IndexFormat.UInt32;
                NativeArray<int> idx32 = wide ? md.GetIndexData<int>() : default;
                NativeArray<ushort> idx16 = wide ? default : md.GetIndexData<ushort>();
                for (int i = 0; i < range.indexCount; i++)
                {
                    int old = wide ? idx32[(int)range.indexStart + i] : idx16[(int)range.indexStart + i];
                    if (remap[old] < 0)
                    {
                        remap[old] = positions.Count;
                        positions.Add(pos[old]);
                        if (hasN) normals.Add(nrm[old]);
                        if (hasT) tangents.Add(tan[old]);
                        if (hasUV) uvs.Add(uv[old]);
                    }
                    list.Add(remap[old]);
                }
                submeshIndices.Add(list);
            }
            pos.Dispose(); nrm.Dispose(); tan.Dispose(); uv.Dispose();
        }
        Object.DestroyImmediate(copy);

        outMesh.indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        outMesh.SetVertices(positions);
        if (normals.Count == positions.Count) outMesh.SetNormals(normals);
        if (tangents.Count == positions.Count) outMesh.SetTangents(tangents);
        if (uvs.Count == positions.Count) outMesh.SetUVs(0, uvs);
        outMesh.subMeshCount = submeshIndices.Count;
        for (int s = 0; s < submeshIndices.Count; s++) outMesh.SetTriangles(submeshIndices[s], s);
        outMesh.RecalculateBounds();
        outMesh.UploadMeshData(false);

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(outMesh, existing);
            Object.DestroyImmediate(outMesh);
            outMesh = existing;
            EditorUtility.SetDirty(existing);
        }
        else AssetDatabase.CreateAsset(outMesh, path);
        AssetDatabase.SetLabels(outMesh, new[] { "AIGenerated" });
        AssetDatabase.SaveAssets();
        return outMesh;
    }
}
