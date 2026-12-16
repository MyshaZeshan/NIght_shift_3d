using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>A hinged door. While closed it blocks movement, sight and the monster's pathfinding.</summary>
public class Door : MonoBehaviour
{
    public Transform hinge;
    public Collider leaf;
    public NavMeshObstacle obstacle;
    public float openAngle = -105f;
    public bool IsOpen { get; private set; }

    public void Set(bool open, bool violent = false)
    {
        if (open == IsOpen) return;
        IsOpen = open;
        leaf.enabled = !open;
        obstacle.enabled = !open;
        Sfx.At(violent ? "slam" : "creak", transform.position, 0.9f);
        StopAllCoroutines();
        StartCoroutine(Swing(open ? openAngle : 0f, violent ? 0.12f : 0.9f));
    }

    IEnumerator Swing(float target, float time)
    {
        var from = hinge.localRotation;
        var to = Quaternion.Euler(0, target, 0);
        for (float t = 0; t < 1f; t += Time.deltaTime / time)
        {
            hinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        hinge.localRotation = to;
    }
}
