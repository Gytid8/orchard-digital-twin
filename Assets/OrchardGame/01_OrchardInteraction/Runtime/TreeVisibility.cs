using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JinChengZhiNong.Orchard.Interaction
{
    // Render the static orchard once per viewpoint. Zero is an occluder, 1..N are selectable trees.
    internal sealed class TreeVisibility : IDisposable
    {
        readonly Material material;
        readonly Dictionary<Renderer, int> owners = new Dictionary<Renderer, int>();
        readonly Renderer[] orchard;
        Texture2D pixels;
        Matrix4x4 view;
        Rect rect;
        static readonly int Id = Shader.PropertyToID("_OrchardPickId");

        public TreeVisibility(Shader shader, Transform root, List<Transform> trees)
        {
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            orchard = root.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < trees.Count; ++i)
                foreach (var renderer in trees[i].GetComponentsInChildren<MeshRenderer>())
                    owners[renderer] = i + 1;
        }

        public bool Refresh(Camera camera, Transform root)
        {
            var matrix = camera.projectionMatrix * camera.worldToCameraMatrix * root.localToWorldMatrix;
            if (pixels && matrix == view && rect == camera.pixelRect) return false;
            view = matrix;
            rect = camera.pixelRect;
            int w = Mathf.Clamp(camera.pixelWidth, 1, 1920);
            int h = Mathf.Clamp(camera.pixelHeight, 1, 1200);
            if (!pixels || pixels.width != w || pixels.height != h)
            {
                Release();
                pixels = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
                    { hideFlags = HideFlags.HideAndDontSave };
            }

            var target = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            try
            {
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                using var commands = new CommandBuffer { name = "Orchard selection" };
                commands.SetRenderTarget(target);
                commands.ClearRenderTarget(true, true, Color.black);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                int last = -1;
                foreach (var renderer in orchard)
                {
                    if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                        (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0 ||
                        !GeometryUtility.TestPlanesAABB(planes, renderer.bounds)) continue;
                    owners.TryGetValue(renderer, out int owner);
                    if (last != owner)
                    {
                        commands.SetGlobalFloat(Id, owner / 255f);
                        last = owner;
                    }
                    if (!renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                    var mesh = filter.sharedMesh;
                    if (!mesh) continue;
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        commands.DrawRenderer(renderer, material, sub, 0);
                }
                commands.SetGlobalFloat(Id, 0);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
            return true;
        }

        public int Pick(Vector2 point)
        {
            if (!pixels || !rect.Contains(point)) return -1;
            int x = (int)((point.x - rect.x) * pixels.width / rect.width);
            int y = (int)((point.y - rect.y) * pixels.height / rect.height);
            return Mathf.RoundToInt(pixels.GetPixel(x, y).r * 255f) - 1;
        }

        // Screen-space bounds from visible pixels only, even when two crowns overlap.
        public Rect[] Regions(int count)
        {
            var result = new Rect[count];
            var data = pixels.GetRawTextureData<Color32>();
            for (int y = 0; y < pixels.height; y += 2)
            for (int x = 0; x < pixels.width; x += 2)
            {
                int i = data[y * pixels.width + x].r - 1;
                if (i < 0 || i >= count) continue;
                ref Rect b = ref result[i];
                if (b.width == 0) b = new Rect(x, y, 1, 1);
                b.xMin = Mathf.Min(x, b.xMin);
                b.xMax = Mathf.Max(x + 1, b.xMax);
                b.yMax = y + 1;
            }
            for (int i = 0; i < count; i++)
            {
                var b = result[i];
                var scale = new Vector2(rect.width / pixels.width, rect.height / pixels.height);
                result[i] = new Rect(rect.position + b.position * scale, b.size * scale);
            }
            return result;
        }

        void Release()
        {
            if (pixels) UnityEngine.Object.Destroy(pixels);
        }

        public void Dispose()
        {
            Release();
            UnityEngine.Object.Destroy(material);
        }
    }
}
