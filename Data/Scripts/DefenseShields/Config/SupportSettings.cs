using System;
using ProtoBuf;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using DefenseShields.Support;

namespace DefenseShields
{
    public partial class ShieldSupportBlock
    {
        internal static readonly Guid SettingsStorageGuid = new Guid("85BBB4F5-4FB9-4230-BEEF-BB79C9811514");
        internal SupportSettingsValues SupportSettings = new SupportSettingsValues();
        internal SupportStateValues SupportState = new SupportStateValues();
        private DS_Structure.ShieldSupportBlockDefinition _supportDefinition;
        private uint _lastSupportSync;
        private bool _supportSynced;

        private void InitializeSupportSettings(DS_Structure.ShieldSupportBlockDefinition definition)
        {
            _supportDefinition = definition;
            SupportSettings.EwarEnabled = definition.EwarProtection?.Enabled?.DefaultValue ?? false;
            SupportSettings.IntegrityEnabled = definition.IntegrityProtection?.Enabled?.DefaultValue ?? false;
            try
            {
                string raw;
                if (Entity.Storage != null && Entity.Storage.TryGetValue(SettingsStorageGuid, out raw) && !string.IsNullOrEmpty(raw))
                    SupportSettings = MyAPIGateway.Utilities.SerializeFromBinary<SupportSettingsValues>(Convert.FromBase64String(raw)) ?? SupportSettings;
                else if (Entity.Storage != null && Entity.Storage.TryGetValue(Session.Instance.ModulatorSettingsGuid, out raw) && !string.IsNullOrEmpty(raw))
                {
                    var old = MyAPIGateway.Utilities.SerializeFromBinary<ModulatorSettingsValues>(Convert.FromBase64String(raw));
                    if (old != null) { SupportSettings.EwarEnabled = old.EmpEnabled; SupportSettings.IntegrityEnabled = old.ReInforceEnabled; }
                }
            }
            catch (Exception ex) { Log.Line("Support settings load: " + ex); }
            SupportSettings = SupportSettingsPolicy.Normalize(definition, SupportSettings);
        }

        private void SaveSupportSettings()
        {
            if (_supportDefinition == null || !MyAPIGateway.Multiplayer.IsServer) return;
            if (Entity.Storage == null) Entity.Storage = new MyModStorageComponent();
            Entity.Storage[SettingsStorageGuid] = Convert.ToBase64String(MyAPIGateway.Utilities.SerializeToBinary(SupportSettings));
        }

        internal void CommitSupportSettings(SupportSettingsValues settings)
        {
            var block = Entity as IMyTerminalBlock;
            if (block == null || !block.HasLocalPlayerAccess() || _supportDefinition == null) return;
            if (MyAPIGateway.Multiplayer.IsServer) UpdateSupportSettings(settings);
            else
            {
                SupportSettings = SupportSettingsPolicy.Normalize(_supportDefinition, settings);
                MyAPIGateway.Multiplayer.SendMessageToServer(Session.PACKET_ID,
                    MyAPIGateway.Utilities.SerializeToBinary(new DataSupportSettings(Entity.EntityId, SupportSettings)));
            }
        }

        internal void UpdateSupportSettings(SupportSettingsValues settings, ulong sender = 0)
        {
            if (settings == null || _supportDefinition == null) return;
            if (MyAPIGateway.Multiplayer.IsServer)
            {
                if (sender != 0)
                {
                    var identity = MyAPIGateway.Players.TryGetIdentityId(sender);
                    if (identity == 0 || !((IMyTerminalBlock)Entity).HasPlayerAccess(identity)) return;
                }
                var version = SupportSettings.MId + 1;
                SupportSettings = SupportSettingsPolicy.Normalize(_supportDefinition, settings);
                SupportSettings.MId = version;
                SaveSupportSettings();
                Session.Instance.PacketizeToClientsInRange((IMyFunctionalBlock)Entity, new DataSupportSettings(Entity.EntityId, SupportSettings));
                GetCapability<ShieldEwarProtectionCapability>()?.LinkedController?.RefreshSupportCapabilities();
                GetCapability<ShieldIntegrityProtectionCapability>()?.LinkedController?.RefreshSupportCapabilities();
            }
            else if (settings.MId >= SupportSettings.MId) SupportSettings = SupportSettingsPolicy.Normalize(_supportDefinition, settings);
            ((IMyTerminalBlock)Entity).RefreshCustomInfo();
        }

        internal void UpdateSupportState(SupportStateValues state)
        { if (!MyAPIGateway.Multiplayer.IsServer && state != null && state.MId > SupportState.MId) SupportState = state; }

        private void SynchronizeSupport()
        {
            if (Session.Instance == null || !MyAPIGateway.Multiplayer.IsServer || _supportDefinition == null) return;
            var ewar = GetCapability<ShieldEwarProtectionCapability>();
            var integrity = GetCapability<ShieldIntegrityProtectionCapability>();
            var authentication = GetCapability<ShieldAuthenticationCapability>();
            if (ewar == null && integrity == null && authentication == null) return;
            var next = new SupportStateValues {
                EwarAvailable = ewar?.Available ?? false, EwarSelected = ewar?.IsSelected ?? false,
                IntegrityAvailable = integrity?.Available ?? false, IntegritySelected = integrity?.IsSelected ?? false,
                AuthenticationAvailable = authentication?.Available ?? false, AuthenticationSelected = authentication?.IsSelected ?? false };
            var force = !_supportSynced || Session.Instance.Tick - _lastSupportSync >= 180;
            if (!force && next.Same(SupportState)) return;
            next.MId = SupportState.MId + 1; SupportState = next;
            if (force) { _lastSupportSync = Session.Instance.Tick; _supportSynced = true; }
            Session.Instance.PacketizeToClientsInRange((IMyFunctionalBlock)Entity, new DataSupportState(Entity.EntityId, SupportState));
            if (force) Session.Instance.PacketizeToClientsInRange((IMyFunctionalBlock)Entity, new DataSupportSettings(Entity.EntityId, SupportSettings));
        }
    }
}
