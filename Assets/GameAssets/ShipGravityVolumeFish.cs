using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ShipGravityVolumeFish : NetworkBehaviour
{
    [SerializeField] private float _boundarySnapOffset = 0.35f;

    private readonly HashSet<PlayerFishNetStateMachine> _localEnterAuthorized = new HashSet<PlayerFishNetStateMachine>();
    private readonly HashSet<PlayerFishNetStateMachine> _localExitAuthorized = new HashSet<PlayerFishNetStateMachine>();
    private readonly HashSet<PlayerFishNetStateMachine> _serverEnterAuthorized = new HashSet<PlayerFishNetStateMachine>();
    private readonly HashSet<PlayerFishNetStateMachine> _serverExitAuthorized = new HashSet<PlayerFishNetStateMachine>();

    private new void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    public void AuthorizeLocal(PlayerFishNetStateMachine stateMachine, bool targetInsideShip)
    {
        if (stateMachine == null)
            return;

        if (targetInsideShip)
            _localEnterAuthorized.Add(stateMachine);
        else
            _localExitAuthorized.Add(stateMachine);
    }

    [Server]
    public void AuthorizeServer(PlayerFishNetStateMachine stateMachine, bool targetInsideShip)
    {
        if (stateMachine == null)
            return;

        if (targetInsideShip)
            _serverEnterAuthorized.Add(stateMachine);
        else
            _serverExitAuthorized.Add(stateMachine);
    }

    public void MoveAcrossBoundary(PlayerFishNetStateMachine stateMachine, bool targetInsideShip)
    {
        if (stateMachine == null)
            return;

        BlockCrossing(stateMachine.transform, stateMachine.rb, GetActorExtents(stateMachine.GetComponent<Collider>()), targetInsideShip);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerFishNetStateMachine stateMachine = other.GetComponentInParent<PlayerFishNetStateMachine>();
        if (stateMachine != null)
        {
            HandleLocalTransition(stateMachine);
            if (IsServerInitialized)
                HandleServerTransition(stateMachine);
            return;
        }

        DummyTetherPlayer dummy = other.GetComponentInParent<DummyTetherPlayer>();
        if (dummy != null)
            HandleDummyTransition(dummy);
    }

    private void OnTriggerStay(Collider other)
    {
        PlayerFishNetStateMachine stateMachine = other.GetComponentInParent<PlayerFishNetStateMachine>();
        if (stateMachine != null)
        {
            HandleLocalTransition(stateMachine);
            if (IsServerInitialized)
                HandleServerTransition(stateMachine);
            return;
        }

        DummyTetherPlayer dummy = other.GetComponentInParent<DummyTetherPlayer>();
        if (dummy != null)
            HandleDummyTransition(dummy);
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerFishNetStateMachine stateMachine = other.GetComponentInParent<PlayerFishNetStateMachine>();
        if (stateMachine != null)
        {
            HandlePlayerExit(stateMachine);
            return;
        }

        DummyTetherPlayer dummy = other.GetComponentInParent<DummyTetherPlayer>();
        if (dummy != null)
            HandleDummyExit(dummy);
    }

    private void HandlePlayerExit(PlayerFishNetStateMachine stateMachine)
    {
        if (stateMachine.IsSpawnBoundaryProtected)
            return;

        if (stateMachine.InShipGravity)
        {
            if (_localExitAuthorized.Remove(stateMachine))
                stateMachine.SetGravityTransitionCandidateLocal(this, false, false);
            else
            {
                stateMachine.SetGravityTransitionCandidateLocal(this, false, true);
                BlockCrossing(stateMachine.transform, stateMachine.rb, GetActorExtents(stateMachine.GetComponent<Collider>()), true);
            }
        }

        if (!IsServerInitialized)
            return;

        if (stateMachine.IsSpawnBoundaryProtected)
            return;

        if (stateMachine.InShipGravity)
        {
            if (_serverExitAuthorized.Remove(stateMachine))
                stateMachine.SetInShipGravityServer(false);
            else
            {
                stateMachine.SetGravityTransitionCandidateServer(this, false, true);
                BlockCrossing(stateMachine.transform, stateMachine.rb, GetActorExtents(stateMachine.GetComponent<Collider>()), true);
            }
        }
    }

    private void HandleDummyTransition(DummyTetherPlayer dummy)
    {
        if (dummy == null)
            return;

        if (!dummy.InShipGravity)
            BlockCrossing(dummy.transform, dummy.Body, GetActorExtents(dummy.GetComponent<Collider>()), false);
    }

    private void HandleDummyExit(DummyTetherPlayer dummy)
    {
        if (dummy == null)
            return;

        if (dummy.InShipGravity)
            BlockCrossing(dummy.transform, dummy.Body, GetActorExtents(dummy.GetComponent<Collider>()), true);
    }

    private void HandleLocalTransition(PlayerFishNetStateMachine stateMachine)
    {
        if (stateMachine.IsSpawnBoundaryProtected)
            return;

        if (!stateMachine.InShipGravity)
        {
            if (_localEnterAuthorized.Remove(stateMachine))
                stateMachine.SetGravityTransitionCandidateLocal(this, true, false);
            else
            {
                stateMachine.SetGravityTransitionCandidateLocal(this, true, true);
                BlockCrossing(stateMachine.transform, stateMachine.rb, GetActorExtents(stateMachine.GetComponent<Collider>()), false);
            }
        }
    }

    [Server]
    private void HandleServerTransition(PlayerFishNetStateMachine stateMachine)
    {
        if (stateMachine.IsSpawnBoundaryProtected)
            return;

        if (!stateMachine.InShipGravity)
        {
            if (_serverEnterAuthorized.Remove(stateMachine))
                stateMachine.SetInShipGravityServer(true);
            else
            {
                stateMachine.SetGravityTransitionCandidateServer(this, true, true);
                BlockCrossing(stateMachine.transform, stateMachine.rb, GetActorExtents(stateMachine.GetComponent<Collider>()), false);
            }
        }
    }

    private void BlockCrossing(Transform actorTransform, Rigidbody actorBody, Vector3 actorExtents, bool keepInside)
    {
        Collider volumeCollider = GetComponent<Collider>();
        if (volumeCollider == null || actorTransform == null)
            return;

        Vector3 worldPosition = actorTransform.position;

        if (volumeCollider is BoxCollider boxCollider)
        {
            Vector3 snappedPosition = GetBoxBoundaryPosition(boxCollider, worldPosition, actorExtents, keepInside);
            actorTransform.position = snappedPosition;
        }
        else
        {
            Vector3 closestPoint = volumeCollider.ClosestPoint(worldPosition);
            Vector3 direction = worldPosition - closestPoint;
            if (direction.sqrMagnitude < 0.0001f)
                direction = actorTransform.forward.sqrMagnitude > 0.0001f ? actorTransform.forward : Vector3.forward;

            direction.Normalize();
            float extent = Mathf.Max(0.1f, Mathf.Max(actorExtents.x, actorExtents.z));
            Vector3 offset = direction * ((keepInside ? -1f : 1f) * (extent + _boundarySnapOffset));
            offset.y = 0f;
            actorTransform.position = closestPoint + offset;
        }

        if (actorBody != null)
            actorBody.velocity = Vector3.zero;
    }

    private Vector3 GetBoxBoundaryPosition(BoxCollider boxCollider, Vector3 worldPosition, Vector3 actorExtents, bool keepInside)
    {
        Vector3 localPoint = boxCollider.transform.InverseTransformPoint(worldPosition) - boxCollider.center;
        Vector3 halfSize = boxCollider.size * 0.5f;

        float dx = halfSize.x - Mathf.Abs(localPoint.x);
        float dz = halfSize.z - Mathf.Abs(localPoint.z);
        bool snapX = dx <= dz;

        if (snapX)
        {
            float sign = Mathf.Approximately(localPoint.x, 0f) ? 1f : Mathf.Sign(localPoint.x);
            float extent = Mathf.Max(0.1f, actorExtents.x);
            localPoint.x = sign * (keepInside ? halfSize.x - extent - _boundarySnapOffset : halfSize.x + extent + _boundarySnapOffset);
        }
        else
        {
            float sign = Mathf.Approximately(localPoint.z, 0f) ? 1f : Mathf.Sign(localPoint.z);
            float extent = Mathf.Max(0.1f, actorExtents.z);
            localPoint.z = sign * (keepInside ? halfSize.z - extent - _boundarySnapOffset : halfSize.z + extent + _boundarySnapOffset);
        }

        return boxCollider.transform.TransformPoint(localPoint + boxCollider.center);
    }

    private static Vector3 GetActorExtents(Collider actorCollider)
    {
        if (actorCollider != null)
            return actorCollider.bounds.extents;

        return new Vector3(0.4f, 0.9f, 0.4f);
    }
}
