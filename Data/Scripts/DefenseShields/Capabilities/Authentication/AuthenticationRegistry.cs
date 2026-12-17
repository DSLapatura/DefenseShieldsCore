using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;

namespace DefenseShields
{
    internal static class AuthenticationRegistry
    {
        private static readonly HashSet<ShieldAuthenticationCapability> Sources = new HashSet<ShieldAuthenticationCapability>();
        private static Dictionary<long, AuthenticationCredential> _snapshot = new Dictionary<long, AuthenticationCredential>();
        private static HashSet<long> _selected = new HashSet<long>();
        private static uint _lastRefresh = uint.MaxValue, _customDataRevision;
        private static bool _dirty;
        internal static uint Revision { get; private set; }

        internal static void Register(ShieldAuthenticationCapability source) { if (Sources.Add(source)) _dirty = true; }
        internal static void Unregister(ShieldAuthenticationCapability source) { if (Sources.Remove(source)) _dirty = true; }
        internal static bool IsSelected(ShieldAuthenticationCapability source) { return _selected.Contains(source.Block.EntityId); }
        internal static bool Authenticates(IMyCubeGrid grid, string shieldFrequency)
        {
            AuthenticationCredential credential;
            var snapshot = _snapshot;
            return grid != null && snapshot.TryGetValue(grid.EntityId, out credential) && AuthenticationPolicy.Matches(credential.Frequency, shieldFrequency);
        }

        internal static void Refresh()
        {
            if (Session.Instance == null) return;
            ShieldCustomData.RefreshAll();
            var tick = Session.Instance.Tick;
            var configChanged = _customDataRevision != ShieldCustomData.Revision;
            if (!_dirty && !configChanged && _lastRefresh != uint.MaxValue && tick - _lastRefresh < 10) return;
            _lastRefresh = tick; _customDataRevision = ShieldCustomData.Revision; _dirty = false;
            var sources = new List<AuthenticationSource>();
            foreach (var cap in new List<ShieldAuthenticationCapability>(Sources))
            {
                if (cap.Block == null || cap.Block.MarkedForClose) continue;
                var server = MyAPIGateway.Multiplayer.IsServer;
                if (server ? !cap.RefreshAvailability() : !cap.blockComp.SupportState.AuthenticationAvailable) continue;
                var grids = new List<IMyCubeGrid>();
                if (cap.Definition.IncludeMechanicalSubgrids) MyAPIGateway.GridGroups.GetGroup(cap.Block.CubeGrid, GridLinkTypeEnum.Mechanical, grids);
                if (!grids.Contains(cap.Block.CubeGrid)) grids.Add(cap.Block.CubeGrid);
                var ids = new List<long>();
                foreach (var grid in grids) if (!grid.MarkedForClose) ids.Add(grid.EntityId);
                sources.Add(new AuthenticationSource { SourceId = cap.Block.EntityId, ApplyPriority = cap.Definition.ApplyPriority,
                    Frequency = ShieldCustomData.Refresh(cap.Block).AccessFrequency, GridIds = ids.ToArray() });
            }
            var next = AuthenticationPolicy.Resolve(sources);
            var changed = configChanged || next.Count != _snapshot.Count;
            if (!changed)
                foreach (var pair in next)
                {
                    AuthenticationCredential old;
                    if (!_snapshot.TryGetValue(pair.Key, out old) || old.SourceId != pair.Value.SourceId || old.Frequency != pair.Value.Frequency) { changed = true; break; }
                }
            var selected = new HashSet<long>();
            foreach (var credential in next.Values) selected.Add(credential.SourceId);
            // Publish whole snapshots; parallel collision classification only reads them.
            _snapshot = next; _selected = selected;
            if (changed) Revision++;
        }

        internal static void Clear()
        {
            Sources.Clear(); _snapshot = new Dictionary<long, AuthenticationCredential>(); _selected = new HashSet<long>();
            _lastRefresh = uint.MaxValue; _customDataRevision = Revision = 0; _dirty = false;
        }
    }
}
