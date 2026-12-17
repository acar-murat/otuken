// GPU-culled dense grass. Adapted from ColinLeung-NiloCat/UnityURP-MobileDrawMeshInstancedIndirectExample
// (MIT License, Copyright (c) 2020 ColinLeung-NiloCat; see THIRD_PARTY.md): CPU cell culling, a compute
// pass that appends visible blades, then one DrawMeshInstancedIndirect call. Changes for Ötüken: a plain
// class driven by World instead of a scene MonoBehaviour, crater removal, and a clean fallback when the
// device has no compute shaders (the older tuft grass keeps drawing).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken
{
    public sealed class DenseGrass
    {
        const float CellSize = 10f;
        public float DrawDistance = 70f;

        readonly List<Vector3> all;
        readonly Material mat;
        readonly ComputeShader cull;
        readonly Mesh blade;
        ComputeBuffer posBuffer, visibleBuffer, argsBuffer;
        List<Vector3>[] cells;
        int[] cellOffsets;
        int cellsX, cellsZ;
        float minX, minZ, maxX, maxZ;
        bool dirty = true;
        float rebuildAt;
        readonly Plane[] planes = new Plane[6];
        readonly uint[] args = new uint[5];

        public static bool Supported =>
            SystemInfo.supportsComputeShaders && SystemInfo.supportsInstancing &&
            Resources.Load<ComputeShader>("DenseGrass/DenseGrassCulling") != null &&
            Shader.Find("Hidden/Otuken/DenseGrass") != null;

        public DenseGrass(List<Vector3> positions, Color tip, Color root)
        {
            all = positions;
            cull = Resources.Load<ComputeShader>("DenseGrass/DenseGrassCulling");
            mat = new Material(Shader.Find("Hidden/Otuken/DenseGrass"));
            mat.SetColor("_BaseColor", tip);
            mat.SetColor("_GroundColor", root);
            mat.SetFloat("_GrassWidth", 0.22f);
            mat.SetFloat("_GrassHeight", 0.11f);
            mat.SetFloat("_WindAIntensity", 0.35f);
            mat.SetFloat("_WindBIntensity", 0.08f);
            mat.SetFloat("_WindCIntensity", 0.04f);

            blade = new Mesh { name = "GrassBlade" };
            blade.SetVertices(new[] { new Vector3(-0.25f, 0f), new Vector3(0.25f, 0f), new Vector3(0f, 1f) });
            blade.SetTriangles(new[] { 2, 1, 0 }, 0);
        }

        /// <summary>Removes blades inside a crater; the GPU buffers are rebuilt at most twice a second.</summary>
        public void Clear(float x, float z, float radius)
        {
            float r2 = radius * radius * 1.2f;
            int before = all.Count;
            all.RemoveAll(p => (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r2);
            if (all.Count != before) dirty = true;
        }

        void Rebuild()
        {
            Release();
            dirty = false;
            rebuildAt = Time.time;
            if (all.Count == 0) return;

            minX = minZ = float.MaxValue; maxX = maxZ = float.MinValue;
            foreach (var p in all) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
            cellsX = Mathf.Max(1, Mathf.CeilToInt((maxX - minX) / CellSize));
            cellsZ = Mathf.Max(1, Mathf.CeilToInt((maxZ - minZ) / CellSize));
            cells = new List<Vector3>[cellsX * cellsZ];
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<Vector3>();
            foreach (var p in all)
            {
                int xi = Mathf.Min(cellsX - 1, Mathf.FloorToInt(Mathf.InverseLerp(minX, maxX, p.x) * cellsX));
                int zi = Mathf.Min(cellsZ - 1, Mathf.FloorToInt(Mathf.InverseLerp(minZ, maxZ, p.z) * cellsZ));
                cells[xi + zi * cellsX].Add(p);
            }
            var sorted = new Vector3[all.Count];
            cellOffsets = new int[cells.Length];
            int o = 0;
            for (int i = 0; i < cells.Length; i++) { cellOffsets[i] = o; cells[i].CopyTo(sorted, o); o += cells[i].Count; }

            posBuffer = new ComputeBuffer(sorted.Length, sizeof(float) * 3);
            posBuffer.SetData(sorted);
            visibleBuffer = new ComputeBuffer(sorted.Length, sizeof(uint), ComputeBufferType.Append);
            argsBuffer = new ComputeBuffer(1, args.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
            args[0] = blade.GetIndexCount(0); args[1] = (uint)sorted.Length; args[2] = blade.GetIndexStart(0); args[3] = blade.GetBaseVertex(0); args[4] = 0;
            argsBuffer.SetData(args);

            mat.SetBuffer("_AllInstancesTransformBuffer", posBuffer);
            mat.SetBuffer("_VisibleInstanceOnlyTransformIDBuffer", visibleBuffer);
            cull.SetBuffer(0, "_AllInstancesPosWSBuffer", posBuffer);
            cull.SetBuffer(0, "_VisibleInstancesOnlyPosWSIDBuffer", visibleBuffer);
        }

        public void Draw(Camera cam)
        {
            if (cam == null) return;
            if (dirty && (posBuffer == null || Time.time - rebuildAt > 0.5f)) Rebuild();
            if (posBuffer == null) return;

            float far = cam.farClipPlane;
            cam.farClipPlane = DrawDistance;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            cam.farClipPlane = far;

            visibleBuffer.SetCounterValue(0);
            cull.SetMatrix("_VPMatrix", cam.projectionMatrix * cam.worldToCameraMatrix);
            cull.SetFloat("_MaxDrawDistance", DrawDistance);
            float sx = (maxX - minX) / cellsX, sz = (maxZ - minZ) / cellsZ;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].Count == 0) continue;
                var center = new Vector3(minX + (i % cellsX + 0.5f) * sx, cam.transform.position.y, minZ + (i / cellsX + 0.5f) * sz);
                if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(center, new Vector3(sx, 60f, sz)))) continue;
                // Neighbouring visible cells are contiguous in memory: merge them into one dispatch.
                int len = cells[i].Count, start = cellOffsets[i];
                while (i + 1 < cells.Length && cells[i + 1].Count > 0 &&
                       GeometryUtility.TestPlanesAABB(planes, new Bounds(new Vector3(minX + ((i + 1) % cellsX + 0.5f) * sx, center.y, minZ + ((i + 1) / cellsX + 0.5f) * sz), new Vector3(sx, 60f, sz))))
                { i++; len += cells[i].Count; }
                cull.SetInt("_StartOffset", start);
                cull.SetInt("_JobLength", len);
                cull.Dispatch(0, Mathf.CeilToInt(len / 64f), 1, 1);
            }
            ComputeBuffer.CopyCount(visibleBuffer, argsBuffer, 4);
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(minX, -50f, minZ), new Vector3(maxX, 50f, maxZ));
            Graphics.DrawMeshInstancedIndirect(blade, 0, mat, bounds, argsBuffer, 0, null, ShadowCastingMode.Off, false);
        }

        void Release()
        {
            posBuffer?.Release(); posBuffer = null;
            visibleBuffer?.Release(); visibleBuffer = null;
            argsBuffer?.Release(); argsBuffer = null;
        }

        public void Dispose()
        {
            Release();
            if (mat != null) Object.Destroy(mat);
        }
    }
}
