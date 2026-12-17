using System.Collections.Generic;
using ProtoBuf;
using System.ComponentModel;
using VRageMath;


namespace DefenseShields
{
	public class DS_Structure
	{
		[ProtoContract]
		public class DS_ContainerDefinition
		{
			[ProtoMember(1)] public string ModPath;
			[ProtoMember(2)] public ShieldControllerDefinition[] ShieldControllerDefs;
			[ProtoMember(3)] public ShieldSupportBlockDefinition[] ShieldSupportBlockDefs;
		}


		#region ShieldBlocks
		[ProtoContract]
		public class ShieldControllerDefinition
		{
			[ProtoMember(1)] public string BlockSubtypeId;

			[ProtoMember(2)] public ShieldEnforcementsDef Enforcements = new ShieldEnforcementsDef();
			[ProtoMember(3)] public ShieldConfigurationsDef Configurations = new ShieldConfigurationsDef();
			[ProtoMember(4)] public ShieldHeatDef Heat = new ShieldHeatDef();
			[ProtoMember(5)] public ShieldVisualsDef Visuals = new ShieldVisualsDef();
			[ProtoMember(6)] public ShieldEnhancedVisualsDef EnhancedVisuals = new ShieldEnhancedVisualsDef();

			[ProtoMember(99)] public int Priority = 0;
		}

		[ProtoContract]
		public class ShieldSupportBlockDefinition
		{
			[ProtoMember(1)] public string BlockSubtypeId;
			[ProtoMember(2)] public string[] ControllerSubtypeIds = null;
			[ProtoMember(3)] public float RequiredPowerMW = 0.01f;

			[ProtoMember(4)] public ShieldBlockAnimDef BlockAnim = new ShieldBlockAnimDef();

			[ProtoMember(5)] public ShieldEffectDef[] Effects = new ShieldEffectDef[0];

			[ProtoMember(6)] public ShieldProjectionDef Projection = null;
			[ProtoMember(7)] public ShieldModulationDef Modulation = null;
			[ProtoMember(8)] public ShieldEwarProtectionDef EwarProtection = null;
			[ProtoMember(9)] public ShieldIntegrityProtectionDef IntegrityProtection = null;
			[ProtoMember(10)] public ShieldAuthenticationDef Authentication = null;


			[ProtoMember(99)] public int Priority = 0;
		}


		[ProtoContract]
		public class ShieldO2GeneratorDefinition
		{
			[ProtoMember(1)] public string BlockSubtypeId;
			[ProtoMember(2)] public string[] ControllerSubtypeIds = null;
		}

		#endregion

		#region ShieldFields

		[ProtoContract]
		public class ShieldEnforcementsDef
		{
			[ProtoMember(1)] public bool Override = true;//true will override default values in DefenseShields config, false will multiply default values

			[ProtoMember(2)] public float BaseScaler = 175f;
			[ProtoMember(3)] public float HeatScaler = 0.001f;
			[ProtoMember(4)] public float BlockScaler = 1f;
			[ProtoMember(5)] public float HpsEfficiency = 0.3333333f;
			[ProtoMember(6)] public float MaintenanceCost = 0.5f;
			[ProtoMember(7)] public float PowerScaler = 1f;
			[ProtoMember(8)] public float OverloadTime = 2700;
			[ProtoMember(9)] public float MwPerCell = 16f;
			[ProtoMember(10)] public float MaxHP = float.MaxValue;
			[ProtoMember(11)] public float MinHP = 0f;
			[ProtoMember(12)] public float MaxRecharge = float.MaxValue;
			[ProtoMember(13)] public float MinRecharge = 0f;
		}

		[ProtoContract]
		public class ShieldConfigurationsDef
		{
			[ProtoMember(2)] public bool DamageBlocks = true;

			[ProtoMember(3)] public bool AllowFortify = true;
			[ProtoMember(4)] public float FortifySpeedLimit = 15;

			[ProtoMember(5)] public bool AllowShunting = true;
			[ProtoMember(6)] public string[] AlwaysRedirectedFaces;

			[ProtoMember(7)] public Dictionary<string, float> BlockEnergyDensityMultiplier;


