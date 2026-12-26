using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// Controlled experiments for the report. F5 sheep brains, F6 guard brains, F7 voice, F8 stop.
// Results are written as CSV files to <project>/Evaluation/.
public class EvaluationRunner : MonoBehaviour
{
    [Header("Scene references (found automatically if empty)")]
    public DragonController dragon;
    public SheepSpawner sheepSpawner;
    public DragonVoiceCommands voice;

    [Header("Keys")]
    public KeyCode sheepKey = KeyCode.F5;
    public KeyCode guardKey = KeyCode.F6;
    public KeyCode voiceKey = KeyCode.F7;
    public KeyCode stopKey = KeyCode.F8;

    [Header("Experiment 1: sheep brains")]
    public int sheepTrialsPerBrain = 10;
    public float sheepTrialSeconds = 45f;
    public float dragonStartDistance = 18f;
    [Tooltip("Refill stamina before every breath, so only the sheep AI decides the result.")]
    public bool unlimitedStamina = true;

    [Header("Experiment 2: guard brains")]
    public int guardTrialsPerScenario = 8;
    public float flyoverAltitude = 60f;
    public float idleSeconds = 20f;

    [Header("Experiment 3: voice")]
    public int voiceRepeatsPerCommand = 10;
    public float voiceListenSeconds = 4f;
    [Tooltip("Label for this run, e.g. 'quiet room' or 'music on'.")]
    public string voiceCondition = "quiet room";

    [Header("General")]
    [Tooltip("Speeds up experiments 1 and 2. 2 = twice as fast.")]
    public float timeScale = 2f;
    public int randomSeed = 1234;

    private bool running, stopRequested;
    private string status = "";
    private string lastSummary = "";
    private string bigPrompt = "";

    private CharacterController cc;
    private Animator anim;
    private DragonFireBreath fire;
    private DragonHealth health;
    private DragonAim aim;
    private Behaviour bodyCollision;
    private FieldInfo flyingField;
    private Vector3 savedPos;
    private Quaternion savedRot;
    private bool savedRequireMounted, savedFlying;
    private string savedGroundState, savedFlyState;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private void Start()
    {
        if (dragon == null) dragon = FindFirstObjectByType<DragonController>();
        if (voice == null) voice = FindFirstObjectByType<DragonVoiceCommands>();
        if (sheepSpawner == null)
            sheepSpawner = FindObjectsByType<SheepSpawner>(FindObjectsSortMode.None).FirstOrDefault(s => s.isActiveAndEnabled);

        if (dragon != null)
        {
            cc = dragon.GetComponent<CharacterController>();
            anim = dragon.dragonAnimator != null ? dragon.dragonAnimator : dragon.GetComponentInChildren<Animator>();
            fire = dragon.GetComponent<DragonFireBreath>();
            health = dragon.GetComponent<DragonHealth>();
            aim = dragon.GetComponent<DragonAim>();
            bodyCollision = dragon.GetComponent("DragonBodyCollision") as Behaviour;
            flyingField = typeof(DragonController).GetField("isFlying", BindingFlags.NonPublic | BindingFlags.Instance);
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(stopKey) && running) stopRequested = true;
        if (running || dragon == null) return;

        if (Input.GetKeyDown(sheepKey)) StartCoroutine(Run(SheepExperiment()));
        else if (Input.GetKeyDown(guardKey)) StartCoroutine(Run(GuardExperiment()));
        else if (Input.GetKeyDown(voiceKey)) StartCoroutine(Run(VoiceExperiment()));
    }

    private IEnumerator Run(IEnumerator experiment)
    {
        running = true; stopRequested = false;
        yield return experiment;
        Time.timeScale = 1f;
        bigPrompt = "";
        running = false;
    }

