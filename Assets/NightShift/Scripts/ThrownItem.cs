using UnityEngine;

/// <summary>Makes a noise where it lands, which draws the monster there instead of to you.</summary>
public class ThrownItem : MonoBehaviour
{
    int hits;

    void OnCollisionEnter(Collision c)
    {
        if (c.relativeVelocity.magnitude < 1.5f || hits++ > 2) return;
        Sfx.At("clatter", transform.position, hits == 1 ? 1f : 0.4f, Random.Range(0.85f, 1.2f));
        if (hits == 1) Monster.Hear(transform.position, Monster.ThrowNoise, true);
    }
}
