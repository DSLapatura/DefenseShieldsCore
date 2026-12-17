namespace DefenseShields
{
    using System;
    using Support;
    using Sandbox.Definitions;
    using Sandbox.Game.Entities;
    using Sandbox.ModAPI;
    using VRage.Game.Components;
    using VRage.Utils;
    using VRageMath;

    using DSEnhancedVisuals;

    using MyVisualScriptLogicProvider = Sandbox.Game.MyVisualScriptLogicProvider;

    [MySessionComponentDescriptor(MyUpdateOrder.BeforeSimulation | MyUpdateOrder.Simulation, int.MaxValue - 3)]
    public partial class Session : MySessionComponentBase
    {
        #region BeforeStart
        public override void BeforeStart()
        {
            try
            {
                foreach (var mod in MyAPIGateway.Session.Mods)
                {
                    if (mod.PublishedFileId == 540003236)
                    {
                        ThyaImages = true;
                    }
                    if (false)
                    {
                        ShutDown = true;
                        return;
                    }
                }
                    


                MpActive = MyAPIGateway.Multiplayer.MultiplayerActive;
                IsServer = MyAPIGateway.Multiplayer.IsServer;
                DedicatedServer = MyAPIGateway.Utilities.IsDedicated;
                HandlesInput = !IsServer || IsServer && !DedicatedServer;

                var env = MyDefinitionManager.Static.EnvironmentDefinition;
                if (env.LargeShipMaxSpeed > MaxEntitySpeed) MaxEntitySpeed = env.LargeShipMaxSpeed;
                else if (env.SmallShipMaxSpeed > MaxEntitySpeed) MaxEntitySpeed = env.SmallShipMaxSpeed;

                Log.Init("debugdevelop.log");
                Log.Line($"Logging Started: Server:{IsServer} - Dedicated:{DedicatedServer} - MpActive:{MpActive}");

                MyAPIGateway.Session.DamageSystem.RegisterBeforeDamageHandler(0, CheckDamage);
                MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(PACKET_ID, ReceivedPacket);

                if (!DedicatedServer && IsServer) Players.TryAdd(MyAPIGateway.Session.Player.IdentityId, MyAPIGateway.Session.Player);
                MyEntities.OnEntityRemove += OnEntityRemove;
                MyAPIGateway.Session.OnSessionReady += OnSessionReady;
                MyVisualScriptLogicProvider.PlayerDisconnected += PlayerDisconnected;
                MyVisualScriptLogicProvider.PlayerRespawnRequest += PlayerConnected;
                if (!DedicatedServer)
                {
                    Password = MyStringId.GetOrCompute(Localization.GetText("TerminalPasswordTitle"));
                    PasswordTooltip = MyStringId.GetOrCompute(Localization.GetText("TerminalPasswordTooltip"));
                    ShieldFreq = MyStringId.GetOrCompute(Localization.GetText("TerminalShieldFreqTitle"));
                    ShieldFreqTooltip = MyStringId.GetOrCompute(Localization.GetText("TerminalShieldFreqTooltip"));
                    MyAPIGateway.TerminalControls.CustomControlGetter += CustomControls;
                    Camera = MyAPIGateway.Session.Camera;
                }

                if (IsServer)
                {
                    Log.Line("LoadConf - Session: This is a server");
                    UtilsStatic.PrepConfigFile();
                    UtilsStatic.ReadConfigFile();
                }

                if (MpActive)
                {
                    SyncDist = MyAPIGateway.Session.SessionSettings.SyncDistance;
                    SyncDistSqr = SyncDist * SyncDist;
                    SyncBufferedDistSqr = SyncDistSqr + 250000;
                    if (Enforced.Debug >= 2) Log.Line($"SyncDistSqr:{SyncDistSqr} - SyncBufferedDistSqr:{SyncBufferedDistSqr} - DistNorm:{SyncDist}");
                }
                else
                {
                    SyncDist = MyAPIGateway.Session.SessionSettings.ViewDistance;
                    SyncDistSqr = SyncDist * SyncDist;
                    SyncBufferedDistSqr = SyncDistSqr + 250000;
                    if (Enforced.Debug >= 2) Log.Line($"SyncDistSqr:{SyncDistSqr} - SyncBufferedDistSqr:{SyncBufferedDistSqr} - DistNorm:{SyncDist}");
                }
                WebMonitor();

                if (!IsServer) RequestEnforcement(MyAPIGateway.Multiplayer.MyId);

                HudNotify = MyAPIGateway.Utilities.CreateNotification("", 2000, "UrlHighlight"); ;
                if (HandlesInput)
                    MyAPIGateway.Utilities.MessageEntered += ChatMessageSet;

                GenerateButtonMap();
                Settings = new ShieldSettings(this);


                MissileDetector.BeforeStart();
            }
            catch (Exception ex) { Log.Line($"Exception in BeforeStart: {ex}"); }
        }
        #endregion

        #region Simulation
        public override void UpdateBeforeSimulation()
        {
            try
            {
                if (ShutDown)
                    return;

                if (!MonitorTask.IsComplete)
                    MonitorTask.Wait();

                if (MonitorTask.IsComplete && MonitorTask.valid && MonitorTask.Exceptions != null)
                    TaskHasErrors(ref MonitorTask, "PTask");

                Timings();

                AuthenticationRegistry.Refresh();
                foreach (var controller in Controllers) controller.RefreshAuthenticationContext();

                LogicUpdates();
                SplitMonitor();

                if (!ThreadEvents.IsEmpty)
                {
                    IThreadEvent tEvent;
                    while (ThreadEvents.TryDequeue(out tEvent)) tEvent.Execute();
                }
            }
            catch (Exception ex) { Log.Line($"Exception in SessionBeforeSim: {ex}"); }
        }

        public override void Simulate()
        {
            if (ShutDown)
                return;

            foreach (var s in ActiveShields.Keys)
                if (s.GridIsMobile && !s.Asleep) s.MobileUpdate();

            WebMonitor();

            EnhancedVisuals.Update();
        }
        #endregion


        #region Draw
        public override void Draw()
        {
            if (DedicatedServer) return;
            try
            {
                EnhancedVisuals.Draw();
                var compCount = Controllers.Count;
                CameraMatrix = Session.Camera.WorldMatrix;
                CameraPos = CameraMatrix.Translation;
                CameraFrustrum.Matrix = (Camera.ViewMatrix * Camera.ProjectionMatrix);
                var newFov = Camera.FovWithZoom;

                if (!MyUtils.IsEqual(newFov, CurrentFovWithZoom))
                    FovChanged();

                CurrentFovWithZoom = newFov;
                AspectRatio = Camera.ViewportSize.X / Camera.ViewportSize.Y;

                AspectRatioInv = Camera.ViewportSize.Y / Camera.ViewportSize.X;

                ScaleFov = Math.Tan(CurrentFovWithZoom * 0.5);


                if (compCount == 0) return;

                DrawText();

                if (Tick180)
                    ShellSortControllers(Controllers);
                
                if (SphereOnCamera.Length != compCount) Array.Resize(ref SphereOnCamera, compCount);

                if (_count == 0 && _lCount == 0) OnCountThrottle = false;
                var onCount = 0;
                for (int i = 0; i < compCount; i++)
                {
                    var s = Controllers[i];

                    if (s.DsState.State.Suspended) continue;

                    if (!s.WarmedUp || !IsServer && !s.ClientInitPacket || s.DsState.State.Lowered || s.DsState.State.Sleeping || s.DsState.State.Suspended || !s.DsState.State.EmitterLos) continue;

                    var sp = new BoundingSphereD(s.WorldEllipsoidCenter, s.BoundingRange);
                    if (!MyAPIGateway.Session.Camera.IsInFrustum(ref sp))
                    {
                        SphereOnCamera[i] = false;
                        continue;
                    }
                    SphereOnCamera[i] = true;
                    if (!s.Icosphere.ImpactsFinished) onCount++;
                }

                if (onCount >= OnCount)
                {
                    OnCount = onCount;
                    OnCountThrottle = true;
                }
                else if (!OnCountThrottle && _count == 59 && _lCount == 9) OnCount = onCount;

                for (int i = 0; i < compCount; i++)
                {
                    var s = Controllers[i];
                    var drawSuspended = !s.WarmedUp || !IsServer && !s.ClientInitPacket || s.DsState.State.Sleeping || s.DsState.State.Suspended || !s.DsState.State.EmitterLos;

                    if (drawSuspended) continue;

                    if (s.DsState.State.Online)
                    {
                        if (SphereOnCamera[i] || s.Icosphere.ImpactRings.Count > 0) s.Draw(OnCount, SphereOnCamera[i]);
                        else if (s.Icosphere.ImpactsFinished)
                        {
                            if (s.ChargeMgr.WorldImpactPosition != Vector3D.NegativeInfinity)
                            {
                                s.Draw(OnCount, false);
                                s.Icosphere.ImpactPosState = Vector3D.NegativeInfinity;
                            }
                        }
                        else s.Icosphere.StepEffects();
                    }
                    else if (s.WarmedUp && SphereOnCamera[i]) s.DrawShieldDownIcon();
                }
            }
            catch (Exception ex) { Log.Line($"Exception in SessionDraw: {ex}"); }
        }


        public override void HandleInput()
        {
            try
            {
                if (HandlesInput && PlayersLoaded)
                {

                    if (ControlRequest != ControlQuery.None)
                        UpdateControlKeys();

                    UiInput.UpdateInputState();
                    if (MpActive)
                    {

                    }
                }
            }
            catch (Exception ex) { Log.Line($"Exception in HandleInput: {ex}"); }
        }

        #endregion
        #region Data
        public override void LoadData()
        {
            Instance = this;
            ApiServer.Load();
            MyAPIGateway.Gui.GuiControlCreated += MenuOpened;
            MyAPIGateway.Gui.GuiControlRemoved += MenuClosed;
            MyEntities.OnEntityCreate += OnEntityCreate;

        }

        protected override void UnloadData()
        {
            EnhancedVisuals.Unload();
            ApiServer.Unload();
            MissileDetector.Unload();
            Instance = null;
            HudComp = null;
            Enforced = null;
            MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(PACKET_ID, ReceivedPacket);

            if (HandlesInput)
                MyAPIGateway.Utilities.MessageEntered -= ChatMessageSet;

            MyVisualScriptLogicProvider.PlayerDisconnected -= PlayerDisconnected;
            MyVisualScriptLogicProvider.PlayerRespawnRequest -= PlayerConnected;
            MyAPIGateway.Gui.GuiControlCreated -= MenuOpened;
            MyAPIGateway.Gui.GuiControlRemoved -= MenuClosed;
            MyEntities.OnEntityRemove -= OnEntityRemove;
            MyEntities.OnEntityCreate -= OnEntityCreate;

            MyAPIGateway.Session.OnSessionReady -= OnSessionReady;



            if (!DedicatedServer)
            {
                MyAPIGateway.TerminalControls.CustomControlGetter -= ShellSelectCustomControl;
                MyAPIGateway.TerminalControls.CustomControlGetter -= CustomControls;
            } 
            AuthenticationRegistry.Clear();
            ShieldCustomData.Clear();

            //Terminate();
            Log.Line("Logging stopped.");
            Log.Close();
        }
        #endregion
    }
}
