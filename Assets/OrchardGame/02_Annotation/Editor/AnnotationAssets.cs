using System;
using System.IO;
using JinChengZhiNong.Orchard.Shared;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JinChengZhiNong.Orchard.Annotation.Editor
{
    public static class AnnotationAssets
    {
        internal const string Root = "Assets/OrchardGame/02_Annotation/";
        internal const string Prefab = Root + "Prefabs/AnnotationStage.prefab";
        internal const string Images = Root + "Images/";
        internal const string Docs = "Docs/果园第一关/02_二维标注/";

        [Serializable] class Catalog { public Round[] rounds = Array.Empty<Round>(); }

        internal static Round[] Read()
        {
            return JsonUtility.FromJson<Catalog>(File.ReadAllText(Root + "Data/catalog.json")).rounds;
        }

        [MenuItem("金橙智农/02 标注/重建预制体与透明裁片")]
        public static void Build()
        {
            Directory.CreateDirectory(Images + "Cutouts");
            foreach (var round in Read()) Extract(round);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var file in Directory.GetFiles(Images, "*.png", SearchOption.AllDirectories))
            {
                var path = file.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.textureType = TextureImporterType.Sprite;
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.mipmapEnabled = false;
                settings.alphaIsTransparency = path.Contains("/Cutouts/");
                settings.npotScale = TextureImporterNPOTScale.None;
                settings.wrapMode = TextureWrapMode.Clamp;
                importer.SetTextureSettings(settings);
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            var root = new GameObject("AnnotationStage", typeof(AnnotationStage));
            try
            {
                if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab))
                    throw new IOException(Prefab);
            }
            finally { Object.DestroyImmediate(root); }
            Debug.Log("02 已生成预制体、图库 Sprite 与透明裁片。");
        }

        static void Extract(Round round)
        {
            var photo = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var pass = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!photo.LoadImage(File.ReadAllBytes(Images + round.imageId + ".png")) ||
                    !pass.LoadImage(File.ReadAllBytes(Docs + "制作/passes/" + round.imageId + "_id_0001.png")) ||
                    photo.width != pass.width || photo.height != pass.height)
                    throw new InvalidDataException(round.imageId);
                Color32[] rgb = photo.GetPixels32(), ids = pass.GetPixels32();
                for (int i = 0; i < round.fruits.Length; i++)
                {
                    var f = round.fruits[i];
                    int left = Mathf.RoundToInt(photo.width * f.x);
                    int top = photo.height - Mathf.RoundToInt(photo.height * f.y);
                    int w = Mathf.RoundToInt(photo.width * f.w), h = Mathf.RoundToInt(photo.height * f.h);
                    var pixels = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int index = (top - h + y) * photo.width + left + x;
                        if (Mathf.RoundToInt(ids[index].r * 16f / 255f) == i + 1)
                            pixels[y * w + x] = rgb[index];
                    }
                    if (pixels[(h/2) * w + w/2].a == 0)
                        throw new InvalidDataException("果心与 ID 通道不符 " + f.fruitId);
                    var crop = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                    try
                    {
                        crop.SetPixels32(pixels);
                        crop.Apply();
                        File.WriteAllBytes(Images + "Cutouts/" + f.fruitId + ".png", crop.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(crop); }
                }
            }
            finally
            {
                Object.DestroyImmediate(photo);
                Object.DestroyImmediate(pass);
            }
        }
    }
}
