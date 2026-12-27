using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CityNavigation;
using RealisticStreetDropIns;

public class IntersectionZone : MonoBehaviour
{
    [Header("Intersection Rules")]
    [Tooltip("How long (in seconds) a vehicle stops at the intersection before proceeding.")]
    public float stopDuration = 2.5f;

    [Tooltip("Radius (in meters) of the turning arc for background StreetRouteMover_Mod vehicles.")]
    public float turnRadius = 4.5f;

    [Tooltip("If enabled, the autonomous pilot car also waits stopDuration even when the box is empty.")]
    public bool applyStopDurationToPilot = true;

    [Header("Filtering")]
    [Tooltip("Layers that obey the FIFO queue.")]
    public LayerMask vehicleLayers;

    private bool IsOnVehicleLayer(GameObject obj) => (vehicleLayers.value & (1 << obj.layer)) != 0;
    private sealed class TrackedVehicle
    {
        public GameObject root;
        public int ticket;
        public int colliderCount;
        public StreetRouteMover_Mod mover;
        public AutonomousNavigationController pilot;
        public Coroutine waitRoutine;
    }

    private readonly struct WaitEntry
    {
        public readonly GameObject root;
        public readonly int ticket;

        public WaitEntry(GameObject root, int ticket)
        {
            this.root = root;
            this.ticket = ticket;
        }
    }

    private readonly Queue<WaitEntry> waitQueue = new Queue<WaitEntry>();
    private readonly Dictionary<GameObject, TrackedVehicle> trackedVehicles = new Dictionary<GameObject, TrackedVehicle>();

    private int nextTicket = 1;
    private TrackedVehicle activeEntry;

    private void Update()
    {
        // Safety net if the active vehicle is destroyed or disabled without firing OnTriggerExit
        if (activeEntry != null && (!activeEntry.root || !activeEntry.root.activeInHierarchy))
        {
            RemoveVehicle(activeEntry, "INACTIVE");
        }
    }