    // Experiment 1: how well does each sheep brain survive the same attack?
    private IEnumerator SheepExperiment()
    {
        if (sheepSpawner == null || fire == null) { status = "Need a SheepSpawner and DragonFireBreath."; yield break; }

        SheepBrain originalBrain = sheepSpawner.brain;
        List<GuardAI> guards = new List<GuardAI>(GuardAI.All);
        foreach (GuardAI g in guards) g.gameObject.SetActive(false);
        LockDragon();
        FortGate.EvaluationInvulnerable = true;
        Time.timeScale = timeScale;

        var csv = new StringBuilder("brain,trial,seed,sheep,burned,survivors,survival_rate,time_to_first_kill_s,breaths,kills_per_breath,dodges,trial_seconds\n");
        var results = new Dictionary<SheepBrain, List<float[]>>();
        SheepBrain[] brains = (SheepBrain[])System.Enum.GetValues(typeof(SheepBrain));

        foreach (SheepBrain brain in brains)
        {
            results[brain] = new List<float[]>();
            for (int trial = 0; trial < sheepTrialsPerBrain && !stopRequested; trial++)
            {
                status = $"Exp 1  {brain}  trial {trial + 1}/{sheepTrialsPerBrain}";

                // Same seed for every brain -> same flock layout and same dragon start = fair comparison.
                int seed = randomSeed + trial * 101;
                Random.InitState(seed);
                sheepSpawner.Respawn(brain);
                float angle = Random.Range(0f, 360f);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

                SetFlying(false);
                Place(Ground(sheepSpawner.transform.position + dir * 150f), Quaternion.LookRotation(-dir));
                yield return Wait(2f);

                Vector3 centre = SheepCentre();
                Place(Ground(centre + dir * dragonStartDistance), Quaternion.LookRotation(-dir));

                int sheepCount = SheepAI.All.Count(s => s.State != SheepState.Dead);
                int burned0 = SheepAI.TotalBurned, dodges0 = SheepAI.TotalDodges, breaths0 = fire.BreathCount;
                float t0 = Time.time, firstKill = -1f;

                while (Time.time - t0 < sheepTrialSeconds && !stopRequested)
                {
                    HealDragon();
                    SheepAI target = NearestSheep(out float dist);
                    if (target == null) break;

                    Vector3 to = target.transform.position - dragon.transform.position; to.y = 0f;
                    Quaternion rot = dragon.transform.rotation;
                    if (to.sqrMagnitude > 0.01f)
                        rot = Quaternion.RotateTowards(rot, Quaternion.LookRotation(to), dragon.turnSpeed * Time.deltaTime);
                    float facing = Vector3.Angle(rot * Vector3.forward, to);

                    Vector3 pos = dragon.transform.position;
                    if (dist > fire.range * 0.6f && facing < 60f)
                        pos += rot * Vector3.forward * dragon.moveSpeed * Time.deltaTime;
                    Place(Ground(pos), rot);

                    if (!fire.IsBreathing && dist <= fire.range && facing < 15f)
                    {
                        if (unlimitedStamina) fire.RestoreStamina(fire.maxStamina);
                        fire.BreatheFire();
                    }

                    if (firstKill < 0f && SheepAI.TotalBurned > burned0) firstKill = Time.time - t0;
                    yield return null;
                }
                while (fire.IsBreathing) { HealDragon(); yield return null; }
                if (firstKill < 0f && SheepAI.TotalBurned > burned0) firstKill = Time.time - t0;

                int burned = SheepAI.TotalBurned - burned0;
                int breaths = fire.BreathCount - breaths0;
                int survivors = Mathf.Max(0, sheepCount - burned);
                float survival = sheepCount > 0 ? (float)survivors / sheepCount : 0f;
                float kpb = breaths > 0 ? (float)burned / breaths : 0f;
                int dodges = SheepAI.TotalDodges - dodges0;
                float secs = Time.time - t0;

                csv.AppendLine(string.Join(",", brain, trial + 1, seed, sheepCount, burned, survivors,
                    F(survival), firstKill < 0f ? "" : F(firstKill), breaths, F(kpb), dodges, F(secs)));
                results[brain].Add(new[] { survival, burned, firstKill, kpb, dodges });
            }
        }

        var sum = new StringBuilder("brain,trials,mean_survival_rate,sd_survival_rate,mean_burned,mean_time_to_first_kill_s,mean_kills_per_breath,mean_dodges\n");
        var text = new StringBuilder("EXPERIMENT 1 - sheep brains\n");
        foreach (var kv in results)
        {
            var r = kv.Value; if (r.Count == 0) continue;
            var surv = r.Select(x => x[0]).ToList();
            var fk = r.Where(x => x[2] >= 0f).Select(x => x[2]).ToList();
            sum.AppendLine(string.Join(",", kv.Key, r.Count, F(Mean(surv)), F(Sd(surv)),
                F(Mean(r.Select(x => x[1]))), fk.Count > 0 ? F(Mean(fk)) : "",
                F(Mean(r.Select(x => x[3]))), F(Mean(r.Select(x => x[4])))));
            text.AppendLine($"{kv.Key,-13} survival {Mean(surv) * 100f:0}%  (sd {Sd(surv) * 100f:0})  dodges {Mean(r.Select(x => x[4])):0.0}");
        }

        string stamp = Stamp();
        Save($"exp1_sheep_trials_{stamp}.csv", csv.ToString());
        Save($"exp1_sheep_summary_{stamp}.csv", sum.ToString());
        lastSummary = text.ToString();

        sheepSpawner.Respawn(originalBrain);
        foreach (GuardAI g in guards) if (g != null) g.gameObject.SetActive(true);
        FortGate.EvaluationInvulnerable = false;
        UnlockDragon();
        status = stopRequested ? "Exp 1 stopped (partial results saved)." : "Exp 1 done. CSV saved in the Evaluation folder.";
    }

