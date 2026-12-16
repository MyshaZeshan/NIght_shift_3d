using UnityEngine;

/// <summary>Anything the player can press E on. GameDirector decides what happens, based on the id.</summary>
public class Interactable : MonoBehaviour
{
    public string id;
    public string prompt;
    [Tooltip("Door this object opens, if any.")] public Door door;
    [Tooltip("Hiding places only: where the player stands while inside, facing out.")] public Transform insidePoint;

    Collider shape;
    ShelfStock stock;

    void Awake()
    {
        shape = GetComponentInChildren<Collider>();
        stock = GetComponent<ShelfStock>();
    }

    public ShelfStock Stock => stock;

    /// <summary>Where the on-screen marker for this object sits.</summary>
    public Vector3 MarkerPoint =>
        stock != null && stock.HasAim ? stock.AimedBounds.center :
        door != null ? transform.position + Vector3.up * 1.3f :
        shape != null && shape.enabled ? shape.bounds.center : transform.position;
}