using System.Collections.Concurrent;
using System.Collections.Generic;
using Sandbox.Game.Entities;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.Entity;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

using DefenseShields.Support;

namespace DefenseShields
{
    public partial class BlockAnimation
    {
        public IMyTerminalBlock Block;
        public DS_Structure.ShieldBlockAnimDef AnimationDef;
        public Color EmissiveColor;
        public float EmissiveIntensityMultiplier = 0.1f;
        string AnimSubpartName;
        string EmissiveMaterialName;

        public bool BlockAnimationActive = false;

        private bool _compact = true;

        internal MyEntitySubpart SubpartRotor;
        private int _count = -1;

        private int RotationTime;
        private int TranslationTime;
        private int AnimationLoop;
        private int EmissiveIntensity;

        #region Block Animation

        public BlockAnimation(IMyTerminalBlock block, DS_Structure.ShieldBlockAnimDef animDef, float emissiveIntensityMultiplier = 0.1f)
        {
            Block = block;
            EmissiveIntensityMultiplier = emissiveIntensityMultiplier;
            AnimationDef = animDef;
            AnimSubpartName = AnimationDef?.AnimSubpartName ?? "";
            EmissiveMaterialName = AnimationDef?.EmiissiveMaterialName ?? "Emissive";
            _compact = string.IsNullOrWhiteSpace(AnimationDef?.AnimSubpartName);
        }

        public void BlockReset(bool clearAnimation)
        {
            if (!_compact && SubpartRotor == null)
            {
                Block.TryGetSubpart(AnimSubpartName, out SubpartRotor);
                if (SubpartRotor == null) return;
            }
            else if (!_compact)
            {
                if (SubpartRotor.Closed && !Block.TryGetSubpart(AnimSubpartName, out SubpartRotor)) return;
            }

            if (clearAnimation)
            {
                RotationTime = 0;
                TranslationTime = 0;
                AnimationLoop = 0;
                EmissiveIntensity = 0;

                if (!_compact)
                {
                    var rotationMatrix = Matrix.CreateRotationY(0);
                    var matrix = rotationMatrix * Matrix.CreateTranslation(0, 0, 0);
                    SubpartRotor.PositionComp.SetLocalMatrix(ref matrix, null, true);
                    SubpartRotor.SetEmissiveParts(EmissiveMaterialName, Color.Transparent, 0);
                }
                else Block.SetEmissiveParts(EmissiveMaterialName, Color.Transparent, 0);
            }

            //if (Session.Enforced.Debug == 3) Log.Line($"AnimationReset: [EmitterType: {Definition.Name} - Compact({_compact})] - Tick:{_tick.ToString()} - EmitterId [{Emitter.EntityId}]");
        }

        public void BlockMoveAnimation()
        {
            if (!BlockAnimationActive) return;
            if (MyAPIGateway.Utilities.IsDedicated || MyAPIGateway.Session?.Player?.Character == null || !UtilsStatic.DistanceCheck(Block, 1000)) return;
            var blockCam = Block.PositionComp.WorldVolume;
            if (!MyAPIGateway.Session.Camera.IsInFrustum(ref blockCam)) return;
            _count = (_count + 1) % 60;

            if (_compact)
            {
                if (_count == 0) EmissiveIntensity = 2;
                if (_count < 30) EmissiveIntensity += 1;
                else EmissiveIntensity -= 1;
                Block.SetEmissiveParts(EmissiveMaterialName, EmissiveColor, EmissiveIntensityMultiplier * EmissiveIntensity);
                return;
            }

            if (!Block.NeedsWorldMatrix) Block.NeedsWorldMatrix = true;

            if (SubpartRotor == null || SubpartRotor.Closed) BlockReset(false);
            if (SubpartRotor == null || SubpartRotor.Closed) return;

            int translationTimeMax = System.Math.Max(2, AnimationDef?.SubpartAnimMoveTime ?? 600);
            float rotationSpeed = AnimationDef?.SubpartAnimRotationSpeed ?? 0.025f;

            RotationTime -= 1;
            if (AnimationLoop == 0) TranslationTime = 0;
            if (AnimationLoop + 1 < translationTimeMax / 2) TranslationTime += 1;
            else TranslationTime -= 1;
            if (_count == 0) EmissiveIntensity = 2;
            if (_count < 30) EmissiveIntensity += 1;
            else EmissiveIntensity -= 1;

            var rotationMatrix = Matrix.CreateRotationY(rotationSpeed * RotationTime);
            var matrix = rotationMatrix * Matrix.CreateTranslation(0, AnimationDef?.SubpartAnimMoveOffset * TranslationTime ?? 0, 0);

            SubpartRotor.PositionComp.SetLocalMatrix(ref matrix, null, true);
            SubpartRotor.SetEmissiveParts(EmissiveMaterialName, EmissiveColor, EmissiveIntensityMultiplier * EmissiveIntensity);

            if (AnimationLoop++ == translationTimeMax - 1) AnimationLoop = 0;
        }
        #endregion

    }
}