    // Experiment 2: false alarms and early warning, DistanceOnly vs Bayesian
    private static readonly string[] Scenarios = { "HighFlyover", "GroundIdle", "AttackRun" };

    private class Track { public float minDist = 1e9f, firstAlert = -1f, alertSecs, suspSecs, maxBelief; }

    private IEnumerator GuardExperiment()
    {
        List<GuardAI> guards = GuardAI.All.Where(g => g.State != GuardState.Dead).ToList();
        if (guards.Count == 0 || fire == null) { status = "No living guards found."; yield break; }

        var originalBrains = guards.Select(g => g.brain).ToList();
        LockDragon();
        GuardAI.EvaluationInvulnerable = true;
        FortGate.EvaluationInvulnerable = true; // fire near the castle must not end the game mid-test
        Time.timeScale = timeScale;

        var csv = new StringBuilder("brain,scenario,trial,guard,role,is_target,min_dist_to_post,post_radius,alerted,time_to_alert_s,alert_seconds,suspicious_seconds,max_belief,first_fire_s,warning_time_s\n");
        var trace = new StringBuilder("brain,scenario,time_s,belief,state,dist_to_post,dragon_height,clue_near,clue_low,clue_fire,clue_hit,clue_approach,clue_alarm\n");
        var rowsForSummary = new List<(GuardBrain brain, string scen, bool alerted, float tAlert, float alertSecs, float warn)>();

        foreach (GuardBrain brain in new[] { GuardBrain.DistanceOnly, GuardBrain.Bayesian })
        {
            foreach (GuardAI g in guards) g.brain = brain;

            for (int s = 0; s < Scenarios.Length; s++)
            for (int trial = 0; trial < guardTrialsPerScenario && !stopRequested; trial++)
            {
                status = $"Exp 2  {brain}  {Scenarios[s]}  trial {trial + 1}/{guardTrialsPerScenario}";
                Random.InitState(randomSeed + trial * 31 + s * 1000); // same paths for both brains

                GuardAI target = guards[trial % guards.Count];
                Vector3 post = PostOf(target);
                float R = target.postRadius;
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;

                if (sheepSpawner != null) sheepSpawner.Respawn(sheepSpawner.brain);

                ScenarioPose(s, 0f, post, dir, R, out Vector3 p0, out Quaternion r0, out bool fly0, out _, out _);
                SetFlying(fly0); Place(p0, r0);
                foreach (GuardAI g in guards) g.ResetForEvaluation();
                yield return Wait(3f);

                var tracks = guards.ToDictionary(g => g, g => new Track());
                float t0 = Time.time, firstFire = -1f, nextTrace = 0f;
                bool breathed1 = false, breathed2 = false;

                while (!stopRequested)
                {
                    float t = Time.time - t0;
                    bool done = ScenarioPose(s, t, post, dir, R, out Vector3 p, out Quaternion r, out bool flying, out bool fire1, out bool fire2);
                    if (done) break;

                    HealDragon();
                    SetFlying(flying); Place(p, r);

                    if (fire1 && !breathed1) { breathed1 = true; Breathe(); if (firstFire < 0f) firstFire = t; }
                    if (fire2 && !breathed2) { breathed2 = true; Breathe(); }

                    foreach (GuardAI g in guards)
                    {
                        Track tr = tracks[g];
                        tr.minDist = Mathf.Min(tr.minDist, Flat(p, PostOf(g)));
                        tr.maxBelief = Mathf.Max(tr.maxBelief, g.Belief);
                        if (g.State == GuardState.Alert) { tr.alertSecs += Time.deltaTime; if (tr.firstAlert < 0f) tr.firstAlert = t; }
                        if (g.State == GuardState.Suspicious) tr.suspSecs += Time.deltaTime;
                    }

                    if (trial == 0 && t >= nextTrace)
                    {
                        nextTrace += 0.25f;
                        bool[] c = target.Clues;
                        trace.AppendLine(string.Join(",", brain, Scenarios[s], F(t), F(target.Belief), target.State,
                            F(Flat(p, post)), F(p.y - GroundHeight(p)), B(c[0]), B(c[1]), B(c[2]), B(c[3]), B(c[4]), B(c[5])));
                    }
                    yield return null;
                }

                foreach (GuardAI g in guards)
                {
                    Track tr = tracks[g];
                    if (tr.minDist > g.postRadius) continue;
                    bool alerted = tr.firstAlert >= 0f;
                    float warn = alerted && firstFire >= 0f ? firstFire - tr.firstAlert : float.NaN;
                    csv.AppendLine(string.Join(",", brain, Scenarios[s], trial + 1, g.name, g.role, g == target ? 1 : 0,
                        F(tr.minDist), F(g.postRadius), alerted ? 1 : 0, alerted ? F(tr.firstAlert) : "",
                        F(tr.alertSecs), F(tr.suspSecs), F(tr.maxBelief), firstFire >= 0f ? F(firstFire) : "",
                        float.IsNaN(warn) ? "" : F(warn)));
                    rowsForSummary.Add((brain, Scenarios[s], alerted, tr.firstAlert, tr.alertSecs, warn));
                }
            }
        }

        // summary: for harmless scenarios "alert rate" = false-alarm rate, for AttackRun = detection rate
        var sum = new StringBuilder("brain,scenario,guard_samples,alert_rate,mean_time_to_alert_s,mean_alert_seconds,alerted_before_first_fire_rate,mean_warning_time_s\n");
        var text = new StringBuilder("EXPERIMENT 2 - guard brains (alert rate)\n");
        foreach (GuardBrain brain in new[] { GuardBrain.DistanceOnly, GuardBrain.Bayesian })
        foreach (string scen in Scenarios)
        {
            var rows = rowsForSummary.Where(x => x.brain == brain && x.scen == scen).ToList();
            if (rows.Count == 0) continue;
            float rate = rows.Count(x => x.alerted) / (float)rows.Count;
            var ta = rows.Where(x => x.alerted).Select(x => x.tAlert).ToList();
            var warns = rows.Where(x => !float.IsNaN(x.warn)).Select(x => x.warn).ToList();
            string early = scen == "AttackRun" ? F(rows.Count(x => !float.IsNaN(x.warn) && x.warn > 0f) / (float)rows.Count) : "";
            sum.AppendLine(string.Join(",", brain, scen, rows.Count, F(rate), ta.Count > 0 ? F(Mean(ta)) : "",
                F(Mean(rows.Select(x => x.alertSecs))), early, warns.Count > 0 && scen == "AttackRun" ? F(Mean(warns)) : ""));
            text.AppendLine($"{brain,-12} {scen,-11} {rate * 100f:0}%");
        }

        string stamp = Stamp();
        Save($"exp2_guard_rows_{stamp}.csv", csv.ToString());
        Save($"exp2_guard_summary_{stamp}.csv", sum.ToString());
        Save($"exp2_guard_belief_trace_{stamp}.csv", trace.ToString());
        lastSummary = text.ToString();

        for (int i = 0; i < guards.Count; i++) if (guards[i] != null) { guards[i].brain = originalBrains[i]; guards[i].ResetForEvaluation(); }
        GuardAI.EvaluationInvulnerable = false;
        FortGate.EvaluationInvulnerable = false;
        if (sheepSpawner != null) sheepSpawner.Respawn(sheepSpawner.brain);
        UnlockDragon();
        status = stopRequested ? "Exp 2 stopped (partial results saved)." : "Exp 2 done. CSV saved in the Evaluation folder.";
    }

