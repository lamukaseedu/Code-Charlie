using System;
using UnityEngine;

// Decides what Lester notices and remembers. EnemyMovement handles walking and turning.
// Unaware = not alerted, Alert = suspicious, Active = player confirmed.
public class EnemyAwareness : MonoBehaviour
{
    public enum AwarenessState { Unaware, Alert, Active }
    public enum BodyRegionVisibility { Missing, OutsideVision, Obstructed, Visible }
    [Tooltip("Player to sense. If unassigned, finds the object tagged Player on Awake.")]
    [SerializeField] private Transform player;
    [Header("Hearing")]
    [Tooltip("Maximum hearing distance in world units. Noise strength decreases with distance.")]
    [Min(0.01f)] public float hearingRadius = 12f;
    [Tooltip("Multiplier for suspicion gained from sounds while Alert; does not affect target priority.")]
    [Min(0f)] public float alertHearingMultiplier = 1.5f;
    [Tooltip("Time window in seconds during which only sounds at least as strong as the strongest recent sound can replace the investigation target.")]
    [Min(0f)] public float noisePriorityWindow = 0.15f;
    [Tooltip("Priority points lost per second by the remembered target, allowing weaker new stimuli to replace it.")]
    [Min(0f)] public float targetPriorityDecayPerSecond = 10f;
    [Header("Suspicion")]
    [Tooltip("Starting Alert suspicion (0-100) when suspicion or a visual glimpse first makes the enemy Alert.")]
    [Range(0f, 100f)] public float initialAlertSuspicion = 50f;
    [Tooltip("Seconds without a stimulus before suspicion starts decaying while Unaware.")]
    [Min(0f)] public float unawareDecayDelay = 2f;
    [Tooltip("Seconds without a stimulus before suspicion starts decaying while Alert.")]
    [Min(0f)] public float alertDecayDelay = 5f;
    [Tooltip("Suspicion points lost per second after the decay delay. An Alert enemy returns to Unaware at zero.")]
    [Min(0f)] public float suspicionDecayPerSecond = 5f;
    [Header("Vision")]
    [Tooltip("Distinct head, torso and legs regions that must be visible together. Also gates close presence suspicion, independently of the vision cone.")]
    [Range(1, 3)] public int requiredVisibleRegions = 2;
    [Tooltip("Maximum distance of the main vision cone in world units.")]
    [Min(0.01f)] public float visionRange = 12f;
    [Tooltip("Full horizontal angle of the main vision cone in degrees, centered on the enemy's forward direction.")]
    [Range(1f, 360f)] public float fieldOfView = 90f;
    [Tooltip("Maximum distance of the additional close-range vision cone in world units. Set to zero to disable it.")]
    [Min(0f)] public float shortVisionRange = 2.5f;
    [Tooltip("Full horizontal angle of the close-range vision cone in degrees.")]
    [Range(1f, 360f)] public float shortFieldOfView = 240f;
    [Tooltip("Layers that block vision and proximity awareness. Trigger colliders and the enemy's and player's own colliders are ignored.")]
    public LayerMask obstacleMask = Physics.DefaultRaycastLayers;
    [Tooltip("World-space vertical offset above the enemy's position where sight rays start.")]
    public float eyeHeight = 1.2f;
    [Tooltip("Legacy debug endpoint offset. Body-region targets now determine visibility.")]
    public float targetHeight = 1f;
    [Tooltip("Seconds of visibility needed for full recognition while Unaware, before distance and angle slow recognition.")]
    [Min(0.01f)] public float unawareRecognitionTime = 1f;
    [Tooltip("Seconds of visibility needed for full recognition while Alert, before distance and angle slow recognition.")]
    [Min(0.01f)] public float alertRecognitionTime = 0.4f;
    [Tooltip("Visual recognition speed while the player is crouching, in both Unaware and Alert states. 0.5 takes twice as long, 1 uses normal speed, and 0 prevents recognition from increasing. Combines with distance and angle multipliers.")]
    [Range(0f, 1f)] public float crouchingRecognitionMultiplier = 0.5f;
    [Tooltip("Recognition fraction (0-1) that triggers Alert and investigation of the player's position. Full recognition triggers Active.")]
    [Range(0.01f, 1f)] public float glimpseThreshold = 0.2f;
    [Tooltip("Recognition speed multiplier at the maximum range of each vision cone, interpolated from 1 at zero distance.")]
    [Range(0f, 1f)] public float farRecognitionMultiplier = 0.4f;
    [Tooltip("Recognition speed multiplier at the edge of each vision cone, interpolated from 1 at its center. Combines with the distance multiplier.")]
    [Range(0f, 1f)] public float edgeRecognitionMultiplier = 0.5f;
    [Tooltip("Recognition fraction lost per second when the player is outside clear line of sight.")]
    [Min(0f)] public float recognitionDecayPerSecond = 1f;
    [Tooltip("Seconds an Active enemy can lose sight of the player before returning to Alert and investigating the last known position.")]
    [Min(0f)] public float lostSightTime = 3f;
    [Header("Proximity (suspicion, never visual recognition)")]
    [Tooltip("Distance in world units within which enough unobstructed body regions raise suspicion, regardless of vision cone angles. A single exposed region cannot bypass the required count.")]
    [Min(0f)] public float proximityRadius = 2.5f;
    [Tooltip("Suspicion points gained per second from player proximity while Unaware.")]
    [Min(0f)] public float unawareProximityPerSecond = 40f;
    [Tooltip("Suspicion points gained per second from player proximity while Alert. Proximity alone does not trigger Active.")]
    [Min(0f)] public float alertProximityPerSecond = 60f;
    [Header("Runtime debug (read only during play)")]
    [Tooltip("Runtime awareness state: Unaware, Alert (investigating), or Active (confirmed player).")]
    [SerializeField] private AwarenessState state;
    [Tooltip("Runtime suspicion while Unaware (0-100). Reaching 100 enters Alert.")]
    [SerializeField] private float unawareSuspicion;
    [Tooltip("Runtime suspicion while Alert (0-100). Decaying to zero returns the enemy to Unaware.")]
    [SerializeField] private float alertSuspicion;
    [Tooltip("Runtime visual recognition (0-1). Reaching 1 confirms the player and enters Active.")]
    [SerializeField] private float visualRecognition;
    [Tooltip("Runtime seconds since an Active enemy last saw the player. Resets when sight is regained or Alert is entered.")]
    [SerializeField] private float lostSightElapsed;
    [Tooltip("Whether enough distinct body regions are simultaneously inside either vision cone and unobstructed.")]
    [SerializeField] private bool hasLineOfSightToPlayer;
    [Tooltip("Whether enough distinct body regions are nearby and unobstructed, independently of vision cone angles.")]
    [SerializeField] private bool hasProximityAwareness;
    [Tooltip("Whether an investigation or pursuit waypoint is currently assigned.")]
    [SerializeField] private bool hasWaypoint;
    [Tooltip("Runtime world-space destination remembered for investigation or pursuit.")]
    [SerializeField] private Vector3 currentWaypoint;
    [Tooltip("Last world-space player position confirmed by full visual recognition, Active tracking, or player damage.")]
    [SerializeField] private Vector3 lastKnownPlayerPosition;
    [Tooltip("Whether any valid external noise has been heard since Awake; clearing a waypoint does not reset this flag.")]
    [SerializeField] private bool hasHeardNoise;
    [Tooltip("World-space origin of the most recently heard valid noise, even if it did not replace the current target.")]
    [SerializeField] private Vector3 lastHeardPosition;
    [Tooltip("Object that emitted the most recently heard valid noise. May be null.")]
    [SerializeField] private GameObject lastHeardSource;
    [Tooltip("Original intensity of the most recently heard valid noise, before distance attenuation or Alert sensitivity.")]
    [SerializeField] private float lastHeardIntensity;
    [Tooltip("Noise level category of the most recently heard valid noise.")]
    [SerializeField] private NoiseEmitter.NoiseLevel lastHeardLevel;
    [Tooltip("Remaining priority of the remembered target after decay. New sounds must meet or exceed this priority to replace it.")]
    [SerializeField] private float currentTargetSignificance;
    public AwarenessState State => state;
    public float UnawareSuspicion => unawareSuspicion;
    public float AlertSuspicion => alertSuspicion;
    public float VisualRecognition => visualRecognition;
    public float LostSightElapsed => lostSightElapsed;
    public bool HasLineOfSightToPlayer => hasLineOfSightToPlayer;
    public int VisibleRegionCount { get; private set; }
    public int RequiredVisibleRegions => Mathf.Clamp(requiredVisibleRegions, 1, 3);
    public BodyRegionVisibility GetRegionVisibility(PlayerVisibilityTargets.BodyRegion region)
    {
        int index = (int)region;
        return index >= 0 && index < 3 ? regionVisibility[index] : BodyRegionVisibility.Missing;
    }
    public bool TryGetRegionPosition(PlayerVisibilityTargets.BodyRegion region, out Vector3 position)
    {
        int index = (int)region;
        position = index >= 0 && index < 3 ? regionPositions[index] : Vector3.zero;
        return index >= 0 && index < 3 && hasRegionPosition[index];
    }
    // Debug ray endpoint only; movement consumes remembered CurrentWaypoint.
    public Vector3 VisionTargetPosition => player != null ? player.position + Vector3.up * targetHeight : lastKnownPlayerPosition;
    public bool HasProximityAwareness => hasProximityAwareness;
    public bool HasWaypoint => hasWaypoint;
    public Vector3 CurrentWaypoint => currentWaypoint;
    public Vector3 LastKnownPlayerPosition => lastKnownPlayerPosition;
    public bool HasHeardNoise => hasHeardNoise;
    public Vector3 LastHeardPosition => lastHeardPosition;
    public GameObject LastHeardSource => lastHeardSource;
    public float LastHeardIntensity => lastHeardIntensity;
    public NoiseEmitter.NoiseLevel LastHeardLevel => lastHeardLevel;
    public event Action<AwarenessState> StateChanged;
    public event Action<Vector3> DestinationChanged;
    public event Action<NoiseEmitter.NoiseEvent> HeardNoise;
    private float lastStimulusTime = float.NegativeInfinity;
    private float targetTime = float.NegativeInfinity;
    private float targetStrength;
    private bool hasCandidate;
    private Vector3 candidatePosition;
    private float recentNoiseStrength;
    private float lastNoiseWindowTime = float.NegativeInfinity;
    private Health health;
    private Transform cachedMovementPlayer;
    private PlayerMovement playerMovement;
    private Transform cachedVisibilityPlayer;
    private PlayerVisibilityTargets visibilityTargets;
    private CharacterController visibilityController;
    private readonly RaycastHit[] sightHits = new RaycastHit[32];
    private readonly BodyRegionVisibility[] regionVisibility = new BodyRegionVisibility[3];
    private readonly Vector3[] regionPositions = new Vector3[3];
    private readonly bool[] hasRegionPosition = new bool[3];

