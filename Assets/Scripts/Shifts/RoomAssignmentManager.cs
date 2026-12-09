using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Shifts
{
    public class RoomAssignmentManager : NetworkBehaviour
    {
        [Serializable]
        public struct RoomSlot
        {
            public int roomIndex;
            public string roomName;
            public BedInteractable bed;
            public int assignedClientId;
        }

        public static RoomAssignmentManager Instance { get; private set; }

        [SerializeField] private List<RoomSlot> rooms = new List<RoomSlot>();

        private static readonly SyncTypeSettings RoomSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncList<int> RoomOwners = new SyncList<int>(RoomSyncSettings);

        public IReadOnlyList<RoomSlot> Rooms => rooms;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            DiscoverRoomsIfNeeded();
            RoomOwners.OnChange += HandleRoomOwnersChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            RoomOwners.OnChange -= HandleRoomOwnersChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            DiscoverRoomsIfNeeded();

            RoomOwners.Clear();
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomSlot slot = rooms[i];
                slot.assignedClientId = -1;
                rooms[i] = slot;
                if (slot.bed != null)
                    slot.bed.SetAssignedOwner(-1);
                RoomOwners.Add(-1);
            }

            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            DiscoverRoomsIfNeeded();
            SyncBedsFromOwners();
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped && conn != null)
                ReleaseRoomForClient(conn.ClientId);
        }

        private void HandleRoomOwnersChanged(SyncListOperation op, int index, int oldItem, int newItem, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            SyncBedsFromOwners();
        }

        private void DiscoverRoomsIfNeeded()
        {
            if (rooms != null && rooms.Count > 0)
            {
                bool allValid = true;
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (rooms[i].bed == null)
                    {
                        allValid = false;
                        break;
                    }
                }
                if (allValid)
                    return;
            }

            rooms = new List<RoomSlot>();
            BedInteractable[] found = FindObjectsByType<BedInteractable>(FindObjectsSortMode.None);
            Array.Sort(found, (a, b) =>
            {
                Vector3 pa = a.transform.position;
                Vector3 pb = b.transform.position;
                int cmpX = Mathf.RoundToInt(pa.x * 10f).CompareTo(Mathf.RoundToInt(pb.x * 10f));
                if (cmpX != 0)
                    return cmpX;
                int cmpZ = Mathf.RoundToInt(pa.z * 10f).CompareTo(Mathf.RoundToInt(pb.z * 10f));
                if (cmpZ != 0)
                    return cmpZ;
                return string.CompareOrdinal(a.gameObject.name, b.gameObject.name);
            });

            for (int i = 0; i < found.Length; i++)
            {
                rooms.Add(new RoomSlot
                {
                    roomIndex = i,
                    roomName = $"Room {i + 1}",
                    bed = found[i],
                    assignedClientId = -1
                });
            }
        }

        private void SyncBedsFromOwners()
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                int ownerId = i < RoomOwners.Count ? RoomOwners[i] : -1;
                RoomSlot slot = rooms[i];
                slot.assignedClientId = ownerId;
                rooms[i] = slot;
                if (slot.bed != null)
                    slot.bed.SetAssignedOwner(ownerId);
            }
        }

        public int AssignRoomForClient(int clientId)
        {
            if (IsSpawned && !IsServerInitialized)
                return -1;

            DiscoverRoomsIfNeeded();
            if (rooms.Count == 0)
                return -1;

            int existing = GetRoomIndexForClient(clientId);
            if (existing >= 0)
                return existing;

            List<int> available = new List<int>(rooms.Count);
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].assignedClientId < 0)
                    available.Add(i);
            }

            int chosenIdx = available.Count > 0
                ? available[UnityEngine.Random.Range(0, available.Count)]
                : UnityEngine.Random.Range(0, rooms.Count);

            RoomSlot slot = rooms[chosenIdx];
            slot.assignedClientId = clientId;
            rooms[chosenIdx] = slot;
            if (slot.bed != null)
                slot.bed.SetAssignedOwner(clientId);

            if (IsSpawned && chosenIdx < RoomOwners.Count)
                RoomOwners[chosenIdx] = clientId;

            return chosenIdx;
        }

        public void ReleaseRoomForClient(int clientId)
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].assignedClientId == clientId)
                {
                    RoomSlot slot = rooms[i];
                    slot.assignedClientId = -1;
                    rooms[i] = slot;
                    if (slot.bed != null)
                        slot.bed.SetAssignedOwner(-1);

                    if (IsSpawned && i < RoomOwners.Count)
                        RoomOwners[i] = -1;
                }
            }
        }

        public int GetRoomIndexForClient(int clientId)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].assignedClientId == clientId)
                    return i;
            }
            return -1;
        }

        public BedInteractable GetBedForClient(int clientId)
        {
            int idx = GetRoomIndexForClient(clientId);
            return GetBedByRoomIndex(idx);
        }

        public BedInteractable GetBedByRoomIndex(int roomIndex)
        {
            DiscoverRoomsIfNeeded();
            if (roomIndex < 0 || roomIndex >= rooms.Count)
                return null;
            return rooms[roomIndex].bed;
        }

        public string GetRoomName(int roomIndex)
        {
            if (roomIndex >= 0 && roomIndex < rooms.Count && !string.IsNullOrEmpty(rooms[roomIndex].roomName))
                return rooms[roomIndex].roomName;
            return $"Room {roomIndex + 1}";
        }
    }
}