    // Where the dragon is at time t in each scripted scenario. Returns true when the scenario is over.
    private bool ScenarioPose(int s, float t, Vector3 post, Vector3 dir, float R,
                      out Vector3 pos, out Quaternion rot, out bool flying, out bool fire1, out bool fire2)
    {
        rot = Quaternion.LookRotation(-dir);
        fire1 = fire2 = false;
        const float flySpeed = 14f;

        if (s == 0) // HighFlyover: straight pass high over the post, no fire (harmless)
        {
            float len = 500f, dur = len / flySpeed;
            Vector3 a = post + dir * 250f, b = post - dir * 250f;
            pos = Vector3.Lerp(a, b, Mathf.Clamp01(t / dur));
            pos.y = GroundHeight(pos) + flyoverAltitude;
            flying = true;
            return t > dur;
        }
        if (s == 1) // GroundIdle: walks in to 0.6 R, then rests, no fire (harmless)
        {
            float walk = R / dragon.moveSpeed;
            Vector3 a = post + dir * (1.6f * R), b = post + dir * (0.6f * R);
            pos = Ground(Vector3.Lerp(a, b, Mathf.Clamp01(t / walk)));
            flying = false;
            return t > walk + idleSeconds;
        }
        // AttackRun: dives in from 150 m, lands 20 m from the post, breathes fire twice
        {
            float flyDur = 130f / flySpeed;
            Vector3 a = post + dir * 150f, b = post + dir * 20f;
            float k = Mathf.Clamp01(t / flyDur);
            pos = Vector3.Lerp(a, b, k);
            if (k < 1f)
            {
                pos.y = GroundHeight(pos) + Mathf.Lerp(40f, 3f, k);
                flying = true;
            }
            else
            {
                pos = Ground(pos);
                flying = false;
            }
            fire1 = t > flyDur + 0.5f;
            fire2 = t > flyDur + 5f;
            return t > flyDur + 10f;
        }
    }