    private void OnDisable()
    {
        foreach (TrackedVehicle entry in trackedVehicles.Values)
        {
            if (entry.mover)
                entry.mover.OnStateReset -= HandleMoverReset;

            if (entry.waitRoutine != null)
            {
                StopCoroutine(entry.waitRoutine);
                entry.waitRoutine = null;
            }

            if (entry.pilot)
                entry.pilot.ClearSpeedLimit(this);
        }

        trackedVehicles.Clear();
        waitQueue.Clear();
        activeEntry = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log($"[PHYSICS TRIGGER] {other.gameObject.name} touched intersection {gameObject.name}");

        GameObject root = FindVehicleRoot(other, requireActiveComponent: true,
            out AutonomousNavigationController pilot,
            out StreetRouteMover_Mod mover);

        if (root == null) return;

        // Ignore extra child colliders belonging to a vehicle already inside the box
        if (trackedVehicles.TryGetValue(root, out TrackedVehicle existing))
        {
            existing.colliderCount++;
            return;
        }

        // Pedestrians (not on the Vehicle layer):
        // run stop & turn immediately, but skip the FIFO queue and lock.
        if (mover && !IsOnVehicleLayer(other.gameObject) && !IsOnVehicleLayer(root))
        {
            mover.StartCoroutine(mover.StopWaitAndTurn(
                stopDuration,
                mover.preferredTurn,
                turnRadius
            ));
            return;
        }

        TrackedVehicle entry = new TrackedVehicle
        {
            root = root,
            ticket = nextTicket++,
            colliderCount = 1,
            mover = mover,
            pilot = pilot
        };

        if (entry.mover)
            entry.mover.OnStateReset += HandleMoverReset;

        trackedVehicles[root] = entry;
        waitQueue.Enqueue(new WaitEntry(root, entry.ticket));
        Debug.Log($"[QUEUE] Enqueued {root.name} (ticket #{entry.ticket}, in box/waiting: {trackedVehicles.Count})");

        TryPromoteNext();

        if (entry.mover)
        {
            entry.mover.StartCoroutine(entry.mover.StopWaitAndTurn(
                stopDuration,
                entry.mover.preferredTurn,
                turnRadius,
                canProceed: () => IsAuthorized(entry.root, entry.ticket)
            ));
        }
        else if (entry.pilot)
        {
            bool mustStop = (applyStopDurationToPilot && stopDuration > 0f)
                            || !IsAuthorized(entry.root, entry.ticket);

            if (mustStop)
            {
                entry.pilot.SetSpeedLimit(this, 0f);
                entry.waitRoutine = StartCoroutine(HoldPilotUntilTurn(entry));
            }
            else
            {
                Debug.Log($"[PILOT GO] {root.name} (ticket #{entry.ticket}) intersection clear, proceeding");
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        GameObject root = FindVehicleRoot(other, requireActiveComponent: false, out _, out _);
        if (root == null || !trackedVehicles.TryGetValue(root, out TrackedVehicle entry)) return;

        entry.colliderCount--;
        if (entry.colliderCount > 0) return;

        RemoveVehicle(entry, "EXIT");
    }

    private IEnumerator HoldPilotUntilTurn(TrackedVehicle entry)
    {
        if (applyStopDurationToPilot && stopDuration > 0f)
        {
            yield return new WaitForSeconds(stopDuration);
        }

        yield return new WaitUntil(() => !IsStillTracked(entry) || IsAuthorized(entry.root, entry.ticket));

        if (IsStillTracked(entry) && entry.pilot)
        {
            entry.pilot.ClearSpeedLimit(this);
            Debug.Log($"[PILOT GO] {entry.root.name} (ticket #{entry.ticket}) cleared to cross {gameObject.name}");
        }

        entry.waitRoutine = null;
    }

    private void HandleMoverReset(StreetRouteMover_Mod mover)
    {
        if (!mover) return;
        if (trackedVehicles.TryGetValue(mover.gameObject, out TrackedVehicle entry))
        {
            RemoveVehicle(entry, "RESET");
        }
    }

    private void RemoveVehicle(TrackedVehicle entry, string reason)
    {
        if (!trackedVehicles.TryGetValue(entry.root, out TrackedVehicle current) || current.ticket != entry.ticket)
            return;

        trackedVehicles.Remove(entry.root);

        if (entry.mover)
            entry.mover.OnStateReset -= HandleMoverReset;

        if (entry.waitRoutine != null)
        {
            StopCoroutine(entry.waitRoutine);
            entry.waitRoutine = null;
        }

        if (entry.pilot)
            entry.pilot.ClearSpeedLimit(this);

        if (activeEntry != null && activeEntry.ticket == entry.ticket)
        {
            string label = entry.root ? entry.root.name : "<destroyed>";
            Debug.Log($"[{reason}] {label} (ticket #{entry.ticket}) released intersection {gameObject.name}");
            activeEntry = null;
            TryPromoteNext();
        }
    }

    private void TryPromoteNext()
    {
        if (activeEntry != null) return;

        while (waitQueue.Count > 0)
        {
            WaitEntry next = waitQueue.Dequeue();
            if (next.root
                && next.root.activeInHierarchy
                && trackedVehicles.TryGetValue(next.root, out TrackedVehicle entry)
                && entry.ticket == next.ticket)
            {
                activeEntry = entry;
                Debug.Log($"[GO] {next.root.name} (ticket #{next.ticket}) holds intersection {gameObject.name}");
                return;
            }
        }
    }

    private bool IsStillTracked(TrackedVehicle entry)
    {
        return entry.root
               && trackedVehicles.TryGetValue(entry.root, out TrackedVehicle current)
               && current.ticket == entry.ticket;
    }

    private bool IsAuthorized(GameObject root, int ticket)
    {
        return activeEntry != null && activeEntry.root == root && activeEntry.ticket == ticket;
    }

    private static GameObject FindVehicleRoot(
        Collider other,
        bool requireActiveComponent,
        out AutonomousNavigationController pilot,
        out StreetRouteMover_Mod mover)
    {
        pilot = other.GetComponentInParent<AutonomousNavigationController>();
        if (requireActiveComponent && pilot && !pilot.isActiveAndEnabled) pilot = null;

        mover = !pilot ? other.GetComponentInParent<StreetRouteMover_Mod>() : null;
        if (requireActiveComponent && mover && !mover.isActiveAndEnabled) mover = null;

        if (pilot) return pilot.gameObject;
        if (mover) return mover.gameObject;
        return null;
    }
}