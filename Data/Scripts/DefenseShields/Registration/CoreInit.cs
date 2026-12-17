using Sandbox.ModAPI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using VRage.Game.Components;
using VRage.Utils;

using static DefenseShields.DS_Structure;

namespace DefenseShields
{
	[MySessionComponentDescriptor(MyUpdateOrder.BeforeSimulation, 2)]
	public partial class DefenseShieldInit : MySessionComponentBase
	{
		public const long RegistrationChannel = 308776802;
		public const long SendRegistrationRequestChannel = 308776803;

		public static Dictionary<string, ShieldControllerDefinition> ShieldControllerDefinitions = new Dictionary<string, ShieldControllerDefinition>();
		public static Dictionary<string, ShieldSupportBlockDefinition> ShieldSupportBlockDefinitions = new Dictionary<string, ShieldSupportBlockDefinition>();
		public static Dictionary<string, ShieldO2GeneratorDefinition> ShieldO2GeneratorDefinitions = new Dictionary<string, ShieldO2GeneratorDefinition>();

		static HashSet<string> modPaths = new HashSet<string>();
		static readonly Dictionary<string, string> controllerDefinitionOwners = new Dictionary<string, string>();
		static readonly Dictionary<string, string> supportDefinitionOwners = new Dictionary<string, string>();
		static bool displayFailedInit = false;

		public override void UpdateBeforeSimulation()
		{

		}


		internal static ShieldEffectDef LegacyEmpCost()
		{
			return new ShieldEffectDef
			{
				ProjectionMode = EffectProjectionMode.Ship,
				EffectId = "DefenseShields.Ewar.ThermalCost",
				EffectModifiers = new[]
				{
					ShieldEffectModifier.Multiply(ModifierParameter.HeatThresholdMultiplier, 0.1f),
					ShieldEffectModifier.Multiply(ModifierParameter.HeatingInterval, 0.2f),
					ShieldEffectModifier.Add(ModifierParameter.CyclesBeforeCooling, 9f)
				},
			};
		}

		internal static ShieldEffectDef[] Legacy()
		{
			return new[]
			{
				new ShieldEffectDef
				{
					EffectId = "DefenseShields.Enhancement.Common",
					EffectModifiers = new[]
					{
						ShieldEffectModifier.Multiply(ModifierParameter.MaintenanceCost, 2)
					}
				},
				new ShieldEffectDef
				{
					ProjectionMode = EffectProjectionMode.Station,
					EffectId = "DefenseShields.Enhancement.Station",
					EffectModifiers = new[]
					{
						ShieldEffectModifier.Multiply(ModifierParameter.CapacityAreaDivisor, 100),
						ShieldEffectModifier.Multiply(ModifierParameter.HpsEfficiency, 3.5f),
						ShieldEffectModifier.Multiply(ModifierParameter.HpsEfficiencyAtMaxHeat, 3.5f),
						ShieldEffectModifier.Multiply(ModifierParameter.HeatThresholdMultiplier, 2.75f)
					}
				},
				new ShieldEffectDef
				{
					EffectId = "DefenseShields.Enhancement.Fortify",
					ProjectionMode = EffectProjectionMode.Ship,
					RequireFortify = true,
					EffectModifiers = new[]
					{
						ShieldEffectModifier.Multiply(ModifierParameter.CapacityAreaDivisor, 100),
						ShieldEffectModifier.Multiply(ModifierParameter.HpsEfficiency, 3.5f),
						ShieldEffectModifier.Multiply(ModifierParameter.HpsEfficiencyAtMaxHeat, 1f),
						ShieldEffectModifier.Multiply(ModifierParameter.HeatThresholdMultiplier, 2.75f)
					}
				},
			};
		}

