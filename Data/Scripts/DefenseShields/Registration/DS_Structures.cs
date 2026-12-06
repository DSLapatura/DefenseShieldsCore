using System.Collections.Generic;
using ProtoBuf;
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
			[ProtoMember(3)] public ShieldBlockAnimDef BlockAnim = new ShieldBlockAnimDef();

			[ProtoMember(4)] public ShieldProjectionDef Projection = null;
			[ProtoMember(5)] public ShieldEnhancementDef Enhancement = null;
			[ProtoMember(6)] public ShieldModulationDef Modulation = null;
			[ProtoMember(7)] public ShieldEwarProtectionDef EwarProtection = null;
			[ProtoMember(8)] public ShieldIntegrityProtectionDef IntegrityProtection = null;
			[ProtoMember(9)] public ShieldAuthenticationDef Authentication = null;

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

			[ProtoMember(8)] public float AutoManageMultiplier = 1f;
			[ProtoMember(9)] public float AutoManageHeatThresholdMultiplier = 2f;
			[ProtoMember(10)] public float AutoManageHpMultiplier = 0.9f;
		}

		[ProtoContract]
		public class ShieldHeatDef
		{
			[ProtoMember(1)] public bool EnableHeatLevelJump = false;
			[ProtoMember(2)] public bool ClearHeatAfterEvaluation = true;
			[ProtoMember(3)] public bool EnableImmediateHeatEvaluation = true;
			[ProtoMember(4)] public bool InterruptActiveHeatSinkOnImmediateEvaluation = true;
			[ProtoMember(5)] public int ImmediateHeatJumpLevels = 2;
			[ProtoMember(6)] public bool HeatLevelJumpOnImmediateEval = true;
			[ProtoMember(7)] public bool CooldownOnEvaluationEnd = true;
			[ProtoMember(8)] public int HeatingInterval = 600;
			[ProtoMember(9)] public int CoolingInterval = 1200;
			[ProtoMember(10)] public int FastCooldownInterval = 200;
			[ProtoMember(11)] public int FastCooldownTotalTime = 600;
			[ProtoMember(12)] public int OverloadCooldownInterval = 200;
		}
		#endregion

		#region capabilities
		[ProtoContract]
		public class ShieldProjectionDef
		{
			[ProtoMember(1)] public ProjectionTypeEnum SupportedType = ProjectionTypeEnum.AutoConvert;
			[ProtoMember(2)] public bool LOSCheck = true;
			[ProtoMember(3)] public bool ManualAdjustDimensions = true;

			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldEnhancementDef
		{
			[ProtoMember(1)] public bool StaticOnly = true;

			[ProtoMember(2)] public float ShieldHpMultiplier = 2;
			[ProtoMember(3)] public float ShieldPowerCostMultiplier = 2;
			[ProtoMember(4)] public float HpsEfficiencyMultiplier = 3.5f;
			[ProtoMember(5)] public float UnitSurfaceHpAddition = 88f;

			[ProtoMember(97)] public bool AllowStack = false;
			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldModulationDef
		{
			[ProtoMember(1)] public bool StaticOnly = true;

			[ProtoMember(2)] public float KineticModulationMax = 2;
			[ProtoMember(3)] public float EnergyModulationMax = 2;

			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldEwarProtectionDef
		{
			[ProtoMember(1)] public bool StaticOnly = true;

			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldIntegrityProtectionDef
		{
			[ProtoMember(1)] public bool StaticOnly = true;

			[ProtoMember(98)] public int ApplyPriority = 0;
		}

		[ProtoContract]
		public class ShieldAuthenticationDef
		{
			[ProtoMember(1)] public bool StaticOnly = true;
		}

		[ProtoContract]
		public class ShieldConfigOverriderDef
		{
			[ProtoMember(1)] public bool StaticOnly = true;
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

