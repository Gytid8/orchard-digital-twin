using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JinChengZhiNong.Orchard.Interaction.Editor
{
    public static class TreeStageBuilder
    {
        const string Module = "Assets/OrchardGame/01_OrchardInteraction/";
        const string Orchard = "Assets/ZiguiOrchard/ZiguiOrchard.prefab";
        const string Output = Module + "Prefabs/TreeStage.prefab";

        static IEnumerable<string[]> Rows(string name) =>
            File.ReadLines("Orchard/Data/" + name + ".csv").Skip(1)
                .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Split(','));

        static Vector3 Position(string[] cells, int offset) =>
            new Vector3(float.Parse(cells[offset], CultureInfo.InvariantCulture),
                        float.Parse(cells[offset + 1], CultureInfo.InvariantCulture),
                        float.Parse(cells[offset + 2], CultureInfo.InvariantCulture));

        static TreeStage.Anchor[] ReadIndex()
        {
            var orchard = AssetDatabase.LoadAssetAtPath<GameObject>(Orchard);
            if (!orchard) throw new FileNotFoundException(Orchard);
            var root = orchard.transform;
            var trees = Rows("Trees").ToDictionary(row => row[0], row => Position(row, 1));
            var fruits = Rows("Fruit").ToDictionary(row => row[1], row => row[0]);
            var spheres = root.GetComponentsInChildren<SphereCollider>(true).ToDictionary(c => c.name);
            foreach (var entry in trees)
            {
                var tree = root.Find("Citrus/" + entry.Key);
                if (!tree || Vector3.Distance(root.InverseTransformPoint(tree.position), entry.Value) > .005f)
                    throw new InvalidDataException("Tree anchor mismatch: " + entry.Key);
            }
            foreach (var entry in fruits)
            {
                if (!trees.ContainsKey(entry.Value) || !spheres.TryGetValue(entry.Key, out var sphere) ||
                    !sphere.transform.IsChildOf(root.Find("Citrus/" + entry.Value)))
                    throw new InvalidDataException("Fruit owner mismatch: " + entry.Key);
            }

            // T01 uses the actual fruit centre on the branch facing the gate.
            var focal = spheres["Pick_T01_T01_Zigui_navel_06"];
            if (fruits[focal.name] != "T01") throw new InvalidDataException(focal.name);
            var t01 = root.InverseTransformPoint(focal.transform.TransformPoint(focal.center));
            var crown = fruits.Where(p => p.Value == "T02").Select(p => spheres[p.Key]).ToArray();
            var t02 = crown.Aggregate(Vector3.zero, (v, c) =>
                v + root.InverseTransformPoint(c.transform.TransformPoint(c.center))) / crown.Length;
            Debug.Log($"[TreeStage] Verified {trees.Count} trees, {fruits.Count} fruits. T01 {t01:F4}, T02 {t02:F4}");
            return new[]
            {
                new TreeStage.Anchor { id = "T01", path = "Citrus/T01", target = t01,
                    eye = new Vector3(16.42f, 2.65f, 1.6f), lift = .48f },
                // Rise above the nearer T28 instead of crossing its foliage.
                new TreeStage.Anchor { id = "T02", path = "Citrus/T02", target = t02,
                    eye = new Vector3(12.6f, 5.7f, 6.65f), lift = .65f }
            };
        }

        [MenuItem("Tools/金橙智农/01 果园交互/校验树表与果实归属")]
        public static void Validate() => ReadIndex();

        [MenuItem("Tools/金橙智农/01 果园交互/重建 TreeStage")]
        public static void Build()
        {
            var data = ReadIndex();
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Module + "Runtime/TreePick.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException("TreePick.shader");
            var host = new GameObject("TreeStage");
            try
            {
                host.AddComponent<TreeStage>().Configure(data, shader);
                if (!PrefabUtility.SaveAsPrefabAsset(host, Output)) throw new IOException(Output);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }
    }
}
