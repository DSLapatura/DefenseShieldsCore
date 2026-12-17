using ProtoBuf;

namespace DefenseShields
{
    [ProtoContract]
    public sealed class DataSupportSettings : PacketBase
    {
        [ProtoMember(1)] public SupportSettingsValues Settings;
        public DataSupportSettings() { }
        public DataSupportSettings(long id, SupportSettingsValues settings) : base(id) { Settings = settings; }
        public override bool Received(bool isServer)
        {
            Entity?.GameLogic?.GetAs<ShieldSupportBlock>()?.UpdateSupportSettings(Settings, isServer ? SenderId : 0);
            return false;
        }
    }

    [ProtoContract]
    public sealed class DataSupportState : PacketBase
    {
        [ProtoMember(1)] public SupportStateValues State;
        public DataSupportState() { }
        public DataSupportState(long id, SupportStateValues state) : base(id) { State = state; }
        public override bool Received(bool isServer)
        {
            if (!isServer) Entity?.GameLogic?.GetAs<ShieldSupportBlock>()?.UpdateSupportState(State);
            return false;
        }
    }
}
