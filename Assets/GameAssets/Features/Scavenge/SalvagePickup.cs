using FishNet;
using FishNet.Object;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class SalvagePickup : NetworkBehaviour
{
    [SerializeField] private int _scrapAmount = 1;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServerInitialized)
            return;

        PlayerFishNetStateMachine player = other.GetComponentInParent<PlayerFishNetStateMachine>();
        if (player == null)
            return;

        player.TryCollectScrap(_scrapAmount);
        InstanceFinder.ServerManager.Despawn(NetworkObject);
    }
}
