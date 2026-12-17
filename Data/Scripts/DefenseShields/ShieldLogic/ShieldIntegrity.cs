using System.Collections.Generic;
using Sandbox.Game.Entities;
using DefenseShields.Support;

namespace DefenseShields
{
    public partial class DefenseShields
    {
        private HashSet<MyCubeGrid> _integrityGrids = new HashSet<MyCubeGrid>();

        internal static void RefreshIntegritySelection(MyProtectors protectors)
        {
            DefenseShields selected = null;
            foreach (var shield in protectors.IntegrityShields.Keys)
            {
                if (shield.Entity == null || shield.Entity.MarkedForClose || shield.DsState?.State == null ||
                    !shield.DsState.State.ReInforce || !shield.DsState.State.Online || shield.DsState.State.Lowered)
                { byte ignored; protectors.IntegrityShields.TryRemove(shield, out ignored); continue; }
                var state = shield.DsState.State;
                if (selected == null || ProjectionPolicy.TakesPrecedence(state.IntegrityPriority, state.IntegritySourceId,
                    selected.DsState.State.IntegrityPriority, selected.DsState.State.IntegritySourceId) ||
                    state.IntegrityPriority == selected.DsState.State.IntegrityPriority && state.IntegritySourceId == selected.DsState.State.IntegritySourceId &&
                    shield.Entity.EntityId < selected.Entity.EntityId) selected = shield;
            }
            protectors.IntegrityShield = selected;
        }

        internal void RefreshIntegrityProtection(uint tick)
        {
            if (Session.Instance == null) return;
            if (DsState?.State == null || ShieldComp == null || MyGrid == null || Entity.MarkedForClose ||
                !DsState.State.ReInforce || !DsState.State.Online || DsState.State.Lowered)
            { RemoveIntegrityProtection(); return; }
            var current = new HashSet<MyCubeGrid>(ShieldComp.SubGrids.Keys);
            current.Add(MyGrid);
            foreach (var old in _integrityGrids) if (!current.Contains(old)) UnregisterIntegrityGrid(old);
            foreach (var grid in current)
            {
                if (grid.MarkedForClose) continue;
                MyProtectors protectors;
                if (!Session.Instance.GlobalProtect.TryGetValue(grid, out protectors))
                {
                    protectors = Session.ProtSets.Get(); protectors.Init(LogicSlot, tick);
                    if (!Session.Instance.GlobalProtect.TryAdd(grid, protectors))
                    { Session.ProtSets.Return(protectors); protectors = Session.Instance.GlobalProtect[grid]; }
                }
                protectors.IntegrityShields[this] = 0;
                RefreshIntegritySelection(protectors);
            }
            _integrityGrids = current;
        }

        private void UnregisterIntegrityGrid(MyCubeGrid grid)
        {
            MyProtectors protectors;
            if (!Session.Instance.GlobalProtect.TryGetValue(grid, out protectors)) return;
            byte ignored; protectors.IntegrityShields.TryRemove(this, out ignored);
            RefreshIntegritySelection(protectors);
        }

        internal void RemoveIntegrityProtection()
        {
            if (Session.Instance != null) foreach (var grid in _integrityGrids) UnregisterIntegrityGrid(grid);
            _integrityGrids.Clear();
        }
    }
}