			[ProtoMember(9)] public float PenetrationStart = 20f;
			//[ProtoMember(10)] public float AutoManagePenetrationStart = 40f;
			//[ProtoMember(11)] public float AutoManageModeEfficiency = 0.75f;
			//[ProtoMember(12)] public float AutoManageHpModifier = 0.9f;
			//[ProtoMember(13)] public float AutoManageHeatScalerModifier = 2f;

			[ProtoMember(14)] public bool GrantProtectionOnAuthenticatedEntry = true;

			[ProtoMember(15)] public float DensityCompensationFactor = 0;
			[ProtoMember(16)] public float KineticDamageModifier = 1;
			[ProtoMember(17)] public float EnergyDamageModifier = 1;
			[ProtoMember(18)] public float RadiusModifier = 1;
			[ProtoMember(19)] public float MassModifier = 1;
		}

		[ProtoContract]
		public class ShieldHeatDef
		{
			[ProtoMember(1)] public bool EnableHeatLevelJump = false;
			[ProtoMember(2)] public ShieldHeatAccumulatorType HeatAccumulatorType = ShieldHeatAccumulatorType.Clear;
			[ProtoMember(3)] public bool EnableImmediateHeatCycle = true;
			[ProtoMember(4)] public bool InterruptHeatSinkOnImmediateCycle = true;
			[ProtoMember(5)] public int ImmediateHeatJumpLevels = 2;//if a single hit can increase 2 heat levels, then immediate cycle will trigger
			[ProtoMember(6)] public bool HeatLevelJumpOnImmediateCycle = true;//always trigger a heat jump on immediate cycle, not affected by EnableHeatLevelJump
			[ProtoMember(7)] public bool CooldownOnCycleEnd = true;
			[ProtoMember(8)] public int HeatingInterval = 600;
			[ProtoMember(9)] public int CoolingInterval = 1200;
			[ProtoMember(10)] public int FastCooldownInterval = 200;
			[ProtoMember(11)] public int FastCooldownTotalTime = 600;
			[ProtoMember(12)] public int OverloadCooldownInterval = 200;
			[ProtoMember(13)] public int CyclesBeforeCooling = 1;
			[ProtoMember(14)] public float HpsEfficiencyAtMaxHeat = -1;
			[ProtoMember(15)] public float HpCapDecrementAfterHeatSink = 0.05f;
			[ProtoMember(16)] public float HpCapIncrementAfterCycle = 0.05f;
		}

		public enum ShieldHeatAccumulatorType { Clear, ClearPositive, KeepResidual }
		#endregion

		#region effects

		public enum EffectProjectionMode { Any, Ship, Station }
		public enum EffectPhysicalState { Any, Static, Dynamic }
		public enum ShieldEffectOperation { Multiply, Add, Override }
		public enum ModifierParameter
		{
			//Enforcements
			BaseScaler = 1,
			HeatScaler = 2,
			BlockScaler = 3,
			HpsEfficiency = 4,
			MaintenanceCost = 5,
			PowerScaler = 6,
			OverloadTime = 7,
			MwPerCell = 8,
			MaxHP = 9,
			MinHP = 10,
			MaxRecharge = 11,
			MinRecharge = 12,

			//Configurations, start from 16
			FortifySpeedLimit = 16,
			PenetrationStart = 17,
			AutoManagePenetrationStart = 18,
			AutoManageModeEfficiency = 19,
			AutoManageHpModifier = 20,
			AutoManageHeatScalerModifier = 21,
			DensityCompensationFactor = 22,
			KineticDamageModifier = 23,
			EnergyDamageModifier = 24,
			RadiusModifier = 25,
			MassModifier = 26,

			//Heat, start from 64
			ImmediateHeatJumpLevels = 64,
			HeatingInterval = 65,
			CoolingInterval = 66,
			FastCooldownInterval = 67,
			FastCooldownTotalTime = 68,
			OverloadCooldownInterval = 69,
			CyclesBeforeCooling = 70,
			HpsEfficiencyAtMaxHeat = 71,
			HpCapDecrementAfterHeatSink = 72,
			HpCapIncrementAfterCycle = 73,


			//Others, start from 128

			CapacityAreaDivisor = 128,
			HeatThresholdMultiplier,

			//max value for id is 254
		}

