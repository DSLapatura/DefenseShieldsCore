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
		static bool displayFailedInit = false;

		public override void UpdateBeforeSimulation()
		{

		}
		public override void LoadData()
		{
			base.LoadData();
			try
			{
				RegisterHandler();


				ShieldSupportBlockDefinitions.Add(
				"EmitterL",
				new ShieldSupportBlockDefinition
				{
					BlockSubtypeId = "EmitterL",

					Projection = new ShieldProjectionDef
					{
						SupportedType = ProjectionTypeEnum.Ship,
						LOSCheck = true,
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

				ShieldSupportBlockDefinitions.Add(
				"EmitterST",
				new ShieldSupportBlockDefinition
				{
					BlockSubtypeId = "EmitterST",

					Projection = new ShieldProjectionDef
					{
						SupportedType = ProjectionTypeEnum.Static,
						LOSCheck = false,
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

				ShieldControllerDefinitions.Add(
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

				ShieldControllerDefinitions.Add(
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
					if (modPaths.Add(def.ModPath))
					{
						foreach (var block in def.ShieldControllerDefs)
						{
							foreach (var model in block.Visuals.ShieldPassiveModels)
							{
								var vanillaModel = !model.ModelPath.StartsWith("\\");
								if (!vanillaModel) model.ModelPath = def.ModPath + model.ModelPath;
							}

							ShieldControllerDefinitions.Add(block.BlockSubtypeId, block);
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

		public static void UnregisterHandler()
		{
			MyAPIGateway.Utilities.UnregisterMessageHandler(RegistrationChannel, DSRegistration);
			ShieldControllerDefinitions.Clear();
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