    private void Awake()
    {
        health = GetComponent<Health>();
        // Runtime state must never be restored from an accidental Inspector edit.
        state = AwarenessState.Unaware;
        unawareSuspicion = alertSuspicion = visualRecognition = lostSightElapsed = 0f;
        hasWaypoint = hasHeardNoise = false;
        if (player == null)
        {
            GameObject target = GameObject.FindGameObjectWithTag("Player");
            if (target != null) player = target.transform;
        }
    }
    private void OnEnable()
    {
        // Start listening for sounds and damage; OnDisable stops these notifications.
        NoiseEmitter.NoiseProduced += HearNoise;
        if (health != null) health.DamagedBy += OnDamagedBy;
    }
    private void OnDisable()
    {
        NoiseEmitter.NoiseProduced -= HearNoise;
        if (health != null) health.DamagedBy -= OnDamagedBy;
        ResetVisibility();
    }

    private void OnDamagedBy(GameObject source)
    {
        if (!isActiveAndEnabled || source == null) return;
        Transform attacker = source.transform;
        if (player != null && (attacker == player || attacker.IsChildOf(player)))
            attacker = player;
        else
        {
            var playerMovement = source.GetComponentInParent<PlayerMovement>();
            if (playerMovement == null) return;
            attacker = playerMovement.transform;
        }

        // A player hit reveals an exact position without requiring vision or hearing.
        player = attacker;
        lastKnownPlayerPosition = attacker.position;
        lostSightElapsed = 0f;
        visualRecognition = 1f;
        unawareSuspicion = 0f;
        alertSuspicion = 100f;
        lastStimulusTime = Time.time;
        RememberTarget(lastKnownPlayerPosition, 100f);
        SetWaypoint(lastKnownPlayerPosition);
        ChangeState(AwarenessState.Active);
    }
    private void Update()
    {
        // Each frame, check visibility before updating recognition, memory, and suspicion.
        float dt = Time.deltaTime;
        currentTargetSignificance = GetTargetSignificance();
        float recognitionWeight = EvaluateBodyVisibility();
        if (state == AwarenessState.Active)
        {
            if (hasLineOfSightToPlayer)
            {
                lostSightElapsed = 0f;
                visualRecognition = 1f;
                lastKnownPlayerPosition = player.position;
                SetWaypoint(lastKnownPlayerPosition);
            }
            else
            {
                // Keep the last seen destination while the lost-sight timer runs.
                visualRecognition = Mathf.MoveTowards(visualRecognition, 0f, recognitionDecayPerSecond * dt);
                lostSightElapsed += dt;
                if (lostSightElapsed >= lostSightTime)
                {
                    EnterAlert(100f);
                    RememberTarget(lastKnownPlayerPosition, 100f);
                    SetWaypoint(lastKnownPlayerPosition);
                }
            }
            return;
        }
        if (hasLineOfSightToPlayer)
        {
            lastStimulusTime = Time.time;
            if (cachedMovementPlayer != player)
            {
                cachedMovementPlayer = player;
                playerMovement = player.GetComponentInParent<PlayerMovement>();
            }
            float crouchMultiplier = playerMovement != null && playerMovement.IsCrouching
                ? Mathf.Clamp01(crouchingRecognitionMultiplier) : 1f;
            // Enough visible regions lets recognition build; 1 means fully recognized.
            float duration = state == AwarenessState.Unaware ? unawareRecognitionTime : alertRecognitionTime;
            visualRecognition = Mathf.Clamp01(visualRecognition + dt / Mathf.Max(0.01f, duration) * recognitionWeight * crouchMultiplier);
            if (visualRecognition >= 1f)
            {
                lastKnownPlayerPosition = player.position;
                lostSightElapsed = 0f;
                ChangeState(AwarenessState.Active);
                SetWaypoint(lastKnownPlayerPosition);
                return;
            }
            if (visualRecognition >= glimpseThreshold)
            {
                // Partly filled recognition starts an investigation before a confirmed chase.
                if (state == AwarenessState.Unaware) EnterAlert(initialAlertSuspicion);
                RememberTarget(player.position, 100f);
                SetWaypoint(player.position);
            }
        }
        else visualRecognition = Mathf.MoveTowards(visualRecognition, 0f, recognitionDecayPerSecond * dt);

        if (hasProximityAwareness)
        {
            lastStimulusTime = Time.time;
            AddSuspicion((state == AwarenessState.Unaware ? unawareProximityPerSecond : alertProximityPerSecond) * dt);
            // A nearby body supplies an investigation/turn intention, not confirmed chase memory.
            if (!hasLineOfSightToPlayer && (GetTargetSignificance() <= 60f || !hasWaypoint))
            {
                RememberTarget(player.position, 60f);
                SetWaypoint(player.position);
            }
        }
        // After a quiet period, suspicion fades and Lester can return to patrol.
        float delay = state == AwarenessState.Unaware ? unawareDecayDelay : alertDecayDelay;
        if (Time.time - lastStimulusTime >= delay)
        {
            if (state == AwarenessState.Unaware)
            {
                unawareSuspicion = Mathf.MoveTowards(unawareSuspicion, 0f, suspicionDecayPerSecond * dt);
                if (unawareSuspicion <= 0f && visualRecognition <= 0f)
                    ClearWaypoint();
            }
            else
            {
                alertSuspicion = Mathf.MoveTowards(alertSuspicion, 0f, suspicionDecayPerSecond * dt);
                if (alertSuspicion <= 0f)
                {
                    unawareSuspicion = visualRecognition = 0f;
                    ClearWaypoint();
                    ChangeState(AwarenessState.Unaware);
                }
            }
        }
    }
    public void HearNoise(NoiseEmitter.NoiseEvent noise)
    {
        // Sounds can raise suspicion even behind cover, but cannot confirm the player visually.
        if (!isActiveAndEnabled || state == AwarenessState.Active) return;
        if (noise.Source != null && (noise.Source.transform == transform ||
            noise.Source.transform.IsChildOf(transform))) return;
        float distance = Vector3.Distance(transform.position, noise.Position);
        if (distance >= hearingRadius || float.IsNaN(noise.Intensity) || float.IsInfinity(noise.Intensity)) return;
        float strength = noise.Intensity * (1f - distance / Mathf.Max(0.01f, hearingRadius));
        // Priority describes the sound itself; Alert sensitivity changes meter gain only.
        float suspicionGain = strength * (state == AwarenessState.Alert ? alertHearingMultiplier : 1f);
        if (strength <= 0f) return;
        hasHeardNoise = true;
        lastHeardPosition = noise.Position;
        lastHeardSource = noise.Source;
        lastHeardIntensity = noise.Intensity;
        lastHeardLevel = noise.Level;
        lastStimulusTime = Time.time;
        bool withinWindow = Time.time - lastNoiseWindowTime <= noisePriorityWindow;
        bool winsWindow = !withinWindow || strength >= recentNoiseStrength;
        if (!withinWindow) { recentNoiseStrength = strength; lastNoiseWindowTime = Time.time; }
        else recentNoiseStrength = Mathf.Max(recentNoiseStrength, strength);
        if (winsWindow && (!hasCandidate || strength >= GetTargetSignificance()))
        {
            RememberTarget(noise.Position, strength);
            if (state == AwarenessState.Alert) SetWaypoint(candidatePosition);
        }
        bool wasUnaware = state == AwarenessState.Unaware;
        AddSuspicion(suspicionGain);
        if (wasUnaware && state == AwarenessState.Alert && hasCandidate) SetWaypoint(candidatePosition);
        HeardNoise?.Invoke(noise);
    }
    private void AddSuspicion(float amount)
    {
        if (state == AwarenessState.Unaware)
        {
            unawareSuspicion = Mathf.Clamp(unawareSuspicion + amount, 0f, 100f);
            if (unawareSuspicion >= 100f) EnterAlert(initialAlertSuspicion);
        }
        else if (state == AwarenessState.Alert) alertSuspicion = Mathf.Clamp(alertSuspicion + amount, 0f, 100f);
    }
    private void EnterAlert(float initial)
    {
        alertSuspicion = Mathf.Clamp(initial, 0f, 100f);
        unawareSuspicion = 0f;
        lostSightElapsed = 0f;
        lastStimulusTime = Time.time;
        ChangeState(AwarenessState.Alert);
    }
    private float GetRecognitionWeight(float distance, float angle, float range, float coneAngle)
    {
        // Inspector settings can make distant players and cone-edge glimpses harder to recognize.
        float distanceWeight = Mathf.Lerp(1f, farRecognitionMultiplier, Mathf.Clamp01(distance / Mathf.Max(0.01f, range)));
        float angleWeight = Mathf.Lerp(1f, edgeRecognitionMultiplier, Mathf.Clamp01(angle / Mathf.Max(0.01f, coneAngle * 0.5f)));
        return distanceWeight * angleWeight;
    }
    private void ResetVisibility()
    {
        hasLineOfSightToPlayer = hasProximityAwareness = false;
        VisibleRegionCount = 0;
        for (int i = 0; i < 3; i++)
        {
            regionVisibility[i] = BodyRegionVisibility.Missing;
            hasRegionPosition[i] = false;
            regionPositions[i] = Vector3.zero;
        }
    }
    private float EvaluateBodyVisibility()
    {
        // Start fresh: a head seen earlier cannot combine with legs seen now.
        ResetVisibility();
        if (player == null) return 0f;
        if (cachedVisibilityPlayer != player)
        {
            cachedVisibilityPlayer = player;
            visibilityTargets = player.GetComponentInParent<PlayerVisibilityTargets>();
            visibilityController = player.GetComponentInParent<CharacterController>();
        }
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        int nearbyRegions = 0;
        float recognitionWeight = 0f;
        // Check head, torso, and legs separately in this same frame.
        for (int i = 0; i < 3; i++)
        {
            var region = (PlayerVisibilityTargets.BodyRegion)i;
            Vector3 point;
            bool available = visibilityTargets != null
                ? visibilityTargets.TryGetPosition(region, out point)
                : PlayerVisibilityTargets.TryGetFallbackPosition(player, visibilityController, region, out point);
            if (!available) continue;
            // Misconfigured duplicate points are one target, not multiple distinct body regions.
            bool duplicate = false;
            for (int previous = 0; previous < i; previous++)
                if (hasRegionPosition[previous] && (regionPositions[previous] - point).sqrMagnitude < 0.000001f)
                    duplicate = true;
            if (duplicate) continue;
            regionPositions[i] = point;
            hasRegionPosition[i] = true;
            Vector3 delta = point - transform.position;
            float distance = delta.magnitude;
            float angle = Vector3.Angle(forward, Vector3.ProjectOnPlane(delta, Vector3.up));
            // For vision, each point must fit the main cone or the close-range cone.
            bool inLongCone = distance <= visionRange && angle <= fieldOfView * 0.5f;
            bool inShortCone = shortVisionRange > 0f && distance <= shortVisionRange && angle <= shortFieldOfView * 0.5f;
            bool inCone = inLongCone || inShortCone;
            bool close = proximityRadius > 0f && distance <= proximityRadius;
            regionVisibility[i] = BodyRegionVisibility.OutsideVision;
            if (!inCone && !close) continue;
            bool clear = HasClearView(origin, point);
            if (close && clear) nearbyRegions++;
            if (!inCone) continue;
            regionVisibility[i] = clear ? BodyRegionVisibility.Visible : BodyRegionVisibility.Obstructed;
            if (!clear) continue;
            VisibleRegionCount++;
            float weight = inLongCone ? GetRecognitionWeight(distance, angle, visionRange, fieldOfView) : 0f;
            if (inShortCone) weight = Mathf.Max(weight, GetRecognitionWeight(distance, angle, shortVisionRange, shortFieldOfView));
            recognitionWeight += weight;
        }
        // By default, two of the three regions must pass together to count as visible.
        hasLineOfSightToPlayer = VisibleRegionCount >= RequiredVisibleRegions;
        // Nearby presence uses the same required count, even behind Lester; it adds suspicion only.
        hasProximityAwareness = nearbyRegions >= RequiredVisibleRegions;
        return VisibleRegionCount > 0 ? recognitionWeight / VisibleRegionCount : 0f;
    }
    private bool HasClearView(Vector3 origin, Vector3 point)
    {
        // A raycast is an invisible line from Lester's eyes to a body point, checking for cover.
        Vector3 delta = point - origin;
        float distance = delta.magnitude;
        if (distance <= 0.001f) return true;
        int count = Physics.RaycastNonAlloc(origin, delta / distance, sightHits, distance,
            obstacleMask, QueryTriggerInteraction.Ignore);
        // If the hit list fills up, assume blocked because a wall might be missing from the list.
        if (count == sightHits.Length) return false;
        Transform playerRoot = visibilityTargets != null ? visibilityTargets.transform :
            visibilityController != null ? visibilityController.transform : player;
        for (int i = 0; i < count; i++)
        {
            Transform hit = sightHits[i].transform;
            // Lester's body and the player's body should not count as walls.
            if (hit == transform || hit.IsChildOf(transform)) continue;
            if (hit == playerRoot || hit.IsChildOf(playerRoot)) continue;
            return false;
        }
        return true;
    }
    private float GetTargetSignificance()
    {
        return hasCandidate ? Mathf.Max(0f, targetStrength - Mathf.Max(0f, Time.time - targetTime) * targetPriorityDecayPerSecond) : 0f;
    }
    private void RememberTarget(Vector3 position, float strength)
    {
        candidatePosition = position;
        hasCandidate = true;
        targetStrength = strength;
        targetTime = Time.time;
        currentTargetSignificance = strength;
    }
    public void ClearWaypoint()
    {
        hasWaypoint = hasCandidate = false;
        currentTargetSignificance = targetStrength = recentNoiseStrength = 0f;
        targetTime = lastNoiseWindowTime = float.NegativeInfinity;
        candidatePosition = currentWaypoint = Vector3.zero;
    }
    private void SetWaypoint(Vector3 position)
    {
        // Save a destination for EnemyMovement; this does not move Lester directly.
        bool changed = !hasWaypoint || (currentWaypoint - position).sqrMagnitude > 0.000001f;
        currentWaypoint = position;
        hasWaypoint = true;
        if (changed) DestinationChanged?.Invoke(position);
    }
    private void ChangeState(AwarenessState next)
    {
        if (state == next) return;
        state = next;
        StateChanged?.Invoke(next);
    }
}
