using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PavilionLab
{
    public enum SemanticClass : byte
    {
        Unknown, Structure, Exhibit, Seating, Table, Display, Glass, Floor
    }

    [DisallowMultipleComponent]
    public sealed class SemanticLabel : MonoBehaviour
    {
        public SemanticClass category = SemanticClass.Exhibit;
        public string displayName;
    }

    internal sealed class SemanticIndex
    {
        internal readonly struct Entry
        {
            public readonly string Name;
            public readonly SemanticClass Category;

            public Entry(string name, SemanticClass category)
            {
                Name = name;
                Category = category;
            }
        }

        internal static readonly Color32[] Palette =
        {
            new(20, 27, 39, 255), new(99, 117, 144, 255), new(250, 108, 135, 255),
            new(246, 179, 80, 255), new(145, 208, 99, 255), new(117, 114, 233, 255),
            new(73, 208, 211, 255), new(61, 83, 110, 255)
        };

        private readonly List<Entry> entries = new() { new Entry("unknown", SemanticClass.Unknown) };
        private static readonly int ClassKey = Shader.PropertyToID("_SmartCitySurface");
        private static readonly int InstanceKey = Shader.PropertyToID("_SmartCityInstance");

        internal Entry this[int id] => entries[id];
        internal int Count => entries.Count;

        internal SemanticIndex(Scene scene)
        {
            var owners = new Dictionary<SemanticLabel, ushort>();
            var block = new MaterialPropertyBlock();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.gameObject.layer == 7 || renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                var label = renderer.GetComponentInParent<SemanticLabel>(true);
                var category = label ? label.category : Infer(renderer);
                if (category == SemanticClass.Unknown) continue;
                ushort id = 0;
                if (IsObject(category))
                {
                    if (!label || !owners.TryGetValue(label, out id))
                    {
                        id = checked((ushort)entries.Count);
                        string name = label && !string.IsNullOrWhiteSpace(label.displayName) ? label.displayName :
                            ObjectName(label ? label.name : renderer.name, category);
                        entries.Add(new Entry(name, category));
                        if (label) owners.Add(label, id);
                    }
                }
                renderer.GetPropertyBlock(block);
                block.SetFloat(ClassKey, (float)category);
                block.SetFloat(InstanceKey, id);
                renderer.SetPropertyBlock(block);
            }
        }

        private static bool IsObject(SemanticClass category) => category is SemanticClass.Exhibit or
            SemanticClass.Seating or SemanticClass.Table or SemanticClass.Display or SemanticClass.Glass;

        private static SemanticClass Infer(Renderer renderer)
        {
            string mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh?.name ?? string.Empty;
            string key = (renderer.name + " " + mesh).ToLowerInvariant();
            if (key.Contains("glass") || key.Contains("door-holder")) return SemanticClass.Glass;
            if (key.Contains("chair") || key.Contains("sofa") || key.Contains("bench") || key.Contains("stool")) return SemanticClass.Seating;
            if (key.Contains("table") && !key.Contains("turntable")) return SemanticClass.Table;
            if (key.Contains("picture") || key.Contains("painting") || key.Contains("statue") || key.Contains("sculpture")) return SemanticClass.Exhibit;
            if (key.StartsWith("stand_", StringComparison.Ordinal) || key.Contains("divider") || key.Contains("booth") || key.Contains("display")) return SemanticClass.Display;
            if (key.Contains("floor") || key.Contains("carpet")) return SemanticClass.Floor;
            return key.StartsWith("sm_", StringComparison.Ordinal) || key.Contains("wall") || key.Contains("ceiling") ? SemanticClass.Structure : SemanticClass.Unknown;
        }

        private static string ObjectName(string source, SemanticClass category)
        {
            string key = source.ToLowerInvariant();
            return category switch
            {
                SemanticClass.Seating => key.Contains("sofa") ? "sofa" : key.Contains("bench") ? "bench" : "chair",
                SemanticClass.Table => "table",
                SemanticClass.Exhibit => key.Contains("statue") || key.Contains("sculpture") ? "sculpture" : "exhibit",
                SemanticClass.Display => "stand / display",
                SemanticClass.Glass => "glass",
                _ => category.ToString().ToLowerInvariant()
            };
        }
    }
}