		public enum SwitchParameter
		{
			//Configurations
			DamageBlocks = 1,
			AllowFortify,
			AllowShunting,
			GrantProtectionOnAuthenticatedEntry,

			//Heat
			EnableHeatLevelJump = 8,
			EnableImmediateHeatCycle,
			InterruptActiveHeatSinkOnImmediateCycle,
			HeatLevelJumpOnImmediateCycle,
			CooldownOnCycleEnd,
		}

		public const byte ModifierParameterMaxIndex = 130;
		public const byte SwitchParameterMaxIndex = 130;

		[ProtoContract]
		public class ShieldEffectDef
		{
			[ProtoMember(1)] public string EffectId;
			[ProtoMember(2)] public int MaxStack = 1;
			[ProtoMember(3)] public int EffectPriority = 0;
			[ProtoMember(4)] public EffectProjectionMode ProjectionMode = EffectProjectionMode.Any;
			[ProtoMember(5)] public EffectPhysicalState PhysicalState = EffectPhysicalState.Any;
			[ProtoMember(6)] public bool RequireFortify;
			[ProtoMember(7)] public bool RequireAutoManage;

			[ProtoMember(10)] public ShieldEffectModifier[] EffectModifiers = new ShieldEffectModifier[0];
			[ProtoMember(11)] public ShieldEffectSwitch[] EffectSwitch = new ShieldEffectSwitch[0];

			[ProtoMember(9)] public ShieldFortifyDef Fortify;

		}

		[ProtoContract]
		public class ShieldEffectModifier
		{
			[ProtoMember(1)] public ModifierParameter Parameter;
			[ProtoMember(2)] public float Value = 1;
			[ProtoMember(3)] public ShieldEffectOperation Operation = ShieldEffectOperation.Multiply;


			public static ShieldEffectModifier Multiply(ModifierParameter parameter, float value)
			{
				return new ShieldEffectModifier
				{
					Parameter = parameter,
					Value = value,
					Operation = ShieldEffectOperation.Multiply
				};
			}

			public static ShieldEffectModifier Add(ModifierParameter parameter, float value)
			{
				return new ShieldEffectModifier
				{
					Parameter = parameter,
					Value = value,
					Operation = ShieldEffectOperation.Add
				};
			}

			public static ShieldEffectModifier Override(ModifierParameter parameter, float value)
			{
				return new ShieldEffectModifier
				{
					Parameter = parameter,
					Value = value,
					Operation = ShieldEffectOperation.Override
				};
			}
		}

		[ProtoContract]
		public class ShieldEffectSwitch
		{
			[ProtoMember(1)] public SwitchParameter Parameter;
			[ProtoMember(2)] public bool Value = true;

			public static ShieldEffectSwitch Apply(SwitchParameter parameter, bool value)
			{
				return new ShieldEffectSwitch
				{
					Parameter = parameter,
					Value = value,
				};
			}
		}

		#endregion

		#region capabilities
		[ProtoContract]
		public class ShieldProjectionDef
		{
			[ProtoMember(1)] public ProjectionTypeEnum SupportedType = ProjectionTypeEnum.AutoConvert;
			[ProtoMember(2)] public bool LOSCheck = true;
			[ProtoMember(3)] public float MaxProjectionDistance = 39;
			[ProtoMember(4)] public bool ManualAdjustDimensions = true;

			[ProtoMember(98)] public int ApplyPriority = 0;
		}


		[ProtoContract]
		public class ShieldFortifyDef
		{
			//[ProtoMember(1)] public float RadiusMultiplier = 2;
			//[ProtoMember(2)] public float CapacityAreaDivisorBase = 12;
			//[ProtoMember(3)] public float CapacityAreaFitSqrtFactor = 1;
			//[ProtoMember(4)] public float HpsAtZeroHeat = 3.5f;
			//[ProtoMember(5)] public float HpsAtMaxHeat = 1;
			//[ProtoMember(6)] public float HeatThresholdMultiplier = 2.75f;
			//[ProtoMember(7)] public float HeatSinkMaxHpLoss = 0.1f;
			//[ProtoMember(8)] public float EffectiveMassMultiplier = 2;
			[ProtoMember(9)] public bool SkipSelfImpulse = true;
			[ProtoMember(10)] public bool PreferShieldCollision = true;
			//[ProtoMember(11)] public float DensityCompensationFactor = 0.5f;
		}

