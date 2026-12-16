using System;
using UnityEngine;

/// <summary>Everything the store sells.</summary>
public class ProductCatalog : ScriptableObject
{
    [Serializable]
    public class Product
    {
        public string id, label;
        public float price;
        public Mesh[] meshes;
        public Material[] materials;
        public Vector3 size;
    }

    public Product[] products;

    public int IndexOf(string id) { return Array.FindIndex(products, p => p.id == id); }

    /// <summary>Makes a single loose item. Its base is at the origin and its label faces +Z.</summary>
    public GameObject Make(int index)
    {
        var p = products[index];
        var go = new GameObject(p.label);
        for (int i = 0; i < p.meshes.Length; i++)
        {
            var part = new GameObject("Part");
            part.transform.SetParent(go.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = p.meshes[i];
            part.AddComponent<MeshRenderer>().sharedMaterial = p.materials[i];
        }
        return go;
    }
}
