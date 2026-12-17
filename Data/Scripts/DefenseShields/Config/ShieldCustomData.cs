using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI;

namespace DefenseShields
{
    [Flags]
    internal enum ShieldConfigRole { None = 0, Controller = 1, Authentication = 2 }

    internal sealed class ShieldFrequencyConfig
    {
        internal string ShieldFrequency = "";
        internal string AccessFrequency = "";
        internal string Error = "";
    }

    // The line protocol is shared by terminal input and Programmable Blocks. No legacy raw-password fallback.
    internal static class ShieldCustomDataDocument
    {
        private const string ShieldKey = "[ShieldFrequency]";
        private const string AccessKey = "[AccessFrequency]";

        private static bool ReadKey(string line, string key, out string value, out bool valid)
        {
            value = ""; valid = false;
            line = line.Trim();
            if (!line.StartsWith(key, StringComparison.Ordinal)) return false;
            var rest = line.Substring(key.Length).TrimStart();
            valid = rest.StartsWith("=", StringComparison.Ordinal);
            if (valid) value = rest.Substring(1).Trim();
            return true;
        }

        internal static string EnsureKeys(string raw, ShieldConfigRole roles)
        {
            raw = raw ?? "";
            bool shield = false, access = false;
            foreach (var line in raw.Split('\n'))
            {
                string value; bool valid;
                shield |= ReadKey(line, ShieldKey, out value, out valid);
                access |= ReadKey(line, AccessKey, out value, out valid);
            }
            var text = new StringBuilder(raw);
            if ((roles & ShieldConfigRole.Controller) != 0 && !shield) Append(text, ShieldKey);
            if ((roles & ShieldConfigRole.Authentication) != 0 && !access) Append(text, AccessKey);
            return text.ToString();
        }

        private static void Append(StringBuilder text, string key)
        {
            if (text.Length != 0 && text[text.Length - 1] != '\n') text.Append('\n');
            text.Append(key).Append('=');
        }

        internal static ShieldFrequencyConfig Parse(string raw, ShieldConfigRole roles)
        {
            var result = new ShieldFrequencyConfig();
            int shieldCount = 0, accessCount = 0;
            bool shieldValid = true, accessValid = true;
            foreach (var line in (raw ?? "").Split('\n'))
            {
                string value; bool valid;
                if ((roles & ShieldConfigRole.Controller) != 0 && ReadKey(line, ShieldKey, out value, out valid))
                { shieldCount++; shieldValid &= valid; result.ShieldFrequency = value; }
                if ((roles & ShieldConfigRole.Authentication) != 0 && ReadKey(line, AccessKey, out value, out valid))
                { accessCount++; accessValid &= valid; result.AccessFrequency = value; }
            }
            if ((roles & ShieldConfigRole.Controller) != 0 && (shieldCount != 1 || !shieldValid))
            { result.ShieldFrequency = ""; result.Error += "Invalid or duplicate [ShieldFrequency]. "; }
            if ((roles & ShieldConfigRole.Authentication) != 0 && (accessCount != 1 || !accessValid))
            { result.AccessFrequency = ""; result.Error += "Invalid or duplicate [AccessFrequency]. "; }
            return result;
        }
    }

    internal static class ShieldCustomData
    {
        private sealed class Entry
        {
            internal IMyTerminalBlock Block;
            internal string Raw;
            internal ShieldConfigRole Roles;
            internal ShieldFrequencyConfig Config;
        }
        private static readonly Dictionary<long, Entry> Entries = new Dictionary<long, Entry>();
        internal static uint Revision { get; private set; }

        internal static ShieldConfigRole Roles(IMyTerminalBlock block)
        {
            var roles = ShieldConfigRole.None;
            if (block == null) return roles;
            var subtype = block.BlockDefinition.SubtypeName;
            if (DefenseShieldInit.ShieldControllerDefinitions.ContainsKey(subtype)) roles |= ShieldConfigRole.Controller;
            DS_Structure.ShieldSupportBlockDefinition support;
            if (DefenseShieldInit.ShieldSupportBlockDefinitions.TryGetValue(subtype, out support) && support.Authentication != null) roles |= ShieldConfigRole.Authentication;
            return roles;
        }

        internal static ShieldFrequencyConfig Refresh(IMyTerminalBlock block)
        {
            var roles = Roles(block);
            if (roles == ShieldConfigRole.None) return new ShieldFrequencyConfig();
            var raw = block.CustomData ?? "";
            if (MyAPIGateway.Multiplayer.IsServer)
            {
                var ensured = ShieldCustomDataDocument.EnsureKeys(raw, roles);
                if (ensured != raw) { block.CustomData = ensured; raw = ensured; }
            }
            Entry entry;
            if (!Entries.TryGetValue(block.EntityId, out entry))
            {
                entry = new Entry { Block = block };
                Entries.Add(block.EntityId, entry);
                block.AppendingCustomInfo += AppendInfo;
            }
            if (entry.Config == null || entry.Raw != raw || entry.Roles != roles)
            {
                var parsed = ShieldCustomDataDocument.Parse(raw, roles);
                var changed = entry.Config == null || entry.Roles != roles || entry.Config.ShieldFrequency != parsed.ShieldFrequency ||
                    entry.Config.AccessFrequency != parsed.AccessFrequency || entry.Config.Error != parsed.Error;
                entry.Raw = raw; entry.Roles = roles;
                entry.Config = parsed;
                if (changed) Revision++;
            }
            return entry.Config;
        }

        internal static void RefreshAll()
        {
            var closed = new List<long>();
            foreach (var entry in new List<Entry>(Entries.Values))
            {
                if (entry.Block.MarkedForClose || entry.Block.Closed) closed.Add(entry.Block.EntityId);
                else Refresh(entry.Block);
            }
            foreach (var id in closed) { Entries[id].Block.AppendingCustomInfo -= AppendInfo; Entries.Remove(id); Revision++; }
        }

        private static void AppendInfo(IMyTerminalBlock block, StringBuilder text)
        {
            Entry entry;
            if (Entries.TryGetValue(block.EntityId, out entry) && !string.IsNullOrEmpty(entry.Config?.Error))
                text.AppendLine().Append("Shield configuration: ").AppendLine(entry.Config.Error);
        }

        internal static void Clear()
        {
            foreach (var entry in Entries.Values) entry.Block.AppendingCustomInfo -= AppendInfo;
            Entries.Clear(); Revision = 0;
        }
    }
}