		[ProtoContract]
		public class ShieldModulationDef
		{
			// Old removed fields 1..3 remain reserved.
			[ProtoMember(10)] public ShieldModulationBiasDef Bias = new ShieldModulationBiasDef();
			[ProtoMember(11)] public ShieldAggregateModulationDef Aggregate = new ShieldAggregateModulationDef();
			[ProtoMember(12)] public PlayerChangeableSettingDef IgnoreVoxels = PlayerChangeableSetting(true);
			[ProtoMember(13)] public PlayerChangeableSettingDef AllowGrids = PlayerChangeableSetting(false);
			[ProtoMember(14)] public PlayerChangeableSettingDef AllowAllies = PlayerChangeableSetting(false);
			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldModulationBiasDef
		{
			[ProtoMember(1)] public int DefaultValue = 0;
			[ProtoMember(2)] public int Min = -200;
			[ProtoMember(3)] public int Max = 200;
			[ProtoMember(4)] public int Step = 20;
			[ProtoMember(5)] public float Scale = 100;
			[ProtoMember(6)] public bool PlayerCanChange = true;
		}

		[ProtoContract]
		public class ShieldAggregateModulationDef
		{
			[ProtoMember(1)] public bool DefaultValue = true;
			[ProtoMember(2)] public int WindowSamples = 1800;
			[ProtoMember(3)] public float MatchDistance = 0.8f;
			[ProtoMember(4)] public float DecayRate = 1;
			[ProtoMember(5)] public bool PlayerCanChange = true;
		}

		public static PlayerChangeableSettingDef PlayerChangeableSetting(bool defaultValue, bool playerCanChange = true)
		{
			return new PlayerChangeableSettingDef
			{
				DefaultValue = defaultValue,
				PlayerCanChange = playerCanChange
			};
		}

		[ProtoContract]
		public class PlayerChangeableSettingDef
		{
			[ProtoMember(1)] public bool DefaultValue;
			[ProtoMember(2)] public bool PlayerCanChange = true;
		}

