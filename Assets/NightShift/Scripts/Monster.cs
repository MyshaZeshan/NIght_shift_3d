using UnityEngine;
using UnityEngine.AI;

/// <summary>She is blind. She goes to the last sound she heard, listens there, and catches whatever she touches.</summary>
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
    [Header("Chase: the closer she is, and the longer she hears you run, the faster she gets")]
    public float chaseFar = 3.6f;
    public float chaseNear = 5.2f;
    public float chaseRage = 1.6f;
    [Tooltip("Seconds of running until she is as fast as she can be.")] public float rageSeconds = 7f;
    [Tooltip("How close she has to come to take you. She cannot see you, so this is a touch.")] public float touchDistance = 0.95f;
    public Transform[] patrolPoints;

    public State Now { get; private set; } = State.Dormant;
    /// <summary>How far her mouth is open while she speaks, 0 to 1.</summary>
    public float Talk { get; set; }
    public bool Visible => rig.gameObject.activeInHierarchy;
    public Transform head => rig.Head;

    NavMeshAgent agent;
    NavMeshPath path;
    AudioSource growl;
    float timer, hearingGrace, nextWords, nextScream, luredUntil, rage, nextListen;
    int throws;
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
        rig.crawl = 0f;
        rage = 0f;
        faceLight.intensity = 0f;
        if (growl == null) { growl = Sfx.Loop("ghost", transform, 0.85f, true, 14f); growl.pitch = 0.9f; }
        growl.mute = false;
        growl.volume = 0.85f;
        Talk = 0f;
        Now = State.Dormant;
    }

    /// <summary>Holds back her moaning so that her words can be heard.</summary>
    public void Hush() { if (growl != null) growl.volume = 0.12f; }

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
        timer = 0f;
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

    /// <summary>How far each sound carries, in metres.</summary>
    public const float WalkNoise = 6f, RunNoise = 14f, ThrowNoise = 18f, BreathNoise = 3.5f;

    /// <summary>
    /// A sound at a place. If she is inside the radius she goes to where it was, never to where the player is now.
    /// The newest sound wins, except that for a few seconds after a throw
    /// she only listens to running and to other thrown things. Every throw fools her for a little less time.
    /// </summary>
    public static void Hear(Vector3 pos, float radius, bool thrown = false, bool machine = false)
    {
        if (I == null || I.Now == State.Dormant || Time.time < I.hearingGrace) return;
        if (Vector3.Distance(pos, I.transform.position) > radius) return;
        if (!thrown && Time.time < I.luredUntil && (machine || radius < RunNoise)) return;
        if (thrown)
        {
            I.luredUntil = Time.time + Mathf.Max(3.5f, 7.5f - 0.5f * I.throws++);
            I.rage = 0f;
        }
        else I.luredUntil = 0f;
        if (I.Now != State.Chase && !machine && Time.time > I.nextScream)
        {
            I.nextScream = Time.time + 12f;
            if (thrown) Sfx.At("g_where", I.head.position, 1f, 1f, 30f);
            else GameDirector.I.GhostSpeaks("j_found", "I found you", Sfx.At("scream", I.transform.position, 0.7f, 1.15f, 30f));
        }
        I.lastKnown = NavMesh.SamplePosition(pos, out var hit, 3f, NavMesh.AllAreas) ? hit.position : pos;
        I.Now = State.Chase;
        I.timer = 0f;
        I.agent.SetDestination(I.lastKnown);
    }

    bool Touching()
    {
        if (Player.Hidden) return false;
        var to = Player.transform.position - transform.position; to.y = 0f;
        if (to.magnitude > touchDistance) return false;
        // Not through a shelf or a wall.
        return !Physics.Linecast(transform.position + Vector3.up, Player.transform.position + Vector3.up, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
               || hit.collider.GetComponentInParent<PlayerController>() != null;
    }

    void Update()
    {
        Animate();
        if (Now == State.Dormant || Time.timeScale == 0f) return;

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
                // Straight to the sound. Her speed rises in a straight line as the gap closes, and again while she hears running,
                // so nobody can simply outrun her. Only a thrown thing calms her down.
                bool lured = Time.time < luredUntil;
                rage = Mathf.Clamp01(rage + Time.deltaTime * (!lured && Player.Noise >= RunNoise ? 1f / rageSeconds : -0.08f));
                Closeness = lured ? 0f : 1f - Mathf.Clamp01((Gap() - 1f) / (RunNoise - 1f));
                agent.speed = Mathf.Lerp(chaseFar, chaseNear, Closeness) + chaseRage * rage;
                timer += Time.deltaTime;
                if (timer > 0.2f && Arrived() || timer > 14f) { Now = State.Search; timer = 0f; agent.ResetPath(); }
                break;
            case State.Search:
                // She stands and listens, then feels her way around the spot.
                agent.speed = patrolSpeed;
                timer += Time.deltaTime;
                if (timer > 2.5f && Arrived())
                {
                    var r = Random.insideUnitSphere * 3f; r.y = 0;
                    if (NavMesh.SamplePosition(lastKnown + r, out var hit, 1.5f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
                }
                if (timer > 9f) NextPatrolPoint();
                break;
        }

        // Once she is this close she hears you breathe. Standing still no longer helps.
        if ((Now == State.Chase || Now == State.Search) && Time.time > nextListen)
        {
            nextListen = Time.time + 0.15f;
            if (!Player.Hidden && Time.time > luredUntil && Gap() < BreathNoise)
            {
                lastKnown = Player.transform.position;
                Now = State.Chase;
                timer = 0f;
                agent.SetDestination(lastKnown);
            }
        }

        if (Gap() < 5f) Player.FlickerTorch(0.2f);
        if (Touching()) GameDirector.I.Caught();
    }

    /// <summary>How close she is in a chase, 0 far to 1 touching. It drives her speed and the player's heartbeat.</summary>
    public float Closeness { get; private set; }

    float Gap() { var v = Player.transform.position - transform.position; v.y = 0f; return v.magnitude; }

    /// <summary>Gets up off the floor, slowly, and starts to hunt.</summary>
    public System.Collections.IEnumerator GetUp(float seconds)
    {
        // She stands up where her chest was, on the floor, not where her feet were.
        var from = transform.position;
        var to = from + Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized * 1.1f;
        to.y = 0f;
        if (NavMesh.SamplePosition(to, out var floor, 1.5f, NavMesh.AllAreas) && floor.position.y < 0.3f) to = floor.position;
        for (float t = 0f; t < 1f && rig.crawl > 0f; t += Time.deltaTime / seconds)
        {
            rig.crawl = 1f - Mathf.SmoothStep(0f, 1f, t * 1.6f - 0.6f);
            transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        rig.crawl = 0f;
        transform.position = to;
        Hunt(State.Patrol);
    }

    bool Arrived() { return !agent.pathPending && agent.remainingDistance < 0.6f; }

    void NextPatrolPoint()
    {
        Now = State.Patrol;
        timer = 0f;
        Transform pick = null;
        float best = float.MaxValue;
        // She does not know where the player is. She only leans a little towards their side of the store, to keep up the pressure.
        for (int i = 0; i < 4; i++)
        {
            var p = patrolPoints[Random.Range(0, patrolPoints.Length)];
            if (Vector3.Distance(p.position, transform.position) < 2f) continue;
            if (!agent.CalculatePath(p.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            float d = Vector3.Distance(p.position, Player.transform.position) * 0.4f + Random.Range(0f, 10f);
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
        // Hunting, her face turns to the sound and not to you.
        rig.lookAt = Now == State.Dormant ? d < 9f ? Player.Eye : (Vector3?)null
                   : chasing || Now == State.Search ? lastKnown + Vector3.up * 1.2f : null;
        rig.jawOpen = rig.headAt.HasValue ? 38f : chasing ? 24f : 5f + 4f * Mathf.Sin(Time.time * 1.7f) + 22f * Talk;
        if (rig.Steps != steps)
        {
            steps = rig.Steps;
            Sfx.At("swish", transform.position, chasing ? 1f : 0.6f, Random.Range(0.45f, 0.6f), chasing ? 26f : 15f); // the dress, dragging
        }
    }
}
