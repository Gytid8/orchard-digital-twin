using System;
using System.Linq;
using JinChengZhiNong.Orchard.Shared;
using JinChengZhiNong.Orchard.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace JinChengZhiNong.Orchard.Flow.Editor
{
    public static class OrchardLevelBuilder
    {
        const string Game = "Assets/OrchardGame/";
        const string UIPath = Game + "05_UI/";
        public const string ScenePath = Game+"06_GameManager/Scenes/OrchardLevel01.unity";
        const string InterfacePath = UIPath+"Prefabs/OrchardUI.prefab";
        [Serializable] class Catalogue { public Round[] rounds = Array.Empty<Round>(); }

        static T Load<T>(string path) where T : Object
        {
            var item = AssetDatabase.LoadAssetAtPath<T>(path);
            return item ? item : throw new InvalidOperationException("Missing asset: "+path);
        }

        static Sprite Import(string name)
        {
            var path = UIPath+"Art/"+name;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.spriteBorder = name=="Round.png" ? Vector4.one*63 : Vector4.zero;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return Load<Sprite>(path);
        }

        static Round[] Data()
        {
            const string annotation = Game+"02_Annotation/";
            var data = JsonUtility.FromJson<Catalogue>(Load<TextAsset>(annotation+"Data/catalog.json").text);
            var rounds = data.rounds.Where(r=>r.treeId=="T01").Take(2).ToArray();
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var r in rounds)
            {
                r.photo = Load<Sprite>(annotation+"Images/"+r.imageId+".png");
                foreach (var f in r.fruits)
                {
                    if (f.treeId!=r.treeId || f.imageId!=r.imageId || !ids.Add(f.fruitId) ||
                        (uint)f.grade>4 || f.w<=0 || f.h<=0 || f.x<0 || f.y<0 || f.x+f.w>1.00001f || f.y+f.h>1.00001f)
                        throw new InvalidOperationException("Invalid catalogue record: "+f.fruitId);
                    f.cutout = Load<Sprite>(annotation+"Images/Cutouts/"+f.fruitId+".png");
                }
            }
            if (rounds.Length==0 || rounds.Any(r=>r.fruits.Length==0)) throw new InvalidOperationException("No T01 images.");
            return rounds;
        }

        [MenuItem("金橙智农/第一关/打开任务卡关卡")]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("金橙智农/第一关/重新生成任务卡关卡")]
        static void Rebuild()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() &&
                EditorUtility.DisplayDialog("重新生成","重新生成 OrchardUI.prefab 和 OrchardLevel01.unity？","重新生成","取消")) Build();
        }

        public static void Build()
        {
            var rounds = Data();
            var scene = EditorSceneManager.OpenScene("Assets/ZiguiOrchard/Entrance.unity");
            var root = GameObject.Find("ZiguiOrchard");
            root.name = "LevelOrchard";
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            var canvas = new GameObject("LevelCanvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var events = new GameObject("EventSystem",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
            var ui = OrchardUI.Fill(canvas.transform,"OrchardUI").gameObject.AddComponent<OrchardUI>();
            ui.bodyFont = Load<Font>(UIPath+"Fonts/OrchardSans.ttf");
            ui.titleFont = Load<Font>(UIPath+"Fonts/OrchardSerif.ttf");
            ui.round = Import("Round.png");
            ui.card = Import("CitrusCard.png");
            ui.orange = Import("Orange.png");
            ui.basket = Import("Basket.png");
            ui.factory = Import("Factory.jpg");
            PrefabUtility.SaveAsPrefabAssetAndConnect(ui.gameObject, InterfacePath,InteractionMode.AutomatedAction);
            var level = new GameObject("OrchardLevel",typeof(BatchSorter)).AddComponent<OrchardLevel>();
            level.ui = ui;
            level.orchardCamera = Camera.main;
            level.orchard = root.transform;
            level.treeStage = Stage<ITreeStage>("01_OrchardInteraction/Prefabs/TreeStage.prefab");
            level.annotationStage = Stage<IAnnotationStage>("02_Annotation/Prefabs/AnnotationStage.prefab");
            level.rounds = rounds;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new InvalidOperationException("Failed to save scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("ORCHARD BUILT " + ScenePath+" : "+AssetDatabase.AssetPathToGUID(ScenePath));
        }

        static MonoBehaviour Stage<T>(string path)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Game+path));
            return instance.GetComponents<MonoBehaviour>().Single(m=>m is T);
        }
    }
}