		public override void LoadData()
		{
			base.LoadData();
			try
			{
				RegisterHandler();
				foreach (var subtype in new[] { "LargeShieldModulator", "SmallShieldModulator" })
				{
					RegisterSupportDefinition(subtype, new ShieldSupportBlockDefinition
					{
						BlockSubtypeId = subtype,
						Modulation = new ShieldModulationDef(),
						Authentication = new ShieldAuthenticationDef(),
						EwarProtection = new ShieldEwarProtectionDef { RequireEnhancement = true, EffectsWhileEffective = new[] { LegacyEmpCost() } },
						IntegrityProtection = new ShieldIntegrityProtectionDef { RequireEnhancement = true, ProjectionMode = EffectProjectionMode.Ship }
					});
				}

				foreach (var subtype in new[] { "LargeEnhancer", "SmallEnhancer" })
				{
					RegisterSupportDefinition(subtype, new ShieldSupportBlockDefinition
					{
						BlockSubtypeId = subtype,
						Effects = Legacy(),
						BlockAnim = new ShieldBlockAnimDef { AnimSubpartName = "Rotor", SubpartAnimRotationSpeed = 0.05f }
					});
				}



				RegisterSupportDefinition(
				"EmitterL",
				new ShieldSupportBlockDefinition
				{
					BlockSubtypeId = "EmitterL",
					RequiredPowerMW = 0.00001f,
					Projection = new ShieldProjectionDef
					{
						SupportedType = ProjectionTypeEnum.Ship,
						LOSCheck = true,
						MaxProjectionDistance = 39,
						ManualAdjustDimensions = false,
					},

					BlockAnim = new ShieldBlockAnimDef
					{
						AnimSubpartName = "Rotor",
						SubpartAnimRotationSpeed = 0.025f,
						SubpartAnimMoveOffset = 0.00032f,
						SubpartAnimMoveTime = 600,
						EmiissiveMaterialName = "PlasmaEmissive",
					},
				});

				RegisterSupportDefinition(
				"EmitterST",
				new ShieldSupportBlockDefinition
				{
					BlockSubtypeId = "EmitterST",

					Projection = new ShieldProjectionDef
					{
						SupportedType = ProjectionTypeEnum.Static,
						LOSCheck = false,
						MaxProjectionDistance = 70,
						ManualAdjustDimensions = true,
					},

					BlockAnim = new ShieldBlockAnimDef
					{
						AnimSubpartName = "Rotor",
						SubpartAnimRotationSpeed = 0.025f,
						SubpartAnimMoveOffset = 0.00032f,
						SubpartAnimMoveTime = 600,
						EmiissiveMaterialName = "PlasmaEmissive",
					},
				});

				RegisterControllerDefinition(
				"DSControlTable",
				new ShieldControllerDefinition
				{
					BlockSubtypeId = "DSControlTable",

					Enforcements = new ShieldEnforcementsDef(),
					Configurations = new ShieldConfigurationsDef(),
					Visuals = new ShieldVisualsDef
					{
						ShieldPassiveModels = new ShieldModelDef[]
						{
							new ShieldModelDef
							{
								Name = "Medium Reflective",
								ModelPath = "\\Models\\Cubes\\ShieldPassive11.mwm",
							},
							new ShieldModelDef
							{
								Name = "Textured",
								ModelPath = "\\Models\\Cubes\\Large\\StationShield.mwm",
							},
						},
						ShieldActiveModel = "",

						ShowUnredirectedFaces = false,
					}


				});

				RegisterControllerDefinition(
				"DSControlLarge",
				new ShieldControllerDefinition
				{
					BlockSubtypeId = "DSControlLarge",
					Enforcements = new ShieldEnforcementsDef
					{

					},
					Configurations = new ShieldConfigurationsDef(),
					Visuals = new ShieldVisualsDef
					{
						ShieldPassiveModels = new ShieldModelDef[]
						{
							new ShieldModelDef
							{
								Name = "Textured",
								ModelPath = "\\Models\\Cubes\\Large\\StationShield.mwm",
							},
							new ShieldModelDef
							{
								Name = "Medium Reflective",
								ModelPath = "\\Models\\Cubes\\ShieldPassive11.mwm",
							},
						},
						ShieldActiveModel = "",
						ShowUnredirectedFaces = false,
					}
				});
			}
			catch (Exception e)
			{
				MyAPIGateway.Utilities.ShowNotification(e.ToString(), 16);
			}
		}

