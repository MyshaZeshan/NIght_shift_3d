using UnityEngine;

/// <summary>The paper coming out of the till: up out of the slot, over, across the counter and down the front.</summary>
[RequireComponent(typeof(MeshFilter))]
public class ReceiptPaper : MonoBehaviour
{
    public const float Longest = 0.95f;
    const float Width = 0.075f;

    // The way the paper takes, seen from the side: x is towards the customer, y is up. Local to this object.
    static readonly Vector2[] Way =
    {
        new Vector2(0f, 0f), new Vector2(0.012f, 0.05f), new Vector2(0.04f, 0.085f), new Vector2(0.08f, 0.09f), new Vector2(0.12f, 0.06f),
        new Vector2(0.15f, 0.005f), new Vector2(0.185f, -0.065f), new Vector2(0.23f, -0.088f), new Vector2(0.42f, -0.088f), new Vector2(0.437f, -0.095f),
        new Vector2(0.445f, -0.115f), new Vector2(0.446f, -0.65f)
    };

    Mesh mesh;

    /// <summary>How much paper is out, in metres.</summary>
    public void Show(float length)
    {
        if (mesh == null) GetComponent<MeshFilter>().sharedMesh = mesh = new Mesh { name = "Receipt" };
        mesh.Clear();
        length = Mathf.Min(length, Longest);
        if (length < 0.01f) return;

        const int n = 48;
        var v = new Vector3[(n + 1) * 2];
        var uv = new Vector2[v.Length];
        var tri = new int[n * 12];
        for (int i = 0; i <= n; i++)
        {
            float at = length * i / n;
            var p = Along(at);
            float curl = Mathf.Sin(at * 23f) * 0.003f;
            v[i * 2] = new Vector3(-Width / 2f, p.y + curl, p.x);
            v[i * 2 + 1] = new Vector3(Width / 2f, p.y - curl, p.x);
            // Printed from the top: the end that came out first carries the heading.
            uv[i * 2] = new Vector2(1f, 1f - (length - at) / Longest);
            uv[i * 2 + 1] = new Vector2(0f, uv[i * 2].y);
            if (i == n) break;
            int a = i * 2, t = i * 12;
            int[] quad = { a, a + 2, a + 1, a + 1, a + 2, a + 3, a, a + 1, a + 2, a + 1, a + 3, a + 2 }; // both sides
            for (int k = 0; k < 12; k++) tri[t + k] = quad[k];
        }
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = tri;
        var up = new Vector3[v.Length];
        for (int i = 0; i < up.Length; i++) up[i] = new Vector3(0f, 0.75f, 0.66f);
        mesh.normals = up;
        mesh.RecalculateBounds();
    }

    static Vector2 Along(float d)
    {
        for (int i = 1; i < Way.Length; i++)
        {
            float step = Vector2.Distance(Way[i - 1], Way[i]);
            if (d <= step) return Vector2.Lerp(Way[i - 1], Way[i], d / step);
            d -= step;
        }
        return Way[Way.Length - 1];
    }
}