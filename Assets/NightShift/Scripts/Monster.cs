using UnityEngine;
using UnityEngine.AI;

/// <summary>Hunts by sight and sound. Cannot pass closed doors.</summary>
[RequireComponent(typeof(NavMeshAgent))]
public class Monster : MonoBehaviour
{
    public enum State { Dormant, Patrol, Investigate, Chase, Search }
    public static Monster I { get; private set; }

    public GhostRig rig;
    public Light faceLight;

    [Header("Behaviour")]
    public float patrolSpeed = 1.5f;
    public float investigateSpeed = 2.7f;
    public float chaseSpeed = 4.4f;
    public float sightRange = 13f;
    public float catchDistance = 1.35f;
    public Transform[] patrolPoints;

    public State Now { get; private set; } = State.Dormant;
    public bool Visible => rig.gameObject.activeInHierarchy;
    public Transform head => rig.Head;

    NavMeshAgent agent;
    NavMeshPath path;
    AudioSource growl;
    float lostFor, timer, hearingGrace, nextWords;
    static readonly string[] Words = { "g_where", "g_hear", "g_stay", "g_dontleave" };
    int steps;
    Vector3 lastKnown;

    void Awake()
    {
        I = this;
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
        agent.enabled = false;
        rig.Setup();
        rig.gameObject.SetActive(false);
    }

    PlayerController Player => GameDirector.I.player;

    // ---- Control from the director ----
    public void Appear(Vector3 pos, Vector3 lookAt)
    {
        if (NavMesh.SamplePosition(pos, out var hit, 3f, NavMesh.AllAreas)) pos = hit.position;
        agent.enabled = false;
        transform.position = pos;
        var d = lookAt - pos; d.y = 0;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        rig.gameObject.SetActive(true);
        rig.headAt = null;
        faceLight.intensity = 0f;
        if (growl == null) { growl = Sfx.Loop("ghost", transform, 0.85f, true, 14f); growl.pitch = 0.9f; }
        growl.mute = false;
        Now = State.Dormant;
    }

    public void Vanish()
    {
        Now = State.Dormant;
        agent.enabled = false;
        rig.gameObject.SetActive(false);
        faceLight.intensity = 0f;
        if (growl != null) growl.mute = true;
    }

    public void Hunt(State state)
    {
        agent.enabled = true;
        Now = state;
        lostFor = timer = 0f;
        lastKnown = Player.transform.position;
        if (state == State.Patrol) NextPatrolPoint();
    }

    /// <summary>Moves her to the patrol point furthest from the player, out of sight.</summary>
    public void SendAway()
    {
        Transform best = patrolPoints[0];
        foreach (var p in patrolPoints)
            if (GameDirector.I.ShopFloor(p.position) &&
                Vector3.Distance(p.position, Player.transform.position) > Vector3.Distance(best.position, Player.transform.position))
                best = p;
        Appear(best.position, Player.transform.position);
        hearingGrace = Time.time + 4f;
        Hunt(State.Patrol);
    }

    public static void Hear(Vector3 pos, float radius)
    {
        if (I == null || I.Now == State.Dormant || I.Now == State.Chase || Time.time < I.hearingGrace) return;
        if (Vector3.Distance(pos, I.transform.position) > radius) return;
        I.lastKnown = pos;
        I.Now = State.Investigate;
        I.timer = 0f;
    }

    public bool CanSeePlayer()
    {
        if (Player.Hidden) return false;
        var eye = transform.position + Vector3.up * 1.9f;
        var to = Player.Eye - eye;
        float range = sightRange * (Player.TorchOn ? 1.3f : 0.75f) * (Player.Crouching ? 0.6f : 1f);
        if (to.magnitude > range) return false;
        if (to.magnitude > 2f && Vector3.Angle(transform.forward, to) > (Now == State.Chase ? 110f : 62f)) return false;
        return !Physics.Linecast(eye, Player.Eye, out var hit, ~0, QueryTriggerInteraction.Ignore)
               || hit.collider.GetComponentInParent<PlayerController>() != null;
    }

