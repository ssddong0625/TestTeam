using UnityEngine;
using FishNet.Managing;

public class NetworkBoot : MonoBehaviour
{
    void Start()
    {
        var nm = FindFirstObjectByType<NetworkManager>();
        if (nm == null)
        {
            Debug.LogError("NetworkManager를 씬에서 못 찾았어!");
            return;
        }

        // Host = Server + Client 같이 시작
        nm.ServerManager.StartConnection();
        nm.ClientManager.StartConnection();

        Debug.Log("Host 시작 시도함 (Server + Client)");
    }
}