		[ProtoContract]
		public class ShieldEwarProtectionDef
		{
			[ProtoMember(1)] public PlayerChangeableSettingDef Enabled = PlayerChangeableSetting(false);
			[ProtoMember(2)] public EffectProjectionMode ProjectionMode = EffectProjectionMode.Any;
			[ProtoMember(3)] public bool RequireEnhancement;
			// Old wrapped-effect tag 4 stays reserved.
			[ProtoMember(5)] public ShieldEffectDef[] EffectsWhileEffective = new ShieldEffectDef[0];
			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldIntegrityProtectionDef
		{
			[ProtoMember(1)] public PlayerChangeableSettingDef Enabled = PlayerChangeableSetting(false);
			[ProtoMember(2)] public EffectProjectionMode ProjectionMode = EffectProjectionMode.Any;
			[ProtoMember(3)] public bool RequireEnhancement;
			[ProtoMember(4)] public ShieldEffectDef[] EffectsWhileEffective = new ShieldEffectDef[0];

			[ProtoMember(5)] public bool CutVoxelsOnContact = true;
			[ProtoMember(6)] public bool ExternalBarrierEnabled;

			[ProtoMember(7)] public float DamageToShieldMultiplier = 1;

			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldAuthenticationDef
		{
			[ProtoMember(1)] public bool IncludeMechanicalSubgrids = true;
			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldConfigOverriderDef
		{

		}

		#endregion
		#region others
		[ProtoContract]
		public class ShieldVisualsDef
		{
			[ProtoMember(1)] public ShieldModelDef[] ShieldPassiveModels = new ShieldModelDef[0];
			[ProtoMember(2)] public string ShieldActiveModel;
			[ProtoMember(3)] public bool AlwaysHideHitFaces = true;
			[ProtoMember(4)] public bool ShowUnredirectedFaces = false;
		}

		[ProtoContract]
		public class ShieldModelDef
		{
			[ProtoMember(1)] public string Name;
			[ProtoMember(2)] public string ModelPath;
			[ProtoMember(3)] public bool HideColor = true;
		}

		[ProtoContract]
		public class ShieldBlockAnimDef
		{
			[ProtoMember(1)] public string AnimSubpartName = "";
			[ProtoMember(2)] public float SubpartAnimRotationSpeed = 0.025f;
			[ProtoMember(3)] public float SubpartAnimMoveOffset = 0f;
			[ProtoMember(4)] public int SubpartAnimMoveTime = 600;
			[ProtoMember(5)] public string EmiissiveMaterialName = null;
		}


		[ProtoContract]
		public class ShieldEnhancedVisualsDef
		{
			[ProtoMember(1)] public bool Enabled = false;

			[ProtoMember(2)] public Vector3 ReferenceRadii = new Vector3(20, 12, 30);
			[ProtoMember(3)] public string Material = null;

			[ProtoMember(4)] public float HexSide = 2.25f;
			[ProtoMember(5)] public float MinHexScale = 0.65f;
			[ProtoMember(6)] public float Gap = 0.5f;
			[ProtoMember(7)] public float SectorSeamScale = 0.001f;

			[ProtoMember(8)] public Color BaseColor = new Color(65, 170, 255, 110);
			[ProtoMember(9)] public Color LowIntegrityColor = new Color(255, 50, 40, 110);
			[ProtoMember(10)] public Color HighIntegrityColor = new Color(65, 170, 255, 110);
			[ProtoMember(11)] public Color SideLowIntegrityColor = new Color(255, 50, 40, 110);
			[ProtoMember(12)] public Color EnergyImpactColor = new Color(255, 128, 26);
			[ProtoMember(13)] public Color KineticImpactColor = new Color(26, 85, 255);
			[ProtoMember(14)] public float Brightness = 3f;

			[ProtoMember(15)] public float BreathPeriod = 3.8f;
			[ProtoMember(16)] public float BreathDepth = 0.22f;
			[ProtoMember(17)] public float BreathLift = 0.1f;
			[ProtoMember(18)] public float HitLift = -0.65f;
			[ProtoMember(19)] public float MaxOffset = 3.0f;

			[ProtoMember(20)] public bool FresnelEnabled = true;
			[ProtoMember(21)] public float FresnelMinOpacity = 0f;
			[ProtoMember(22)] public float FresnelPower = 2.5f;
			[ProtoMember(23)] public bool DrawFarSide = true;

			[ProtoMember(24)] public float ShieldOnOffEffectSeconds = 1.2f;
			[ProtoMember(25)] public float RebuildFadeSeconds = 0.1f;

			[ProtoMember(26)] public float MaxDrawDistance = 3000; //World metres: camera culling is independent of visual scale.

			[ProtoMember(27)] public bool RespectVisibilitySettings = true;

			[ProtoMember(28)] public float DamageThreshold = 0.1f;
			[ProtoMember(29)] public float DamageForFullImpact = 5f;
			[ProtoMember(30)] public bool RelativeDamage = true;//DamageThreshold and DamageForFullImpact use % of Shield MaxHP if set to true(1 = 1% MaxHP)

			[ProtoMember(31)] public float RangeExponent = 1f;
			[ProtoMember(32)] public float MinImpactRange = 2f;
			[ProtoMember(33)] public float MaxImpactRange = 48f;

			[ProtoMember(34)] public float WaveTravelSeconds = 0.65f;

			[ProtoMember(35)] public float MinImpactStrength = 0.4f;
			[ProtoMember(36)] public float MaxImpactStrength = 2.2f;

			[ProtoMember(37)] public float ImpactResponseSpeed = 22f;
			[ProtoMember(38)] public float ImpactFadeSpeed = 10;//ImpactFadeSpeed must < ImpactResponseSpeed

			[ProtoMember(39)] public float DebrisSeconds = 3;
			[ProtoMember(40)] public float DebrisSpeed = 45;//max speed
			[ProtoMember(41)] public float DebrisAngularSpeed = 3.5f;
			[ProtoMember(42)] public bool DebrisOnControllerRemoval = false;

			[ProtoMember(43)] public int ShieldAnimInterval = 2;
		}

		public enum ProjectionTypeEnum
		{
			Ship,
			Static,
			Both, //ship shield can use on static grid
			AutoConvert, //ship shield on ship grid, static shield on static grid
		}

		#endregion

	}
}

