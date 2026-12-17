using System;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.Game.EntityComponents;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.ObjectBuilders.Definitions;
using VRage.Utils;

namespace DefenseShields
{
    // Power belongs to the physical block, so multiple capabilities share one demand.
    internal sealed class SupportPowerSink
    {
        private static readonly MyDefinitionId Electricity = new MyDefinitionId(typeof(MyObjectBuilder_GasProperties), "Electricity");
        internal readonly MyResourceSinkComponent Sink;
        internal readonly bool OwnsSink;
        private readonly Func<bool> _enabled;
        private readonly Func<float> _originalInput;
        private readonly float _originalMax;
        private readonly bool _addedElectricity;
        private float _requiredPower;

        internal SupportPowerSink(MyResourceSinkComponent sink, Func<bool> enabled, MyCubeBlock parent = null)
        {
            _enabled = enabled;
            OwnsSink = sink == null;
            Sink = sink ?? new MyResourceSinkComponent();
            var info = new MyResourceSinkInfo
            {
                ResourceTypeId = Electricity,
                MaxRequiredInput = 0.02f,
                RequiredInputFunc = RequiredInput
            };
            if (OwnsSink) Sink.Init(MyStringHash.GetOrCompute("Utility"), info, parent);
            else if (!Sink.AcceptedResources.Contains(Electricity))
            {
                _addedElectricity = true;
                Sink.AddType(ref info);
            }
            else
            {
                _originalMax = Sink.MaxRequiredInputByType(Electricity);
                // Preserve the controller/native block callback when both use this block.
                _originalInput = Sink.SetRequiredInputFuncByType(Electricity, RequiredInput);
            }
        }

        internal void Require(float requiredPower)
        {
            _requiredPower = Math.Max(_requiredPower, requiredPower);
            Sink.SetMaxRequiredInputByType(Electricity, Math.Max(0.02f, _originalMax + _requiredPower));
            Update();
        }

        private float RequiredInput()
        {
            return (_originalInput != null ? _originalInput() : 0f) + (_enabled() ? _requiredPower : 0f);
        }

        internal void Update() { Sink.Update(); }

        internal void Restore()
        {
            if (OwnsSink) return;
            if (_addedElectricity)
            {
                var electricity = Electricity;
                Sink.RemoveType(ref electricity);
            }
            else
            {
                Sink.SetRequiredInputFuncByType(Electricity, _originalInput);
                Sink.SetMaxRequiredInputByType(Electricity, _originalMax);
                Sink.Update();
            }
        }
    }
}
