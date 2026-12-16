using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One side of a shelf. All its groceries are merged into a few meshes so they are cheap to draw,
/// but each one can still be aimed at and taken: taking it folds away just that item's vertices.
/// </summary>
public class ShelfStock : MonoBehaviour
{
    [Serializable] public struct Piece { public MeshFilter filter; public int start, count; }
    [Serializable] public class Item { public int product; public Bounds bounds; public Piece[] pieces; public bool taken; }

    public ProductCatalog catalog;
    public List<Item> items = new List<Item>();

    int aimed = -1;
    public bool HasAim => aimed >= 0 && !items[aimed].taken;
    public ProductCatalog.Product Aimed => catalog.products[items[aimed].product];
    public Bounds AimedBounds => items[aimed].bounds;

    public void Aim(Ray ray)
    {
        aimed = -1;
        // Exactly under the crosshair first. If there is nothing, take the closest item just beside it.
        foreach (float slack in new[] { 0.02f, 0.12f, 0.34f })
        {
            float best = 2.9f;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].taken) continue;
                var b = items[i].bounds;
                b.Expand(slack);
                if (b.IntersectRay(ray, out float d) && d < best) { best = d; aimed = i; }
            }
            if (aimed >= 0) return;
        }
    }

    /// <summary>Takes the item nearest to a point, if there is one close enough. Returns -1 if not.</summary>
    public int TakeNear(Vector3 point, float radius, out Bounds was)
    {
        aimed = -1;
        was = default;
        float best = radius * radius;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].taken) continue;
            float d = (items[i].bounds.center - point).sqrMagnitude;
            if (d < best) { best = d; aimed = i; }
        }
        if (aimed < 0) return -1;
        was = items[aimed].bounds;
        return Take();
    }

    /// <summary>Takes one particular item off the shelf.</summary>
    public int TakeItem(int index) { aimed = index; return Take(); }

    /// <summary>Removes the aimed item from the shelf and returns its product number.</summary>
    public int Take()
    {
        var it = items[aimed];
        it.taken = true;
        foreach (var p in it.pieces)
        {
            var mesh = p.filter.mesh; // a private copy, so the saved shelf is never changed
            var v = mesh.vertices;
            for (int i = p.start; i < p.start + p.count; i++) v[i] = v[p.start];
            mesh.vertices = v;
        }
        aimed = -1;
        return it.product;
    }
}
