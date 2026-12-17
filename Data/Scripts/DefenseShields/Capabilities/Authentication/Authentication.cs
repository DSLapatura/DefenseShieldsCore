using System;
using System.Collections.Generic;
using static DefenseShields.DS_Structure;

namespace DefenseShields
{
    public sealed class ShieldAuthenticationCapability : ShieldLinkedCapability
    {
        internal ShieldAuthenticationDef Definition { get { return _def.Authentication; } }
        protected override bool ValidDefinition { get { return Definition != null; } }
        protected override bool RequiresController { get { return false; } }
        protected override string CapabilityName { get { return "Authentication"; } }
        internal bool IsSelected { get { return Selected; } }
        protected override bool Selected { get { return AuthenticationRegistry.IsSelected(this); } }
        protected override void RegisterSource(ShieldGridComponent comp) 
        { 
            AuthenticationRegistry.Register(this); 
        }
        protected override void UnregisterSource(ShieldGridComponent comp) 
        { 
            AuthenticationRegistry.Unregister(this); 
        }
        protected override void Synchronize(bool force) 
        { 
            ShieldCustomData.Refresh(Block); 
        }

        internal static Dictionary<long, AuthenticationCredential> Resolve(IEnumerable<AuthenticationSource> sources)
        {
            var result = new Dictionary<long, AuthenticationCredential>();
            foreach (var source in sources)
                foreach (var grid in source.GridIds ?? new long[0])
                {
                    AuthenticationCredential old;
                    if (!result.TryGetValue(grid, out old) || ShieldProjectionCapability.TakesPrecedence(source.ApplyPriority, source.SourceId, old.ApplyPriority, old.SourceId))
                        result[grid] = new AuthenticationCredential { SourceId = source.SourceId, ApplyPriority = source.ApplyPriority, Frequency = source.Frequency ?? "" };
                }
            return result;
        }

        internal static bool Matches(string accessFrequency, string shieldFrequency)
        { return !string.IsNullOrEmpty(accessFrequency) && !string.IsNullOrEmpty(shieldFrequency) && string.Equals(accessFrequency, shieldFrequency, StringComparison.Ordinal); }
    }

    internal struct AuthenticationSource
    {
        internal long SourceId;
        internal int ApplyPriority;
        internal string Frequency;
        internal long[] GridIds;
    }

    internal struct AuthenticationCredential
    {
        internal long SourceId;
        internal int ApplyPriority;
        internal string Frequency;
    }
}
