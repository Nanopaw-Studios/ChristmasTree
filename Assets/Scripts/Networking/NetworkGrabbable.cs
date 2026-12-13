using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace ChristmasTree.Networking
{
    public enum NetAttachMode : byte
    {
        Loose = 0,
        Held = 1,
        Socket = 2,
        FreeSurface = 3
    }

    [Serializable]
    public struct NetItemState : IEquatable<NetItemState>
    {
        public NetAttachMode Mode;
        public int HolderClientId;
        public string SocketId;
        public int FreeParentNetId;
        public string FreeParentPath;
        public Vector3 LocalPos;
        public Quaternion LocalRot;

        public bool Equals(NetItemState other)
        {
            return Mode == other.Mode
                && HolderClientId == other.HolderClientId
                && string.Equals(SocketId, other.SocketId, StringComparison.Ordinal)
                && FreeParentNetId == other.FreeParentNetId
                && string.Equals(FreeParentPath, other.FreeParentPath, StringComparison.Ordinal)
                && LocalPos.Equals(other.LocalPos)
                && LocalRot.Equals(other.LocalRot);
        }
    }

    [RequireComponent(typeof(GrabbableItem))]
    public class NetworkGrabbable : NetworkBehaviour
    {
        [SerializeField] private GrabbableItem grabbableItem;
        [SerializeField] private Rigidbody rb;

        private static readonly SyncTypeSettings StateSyncSettings = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public static event Action<int, GrabbableItem> OnServerItemAttached;

        public readonly SyncVar<NetItemState> SyncedState = new SyncVar<NetItemState>(StateSyncSettings);

        private PlayerGrabber _pendingRequester;

        private void Awake()
        {
            if (grabbableItem == null)
                grabbableItem = GetComponent<GrabbableItem>();
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            SyncedState.OnChange += OnSyncedStateChanged;
        }

        private void OnDestroy()
        {
            SyncedState.OnChange -= OnSyncedStateChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;

            ApplyPhysicsAuthority(SyncedState.Value);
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
            ApplyStateLocally(SyncedState.Value);
        }

        public override void OnOwnershipClient(NetworkConnection prevOwner)
        {
            base.OnOwnershipClient(prevOwner);
            ApplyPhysicsAuthority(SyncedState.Value);
        }

        private void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (!IsServerInitialized || args.ConnectionState != RemoteConnectionState.Stopped)
                return;

            NetItemState cur = SyncedState.Value;
            if (cur.Mode == NetAttachMode.Held && cur.HolderClientId == conn.ClientId)
            {
                RemoveOwnership();
                SyncedState.Value = new NetItemState
                {
                    Mode = NetAttachMode.Loose,
                    HolderClientId = -1
                };
                if (grabbableItem != null)
                    grabbableItem.ReleaseLoose(Vector3.zero, Vector3.zero);
            }
        }

        public void RequestGrab(PlayerGrabber requester)
        {
            _pendingRequester = requester;
            RequestGrabServerRpc();
        }

        public void RequestRelease(Vector3 velocity, Vector3 angularVelocity)
        {
            RequestReleaseServerRpc(velocity, angularVelocity);
        }

        public void RequestReleaseAtPose(Vector3 worldPos, Quaternion worldRot)
        {
            RequestReleaseAtPoseServerRpc(worldPos, worldRot);
        }

        public void RequestAttachSocket(AttachSocket socket)
        {
            if (socket == null)
                return;
            RequestAttachSocketServerRpc(socket.SocketId);
        }

        public void RequestAttachFree(Transform surfaceParent, Vector3 worldPos, Quaternion worldRot)
        {
            if (surfaceParent == null || !TryEncodeParent(surfaceParent, out int parentNetId, out string relPath))
            {
                RequestAttachFreeServerRpc(-1, string.Empty, worldPos, worldRot);
                return;
            }

            Vector3 localPos = surfaceParent.InverseTransformPoint(worldPos);
            Quaternion localRot = Quaternion.Inverse(surfaceParent.rotation) * worldRot;
            RequestAttachFreeServerRpc(parentNetId, relPath, localPos, localRot);
        }

        public void ServerAssignGrabbedTo(NetworkConnection targetConn)
        {
            if (!IsServerInitialized || targetConn == null || !targetConn.IsActive)
                return;

            GiveOwnership(targetConn);
            SyncedState.Value = new NetItemState
            {
                Mode = NetAttachMode.Held,
                HolderClientId = targetConn.ClientId
            };
            TargetConfirmGrabRpc(targetConn);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestGrabServerRpc(NetworkConnection sender = null)
        {
            if (sender == null || !sender.IsActive)
                return;

            NetItemState cur = SyncedState.Value;
            if (cur.Mode == NetAttachMode.Held && Owner != null && Owner.IsActive && Owner.ClientId != sender.ClientId)
                return;

            GiveOwnership(sender);
            SyncedState.Value = new NetItemState
            {
                Mode = NetAttachMode.Held,
                HolderClientId = sender.ClientId
            };

            TargetConfirmGrabRpc(sender);
        }

        [TargetRpc]
        private void TargetConfirmGrabRpc(NetworkConnection target)
        {
            PlayerGrabber grabber = _pendingRequester;
            _pendingRequester = null;

            if (grabber == null)
                grabber = FindLocalOwnerGrabber();

            if (grabber != null && grabbableItem != null)
                grabber.CompleteNetworkedPickup(grabbableItem);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestReleaseServerRpc(Vector3 velocity, Vector3 angularVelocity, NetworkConnection sender = null)
        {
            if (Owner != null && Owner.IsValid && sender != null && Owner.ClientId != sender.ClientId)
                return;

            RemoveOwnership();
            SyncedState.Value = new NetItemState
            {
                Mode = NetAttachMode.Loose,
                HolderClientId = -1
            };

            if (grabbableItem != null)
                grabbableItem.ReleaseLoose(velocity, angularVelocity);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestReleaseAtPoseServerRpc(Vector3 worldPos, Quaternion worldRot, NetworkConnection sender = null)
        {
            if (Owner != null && Owner.IsValid && sender != null && Owner.ClientId != sender.ClientId)
                return;

            RemoveOwnership();
            SyncedState.Value = new NetItemState
            {
                Mode = NetAttachMode.Loose,
                HolderClientId = -1
            };

            if (grabbableItem != null)
                grabbableItem.ReleaseLooseAtPose(worldPos, worldRot);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestAttachSocketServerRpc(string socketId, NetworkConnection sender = null)
        {
            if (Owner != null && Owner.IsValid && sender != null && Owner.ClientId != sender.ClientId)
                return;

            AttachSocket socket = FindSocketById(socketId);
            if (socket == null || grabbableItem == null || !socket.CanAccept(grabbableItem))
                return;

            RemoveOwnership();
            SyncedState.Value = new NetItemState
            {
                Mode = NetAttachMode.Socket,
                HolderClientId = -1,
                SocketId = socketId
            };
            OnServerItemAttached?.Invoke(sender != null ? sender.ClientId : -1, grabbableItem);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestAttachFreeServerRpc(int parentNetId, string relPath, Vector3 localPos, Quaternion localRot, NetworkConnection sender = null)
        {
            if (Owner != null && Owner.IsValid && sender != null && Owner.ClientId != sender.ClientId)
                return;

            bool isWorldRoot = parentNetId < 0 && string.IsNullOrEmpty(relPath);
            Transform parentTf = isWorldRoot ? null : ResolveParent(parentNetId, relPath);
            if ((!isWorldRoot && parentTf == null) || grabbableItem == null)
                return;

            RemoveOwnership();
            SyncedState.Value = new NetItemState
            {
                Mode = NetAttachMode.FreeSurface,
                HolderClientId = -1,
                FreeParentNetId = parentNetId,
                FreeParentPath = relPath,
                LocalPos = localPos,
                LocalRot = localRot
            };
            OnServerItemAttached?.Invoke(sender != null ? sender.ClientId : -1, grabbableItem);
        }

        private void OnSyncedStateChanged(NetItemState prev, NetItemState next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;

            ApplyStateLocally(next);
        }

        private void ApplyStateLocally(NetItemState state)
        {
            if (grabbableItem == null)
                return;

            switch (state.Mode)
            {
                case NetAttachMode.Loose:
                    if (grabbableItem.State != GrabbableItem.ItemState.Loose)
                        grabbableItem.ReleaseLoose(Vector3.zero, Vector3.zero);
                    break;

                case NetAttachMode.Held:
                    if (!IsOwner && grabbableItem.State != GrabbableItem.ItemState.Held)
                        grabbableItem.BeginHold(null, null);
                    break;

                case NetAttachMode.Socket:
                    AttachSocket sock = FindSocketById(state.SocketId);
                    if (sock != null && grabbableItem.CurrentSocket != sock)
                        grabbableItem.AttachTo(sock);
                    break;

                case NetAttachMode.FreeSurface:
                    if (state.FreeParentNetId < 0 && string.IsNullOrEmpty(state.FreeParentPath))
                    {
                        if (grabbableItem.State == GrabbableItem.ItemState.Attached
                            && grabbableItem.transform.parent == null
                            && (grabbableItem.transform.position - state.LocalPos).sqrMagnitude < 0.0004f)
                        {
                            break;
                        }
                        grabbableItem.AttachFreeToSurface(null, state.LocalPos, state.LocalRot);
                    }
                    else
                    {
                        Transform parentTf = ResolveParent(state.FreeParentNetId, state.FreeParentPath);
                        if (parentTf != null)
                        {
                            Vector3 worldPos = parentTf.TransformPoint(state.LocalPos);
                            Quaternion worldRot = parentTf.rotation * state.LocalRot;
                            if (grabbableItem.State == GrabbableItem.ItemState.Attached
                                && grabbableItem.transform.parent == parentTf
                                && (grabbableItem.transform.position - worldPos).sqrMagnitude < 0.0004f)
                            {
                                break;
                            }
                            grabbableItem.AttachFreeToSurface(parentTf, worldPos, worldRot);
                        }
                    }
                    break;
            }

            ApplyPhysicsAuthority(state);
        }

        private void ApplyPhysicsAuthority(NetItemState state)
        {
            if (rb == null)
                return;

            switch (state.Mode)
            {
                case NetAttachMode.Loose:
                    rb.isKinematic = !IsServerInitialized;
                    rb.useGravity = IsServerInitialized;
                    rb.interpolation = rb.isKinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                    break;

                case NetAttachMode.Held:
                    rb.isKinematic = !IsOwner;
                    rb.useGravity = false;
                    rb.interpolation = rb.isKinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                    break;

                case NetAttachMode.Socket:
                case NetAttachMode.FreeSurface:
                    rb.isKinematic = true;
                    rb.interpolation = RigidbodyInterpolation.None;
                    break;
            }
        }

        private AttachSocket FindSocketById(string socketId)
        {
            if (string.IsNullOrEmpty(socketId))
                return null;

            var tracker = FindAnyObjectByType<TreeStateTracker>();
            if (tracker == null)
                return null;

            var all = tracker.GetAllSockets();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && string.Equals(all[i].SocketId, socketId, StringComparison.Ordinal))
                    return all[i];
            }
            return null;
        }

        private static PlayerGrabber FindLocalOwnerGrabber()
        {
            var players = FindObjectsByType<NetworkElfPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && players[i].IsOwner)
                    return players[i].GetComponent<PlayerGrabber>();
            }
            return null;
        }

        private static bool TryEncodeParent(Transform target, out int netId, out string relPath)
        {
            netId = 0;
            relPath = string.Empty;

            NetworkObject nob = target.GetComponentInParent<NetworkObject>();
            if (nob == null)
                return false;

            netId = nob.ObjectId;
            if (target == nob.transform)
                return true;

            var sb = new System.Text.StringBuilder();
            Transform cur = target;
            while (cur != null && cur != nob.transform)
            {
                if (sb.Length > 0)
                    sb.Insert(0, '/');
                sb.Insert(0, cur.name);
                cur = cur.parent;
            }
            relPath = sb.ToString();
            return true;
        }

        private Transform ResolveParent(int netId, string relPath)
        {
            NetworkObject nob = null;
            if (IsServerInitialized && ServerManager != null && ServerManager.Objects.Spawned.TryGetValue(netId, out NetworkObject sNob))
                nob = sNob;
            else if (ClientManager != null && ClientManager.Objects.Spawned.TryGetValue(netId, out NetworkObject cNob))
                nob = cNob;

            if (nob == null)
                return null;

            if (string.IsNullOrEmpty(relPath))
                return nob.transform;

            return nob.transform.Find(relPath);
        }
    }
}