    // Experiment 3: voice recognition accuracy and latency
    private IEnumerator VoiceExperiment()
    {
        if (voice == null || voice.commands == null || voice.commands.Length == 0) { status = "No DragonVoiceCommands found."; yield break; }
        Time.timeScale = 1f;

        var prompts = new List<string>();
        foreach (var c in voice.commands)
            for (int i = 0; i < voiceRepeatsPerCommand; i++) prompts.Add(c.commandName);
        var rng = new System.Random(randomSeed);
        prompts = prompts.OrderBy(_ => rng.Next()).ToList();

        var csv = new StringBuilder("condition,prompt,expected,heard,correct,latency_s\n");
        var results = new List<(string exp, string heard, bool ok, float lat)>();

        for (int i = 0; i < prompts.Count && !stopRequested; i++)
        {
            string expected = prompts[i];
            status = $"Exp 3  voice  {i + 1}/{prompts.Count}  ({voiceCondition})";
            bigPrompt = "Get ready...";
            yield return new WaitForSecondsRealtime(1.5f);

            float promptTime = Time.time;
            bigPrompt = $"Say:  {expected.ToUpper()}";
            string heard = "(none)"; float latency = -1f;

            while (Time.time - promptTime < voiceListenSeconds && !stopRequested)
            {
                if (voice.LastCommandTime > promptTime)
                {
                    heard = voice.LastCommand;
                    latency = voice.LastCommandTime - promptTime;
                    break;
                }
                yield return null;
            }

            bool ok = string.Equals(heard, expected, System.StringComparison.OrdinalIgnoreCase);
            bigPrompt = ok ? "OK" : (heard == "(none)" ? "missed" : $"heard {heard}");
            csv.AppendLine(string.Join(",", Q(voiceCondition), i + 1, expected, heard, ok ? 1 : 0, latency >= 0f ? F(latency) : ""));
            results.Add((expected, heard, ok, latency));
            yield return new WaitForSecondsRealtime(1f);
        }
        bigPrompt = "";

        var sum = new StringBuilder("condition,command,attempts,accuracy,missed,wrong_command,mean_latency_s\n");
        var text = new StringBuilder($"EXPERIMENT 3 - voice ({voiceCondition})\n");
        foreach (var grp in results.GroupBy(res => res.exp))
        {
            var r = grp.ToList();
            float acc = r.Count(x => x.ok) / (float)r.Count;
            var lat = r.Where(x => x.ok).Select(x => x.lat).ToList();
            sum.AppendLine(string.Join(",", Q(voiceCondition), grp.Key, r.Count, F(acc), r.Count(x => x.heard == "(none)"),
                r.Count(x => !x.ok && x.heard != "(none)"), lat.Count > 0 ? F(Mean(lat)) : ""));
            text.AppendLine($"{grp.Key,-10} {acc * 100f:0}%  latency {(lat.Count > 0 ? Mean(lat) : 0f):0.00}s");
        }
        if (results.Count > 0)
            text.AppendLine($"overall    {results.Count(x => x.ok) * 100f / results.Count:0}%");

        string stamp = Stamp();
        string tag = new string(voiceCondition.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
        Save($"exp3_voice_trials_{tag}_{stamp}.csv", csv.ToString());
        Save($"exp3_voice_summary_{tag}_{stamp}.csv", sum.ToString());
        lastSummary = text.ToString();
        status = stopRequested ? "Exp 3 stopped (partial results saved)." : "Exp 3 done. CSV saved in the Evaluation folder.";
    }

    // The script drives the dragon directly; animation and player control are suspended.
    private void LockDragon()
    {
        savedPos = dragon.transform.position;
        savedRot = dragon.transform.rotation;
        savedFlying = dragon.IsFlying;
        savedRequireMounted = fire.requireMounted;

        dragon.enabled = false;
        if (anim != null) anim.enabled = false;
        if (aim != null) aim.enabled = false;
        if (bodyCollision != null) bodyCollision.enabled = false;
        fire.requireMounted = false;
        savedGroundState = fire.groundAttackState;
        savedFlyState = fire.flyingAttackState;
        fire.groundAttackState = "";
        fire.flyingAttackState = "";
    }

    private void UnlockDragon()
    {
        SetFlying(savedFlying);
        Place(savedPos, savedRot);
        fire.requireMounted = savedRequireMounted;
        fire.groundAttackState = savedGroundState;
        fire.flyingAttackState = savedFlyState;
        if (bodyCollision != null) bodyCollision.enabled = true;
        if (aim != null) aim.enabled = true;
        if (anim != null) anim.enabled = true;
        dragon.enabled = true;
    }

    private void SetFlying(bool flying)
    {
        if (flyingField != null) flyingField.SetValue(dragon, flying);
    }

    private void Place(Vector3 pos, Quaternion rot)
    {
        dragon.transform.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
    }

    private void HealDragon()
    {
        if (health != null && !health.IsDead) health.Heal(health.maxHealth);
    }

    private void Breathe()
    {
        if (unlimitedStamina || fire.CurrentStamina < fire.staminaCostPerBreath) fire.RestoreStamina(fire.maxStamina);
        fire.BreatheFire();
    }

    private SheepAI NearestSheep(out float dist)
    {
        SheepAI best = null; dist = float.MaxValue;
        foreach (SheepAI s in SheepAI.All)
        {
            if (s == null || s.State == SheepState.Dead) continue;
            float d = Flat(s.transform.position, dragon.transform.position);
            if (d < dist) { dist = d; best = s; }
        }
        return best;
    }

    private Vector3 SheepCentre()
    {
        var alive = SheepAI.All.Where(s => s != null && s.State != SheepState.Dead).ToList();
        if (alive.Count == 0) return sheepSpawner.transform.position;
        Vector3 c = Vector3.zero;
        foreach (var s in alive) c += s.transform.position;
        return c / alive.Count;
    }

    private static Vector3 PostOf(GuardAI g) => g.post != null ? g.post.position : g.transform.position;

    private float GroundHeight(Vector3 p)
    {
        Terrain t = Terrain.activeTerrain;
        if (t != null) return t.transform.position.y + t.SampleHeight(p);
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 300f, Vector3.down, 1000f, ~0, QueryTriggerInteraction.Ignore)
                                        .OrderBy(x => x.distance))
            if (!h.transform.IsChildOf(dragon.transform)) return h.point.y;
        return p.y;
    }

    private Vector3 Ground(Vector3 p) { p.y = GroundHeight(p); return p; }

    private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    private IEnumerator Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end && !stopRequested) yield return null; }

    private static float Mean(IEnumerable<float> v) { var l = v.ToList(); return l.Count == 0 ? 0f : l.Average(); }
    private static float Sd(IEnumerable<float> v)
    {
        var l = v.ToList(); if (l.Count < 2) return 0f;
        float m = l.Average();
        return Mathf.Sqrt(l.Sum(x => (x - m) * (x - m)) / (l.Count - 1));
    }

    private static string F(float v) => v.ToString("0.###", Inv);
    private static string B(bool b) => b ? "1" : "0";
    private static string Q(string s) => "\"" + s.Replace("\"", "'") + "\"";
    private static string Stamp() => System.DateTime.Now.ToString("yyyyMMdd_HHmmss");

    private void Save(string file, string content)
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Evaluation");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, file);
        File.WriteAllText(path, content);
        Debug.Log($"Evaluation: saved {path}");
    }

    private void OnGUI()
    {
        var box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, richText = true };
        string help = running
            ? $"<b>EVALUATION RUNNING</b>  ({stopKey} = stop)\n{status}"
            : $"<b>Evaluation</b>   {sheepKey} sheep   {guardKey} guards   {voiceKey} voice\n{status}";
        if (!string.IsNullOrEmpty(lastSummary)) help += "\n\n" + lastSummary;
        float h = 46f + (string.IsNullOrEmpty(lastSummary) ? 0f : 18f * (lastSummary.Split('\n').Length + 1));
        GUI.Box(new Rect(10f, 10f, 380f, h), help, box);

        if (!string.IsNullOrEmpty(bigPrompt))
        {
            var big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 48, fontStyle = FontStyle.Bold };
            big.normal.textColor = Color.yellow;
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, 80f), bigPrompt, big);
        }
    }
}
