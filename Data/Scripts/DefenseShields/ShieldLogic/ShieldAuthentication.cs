namespace DefenseShields
{
    public partial class DefenseShields
    {
        internal string ShieldFrequency = "";
        private uint _authenticationRevision;

        internal void RefreshAuthenticationContext()
        {
            if (Shield == null) return;
            var frequency = ShieldCustomData.Refresh(Shield).ShieldFrequency;
            var revision = AuthenticationRegistry.Revision;
            if (frequency == ShieldFrequency && revision == _authenticationRevision) return;
            ShieldFrequency = frequency; _authenticationRevision = revision;
            if (_allInited) CleanWebEnts(true);
        }
    }
}