		protected override void UnloadData()
		{
			base.UnloadData();
			UnregisterHandler();
		}
		public static void DSRegistration(object info)
		{
			try
			{
				DS_ContainerDefinition def = null;
				if (info as byte[] != null) def = MyAPIGateway.Utilities.SerializeFromBinary<DS_ContainerDefinition>(info as byte[]);

				if (def != null)
				{
					if (!string.IsNullOrEmpty(def.ModPath))
					{
						modPaths.Add(def.ModPath);
						foreach (var block in def.ShieldControllerDefs ?? new ShieldControllerDefinition[0])
						{
							if (block == null || string.IsNullOrEmpty(block.BlockSubtypeId)) continue;
							foreach (var model in block.Visuals?.ShieldPassiveModels ?? new ShieldModelDef[0])
							{
								if (model == null || string.IsNullOrEmpty(model.ModelPath)) continue;
								var vanillaModel = !model.ModelPath.StartsWith("\\");
								if (!vanillaModel) model.ModelPath = def.ModPath + model.ModelPath;
							}

							RegisterControllerDefinition(block.BlockSubtypeId, block, def.ModPath);
						}
						foreach (var block in def.ShieldSupportBlockDefs ?? new ShieldSupportBlockDefinition[0])
						{
							if (block == null || string.IsNullOrEmpty(block.BlockSubtypeId)) continue;
							RegisterSupportDefinition(block.BlockSubtypeId, block, def.ModPath);
						}
					}
				}
			}
			catch (Exception e)
			{
				displayFailedInit = true;
				MyLog.Default.WriteLine("DefenseShieldsCore: Registration failed!");
				MyLog.Default.WriteLine(e.ToString());
			}
		}

		public static void RegisterHandler()
		{
			MyAPIGateway.Utilities.RegisterMessageHandler(RegistrationChannel, DSRegistration);
			MyLog.Default.WriteLine("DefenseShieldsCore: Sending registration request");
			MyAPIGateway.Utilities.SendModMessage(SendRegistrationRequestChannel, null);
		}

		private static bool ReplaceDefinition(int priority, string owner, int currentPriority, string currentOwner)
		{
			return priority > currentPriority || priority == currentPriority && string.CompareOrdinal(owner, currentOwner) < 0;
		}

		internal static void RegisterControllerDefinition(string subtype, ShieldControllerDefinition definition, string owner = "")
		{
			ShieldControllerDefinition current;
			string currentOwner;
			controllerDefinitionOwners.TryGetValue(subtype, out currentOwner);
			if (ShieldControllerDefinitions.TryGetValue(subtype, out current) &&
				!ReplaceDefinition(definition.Priority, owner, current.Priority, currentOwner ?? "")) return;
			ShieldControllerDefinitions[subtype] = definition;
			controllerDefinitionOwners[subtype] = owner;
		}

		internal static void RegisterSupportDefinition(string subtype, ShieldSupportBlockDefinition definition, string owner = "")
		{
			if (definition == null || definition.RequiredPowerMW < 0) return;
			ShieldSupportBlockDefinition current;
			string currentOwner;
			supportDefinitionOwners.TryGetValue(subtype, out currentOwner);
			if (ShieldSupportBlockDefinitions.TryGetValue(subtype, out current) &&
				!ReplaceDefinition(definition.Priority, owner, current.Priority, currentOwner ?? "")) return;
			ShieldSupportBlockDefinitions[subtype] = definition;
			supportDefinitionOwners[subtype] = owner;
		}

		public static void UnregisterHandler()
		{
			MyAPIGateway.Utilities.UnregisterMessageHandler(RegistrationChannel, DSRegistration);
			ShieldControllerDefinitions.Clear();
			ShieldSupportBlockDefinitions.Clear();
			controllerDefinitionOwners.Clear();
			supportDefinitionOwners.Clear();
			modPaths.Clear();
		}

		void displayInitFailed()
		{
			displayFailedInit = false;
			StringBuilder s = new StringBuilder();
			s.AppendLine("Succesfully Loaded DefenseShieldsCore Mods:");
			if (!modPaths.Any()) s.AppendLine("None!");
			foreach (var mod in modPaths)
			{
				s.AppendLine(mod);
				s.AppendLine("-----------------------");
			}
			MyAPIGateway.Utilities.ShowMessage("DefenseShieldsCore", s.ToString());
			MyAPIGateway.Utilities.ShowMessage("DefenseShieldsCore", "Mod Initialization Failed!\n\n At least one of the mods currently loaded has an outdated Structure.cs. If you're a developer of the broken mods consider update the Structure.cs, otherwise please contact the mod developer if possible. Successfully loaded mods are listed above");
			MyAPIGateway.Utilities.ShowNotification("DefenseShieldsCore Mod Initialization Failed!", 10000, "Red");
		}
	}
}