    void Update()
    {
        Animate();
        if (Now == State.Dormant || Time.timeScale == 0f) return;

        bool sees = CanSeePlayer();
        if (sees)
        {
            if (Now != State.Chase)
            {
                Sfx.At("scream", transform.position, 0.7f, 1.15f, 30f);
                Sfx.At("g_found", head.position, 1f, 1f, 30f);
                Now = State.Chase;
            }
            lostFor = 0f;
            lastKnown = Player.transform.position;
        }

        // She talks to herself while she looks for you. It also tells you where she is.
        if (Now != State.Chase && Time.time > nextWords)
        {
            if (nextWords > 0f) Sfx.At(Words[Random.Range(0, Words.Length)], head.position, 1f, Random.Range(0.94f, 1.04f), 20f);
            nextWords = Time.time + Random.Range(9f, 17f);
        }

        switch (Now)
        {
            case State.Patrol:
                agent.speed = patrolSpeed;
                if (Arrived() && (timer += Time.deltaTime) > 1.8f) NextPatrolPoint();
                break;
            case State.Investigate:
                agent.speed = investigateSpeed;
                agent.SetDestination(lastKnown);
                if (Arrived()) { Now = State.Search; timer = 0f; }
                break;
            case State.Chase:
                agent.speed = chaseSpeed;
                lostFor += Time.deltaTime;
                // For a moment after losing sight she still knows where you went.
                if (lostFor < 1.2f && !Player.Hidden) lastKnown = Player.transform.position;
                agent.SetDestination(lastKnown);
                if (lostFor > 1.5f && (Arrived() || lostFor > 7f)) { Now = State.Search; timer = 0f; }
                break;
            case State.Search:
                agent.speed = investigateSpeed;
                timer += Time.deltaTime;
                if (Arrived())
                {
                    var r = Random.insideUnitSphere * 4f; r.y = 0;
                    if (NavMesh.SamplePosition(lastKnown + r, out var hit, 1.5f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
                }
                if (timer > 9f) NextPatrolPoint();
                break;
        }

        var flat = Player.transform.position - transform.position; flat.y = 0;
        if (flat.magnitude < 5f) Player.FlickerTorch(0.2f);
        if (sees && flat.magnitude < catchDistance) GameDirector.I.Caught();
    }

    bool Arrived() { return !agent.pathPending && agent.remainingDistance < 0.6f; }

    void NextPatrolPoint()
    {
        Now = State.Patrol;
        timer = 0f;
        Transform pick = null;
        float best = float.MaxValue;
        // Wander, but drift towards the player so there is always pressure.
        for (int i = 0; i < 4; i++)
        {
            var p = patrolPoints[Random.Range(0, patrolPoints.Length)];
            if (Vector3.Distance(p.position, transform.position) < 2f) continue;
            if (!agent.CalculatePath(p.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            float d = Vector3.Distance(p.position, Player.transform.position) + Random.Range(0f, 9f);
            if (d < best) { best = d; pick = p; }
        }
        if (pick != null) agent.SetDestination(pick.position);
    }

    void Animate()
    {
        if (!Visible) return;
        bool chasing = Now == State.Chase;
        rig.speed = agent.enabled ? agent.velocity.magnitude : 0f;
        rig.chasing = chasing;
        float d = Vector3.Distance(Player.Eye, transform.position);
        bool watching = chasing || Now == State.Dormant && d < 9f;
        rig.lookAt = watching ? Player.Eye : (Vector3?)null;
        rig.jawOpen = rig.headAt.HasValue ? 38f : chasing ? 24f : 5f + 4f * Mathf.Sin(Time.time * 1.7f);
        if (rig.Steps != steps)
        {
            steps = rig.Steps;
            Sfx.At("swish", transform.position, chasing ? 1f : 0.6f, Random.Range(0.45f, 0.6f), chasing ? 26f : 15f); // the dress, dragging
        }
    }
}
