using System.Collections.Generic;
using UnityEngine;

/// <summary>The shopping basket in act one, and after dark three pockets of things to throw.</summary>
public class Carry : MonoBehaviour
{
    public ProductCatalog catalog;
    public Transform basket;        // hangs from the camera
    public const int BasketSize = 14;

    readonly List<GameObject> inBasket = new List<GameObject>();
    readonly List<int> pockets = new List<int>();
    GameObject held;
    float sway, raise;
    Vector3 basketHome;

    void Awake() { basketHome = basket.localPosition; }

    public int Count => inBasket.Count;
    public float Total { get; private set; }
    public bool Full => inBasket.Count >= BasketSize;
    public const int PocketSize = 3;
    public bool PocketsFull => pockets.Count >= PocketSize;
    /// <summary>Product numbers of what is carried. The last one is in the hand and is thrown first.</summary>
    public IReadOnlyList<int> Pockets => pockets;

    void LateUpdate()
    {
        if (held != null) held.SetActive(!GameDirector.I.player.Frozen); // out of the way in scares
        // The basket lags a little behind the view, so it feels like it has weight.
        sway = Mathf.Lerp(sway, Mathf.Sin(Time.time * 1.7f) * 1.2f, Time.deltaTime * 4f);
        if (basket == null || !basket.gameObject.activeSelf) return;
        basket.localRotation = Quaternion.Euler(sway, -12f, sway * 0.6f);
        raise = Mathf.MoveTowards(raise, 1f, Time.deltaTime * 2.5f);
        basket.localPosition = basketHome + Vector3.down * 0.5f * (1f - Mathf.SmoothStep(0f, 1f, raise)); // lifted into view
    }

    public void ShowBasket(bool on) { basket.gameObject.SetActive(on); raise = 0f; }

    /// <summary>Puts the full basket down somewhere in the world, such as the counter, and returns it.</summary>
    public GameObject PutDown(Vector3 at)
    {
        var copy = Instantiate(basket.gameObject, basket.position, basket.rotation);
        copy.name = "Basket on the counter";
        ShowBasket(false);
        StartCoroutine(Lower(copy.transform, at));
        return copy;
    }

    System.Collections.IEnumerator Lower(Transform t, Vector3 at)
    {
        Vector3 from = t.position;
        Quaternion turn = t.rotation, flat = Quaternion.Euler(0, 8, 0);
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.8f)
        {
            if (t == null) yield break;
            float e = Mathf.SmoothStep(0f, 1f, k);
            t.SetPositionAndRotation(Vector3.Lerp(from, at, e) + Vector3.up * 0.22f * Mathf.Sin(e * Mathf.PI), Quaternion.Slerp(turn, flat, e));
            yield return null;
        }
        if (t == null) yield break;
        t.SetPositionAndRotation(at, flat);
        Sfx.At("clatter", at, 0.35f, 0.8f);
    }

    public void AddToBasket(int product)
    {
        var p = catalog.products[product];
        Total += p.price;
        var go = catalog.Make(product);
        go.transform.SetParent(basket, false);
        int n = inBasket.Count, layer = n / 6, slot = n % 6;
        go.transform.localScale = Vector3.one * 0.62f;
        go.transform.localPosition = new Vector3(-0.1f + slot % 3 * 0.1f, 0.012f + layer * 0.075f, slot < 3 ? 0.05f : -0.05f);
        go.transform.localRotation = Quaternion.Euler(Random.Range(-16f, 16f), 180f + Random.Range(-30f, 30f), Random.Range(-16f, 16f));
        Quiet(go);
        inBasket.Add(go);
    }

    /// <summary>Puts one thing in a pocket, if there is room.</summary>
    public bool Pocket(int product)
    {
        if (PocketsFull) return false;
        pockets.Add(product);
        ShowHand();
        return true;
    }

    void ShowHand()
    {
        if (held != null) Destroy(held);
        held = null;
        if (pockets.Count == 0) return;
        held = catalog.Make(pockets[pockets.Count - 1]);
        held.transform.SetParent(basket.parent, false);
        held.transform.localPosition = new Vector3(0.24f, -0.27f, 0.46f);
        held.transform.localRotation = Quaternion.Euler(8, 160, 6);
        Quiet(held);
    }

    /// <summary>Throws what is in the hand. Returns false if the pockets are empty.</summary>
    public bool Throw()
    {
        if (pockets.Count == 0) return false;
        int product = pockets[pockets.Count - 1];
        pockets.RemoveAt(pockets.Count - 1);
        ShowHand();
        Launch(product);
        return true;
    }

    /// <summary>Throws any product out of the player's hand. It makes a noise where it lands.</summary>
    public void Launch(int product, float power = 11f)
    {
        var cam = basket.parent;
        var go = Loose(product, cam.position + cam.forward * 0.45f + cam.right * 0.1f);
        var body = go.GetComponent<Rigidbody>();
        body.linearVelocity = cam.forward * power + Vector3.up * (power * 0.16f);
        body.angularVelocity = Random.insideUnitSphere * 12f;
        go.AddComponent<ThrownItem>();
        Sfx.Flat("swish", 0.5f);
    }

    /// <summary>A product lying loose in the world, with physics.</summary>
    public GameObject Loose(int product, Vector3 at, bool stays = false)
    {
        var p = catalog.products[product];
        var go = catalog.Make(product);
        go.transform.position = at;
        go.layer = 2;
        var c = go.AddComponent<BoxCollider>();
        c.size = p.size;
        c.center = Vector3.up * p.size.y / 2f;
        var b = go.AddComponent<Rigidbody>();
        b.mass = 0.5f;
        b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        if (!stays) Destroy(go, 60f);
        return go;
    }

    static void Quiet(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
