using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.Entity;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRageMath;
using Controller = DefenseShields.DefenseShields;
using DsSession = DefenseShields.Session;

namespace DSEnhancedVisuals
{
    public static class EnhancedVisuals
    {
        private sealed class Binding
        {
            public readonly bool[] Mask = new bool[6];
            public readonly float[] SideIntegrity = { 1, 1, 1, 1, 1, 1 };
            public bool HadLiveSide, LastAny, PreviousOverload;
        }
        private static readonly Dictionary<long, Binding> Bindings = new Dictionary<long, Binding>();
        private static ShieldVisualConfig _options = new ShieldVisualConfig();
        private static DsSession _session;
        private static VisualSystem _system;
        private static bool _unloaded;
        public static VisualSystem Visuals { get { return _system; } }
        public static string LastError { get; private set; }
        public static int ErrorCount { get; private set; }

        // Configure before the first Update
        public static void Configure(ShieldVisualConfig options)
        {
            if (_system != null) return;
            if (options == null) return;
            _options = options.Sanitize();
        }

        public static void Configure(DefenseShields.DS_Structure.ShieldEnhancedVisualsDef def)
        {
            if (_system != null) return;
            if (def == null) return;
            _options = ShieldVisualConfig.Create(def).Sanitize();
        }

        public static void Update()
        {
            try
            {
                DsSession session = DsSession.Instance;
                if (!_options.Enabled || session == null || !session.Settings.ClientConfig.UseEnhancedVisuals || session.DedicatedServer || MyAPIGateway.Session == null) return;
                if (_session != session)
                {
                    if (_system != null) _system.Dispose();
                    Bindings.Clear(); _system = new VisualSystem(_options); _session = session; _unloaded = false;
                }
                double now = MyAPIGateway.Session.ElapsedPlayTime.TotalSeconds; _system.SetClock(now);
                for (int i = 0; i < session.Controllers.Count; i++)
                {
                    Controller controller = session.Controllers[i];
                    try { Synchronize(controller, now); } catch (Exception e) { Report(e); }
                }
                _system.Update(now);
            }
            catch (Exception e) { Report(e); }
        }

        private static void Synchronize(Controller c, double now)
        {
            if (c == null || c.Entity == null || c.Entity.MarkedForClose || c.DsState == null || c.DsSet == null) return;
            long id = c.Entity.EntityId; Binding binding;
            if (!Bindings.TryGetValue(id, out binding))
            {
                if (!c.WarmedUp || c.ShieldComp == null || c.ShieldComp.DefenseShields != c || c.BoundingRange <= 0) return;
                _system.Create(id, c.DetectionMatrix, c.DetectMatrixOutsideInv, null, false);
                if (!_system.Exists(id)) return;
                binding = new Binding(); Bindings.Add(id, binding);
            }
            _system.SetDetection(id, c.DetectionMatrix, c.DetectMatrixOutsideInv);
            if (!_system.Exists(id)) return;
            var state = c.DsState.State; var settings = c.DsSet.Settings;
            SynchronizeCapacity(c, id);
            SynchronizeIntegrity(c, id, binding);
            bool live = c.WarmedUp && state.Online && !state.Lowered && !state.Sleeping && !state.Suspended && state.EmitterLos && !state.ReInforce;
            bool allDown = state.ShieldSides != null && state.ShieldSides.Length >= 6;
            if (allDown) for (int i = 0; i < 6; i++) if (state.ShieldSides[i].Online) allDown = false;
            bool broken = binding.HadLiveSide && ((state.Overload && !binding.PreviousOverload) ||
                (binding.LastAny && allDown && !state.NoPower && !state.Lowered && !state.Sleeping && !state.Suspended && !state.Remodulate && state.EmitterLos));
            if (broken && _options.DebrisSeconds > 0)
            {
                _system.Destroy(id, _options.DebrisSeconds, _options.DebrisSpeed);
                for (int i = 0; i < 6; i++) binding.Mask[i] = false;
            }
            binding.PreviousOverload = state.Overload;
            bool any = false;
            for (int physical = 0; physical < 6; physical++)
            {
                var side = ResolveSide(c, physical);
                bool on = live && !broken && state.ShieldSides != null && (int)side < state.ShieldSides.Length && state.ShieldSides[(int)side].Online &&
                    !(settings.SideShunting && c.IsSideShunted(side));
                any |= on;
                if (binding.Mask[physical] == on) continue;
                Vector3 unit = ShieldMesh.SectorCenter(physical, Vector3.One);
                Vector3D start = Vector3D.Transform((Vector3D)unit, c.DetectionMatrix);
                _system.Switch(id, physical, on, start, _options.ScanSeconds); binding.Mask[physical] = on;
            }
            binding.LastAny = any; binding.HadLiveSide |= any;
            if (_options.RespectVisibilitySettings)
            {
                ShieldSurface surface = _system.GetSurface(id);
                bool showIdle = settings.Visible == 0 || settings.Visible == 2;

                float idle = settings.Visible == 0 ? 1 : 0;
                float impact = settings.Visible == 1 || settings.ActiveInvisible ? 0 : 1;
                _system.SetOpacity(id, idle, impact);
            }
        }

        private static DsSession.ShieldSides ResolveSide(Controller controller, int physical)
        {
            DsSession.ShieldInfo map;
            return controller.RealSideStates.TryGetValue((DsSession.ShieldSides)physical, out map) ? map.Side : (DsSession.ShieldSides)physical;
        }

        private static void SynchronizeCapacity(Controller controller, long id)
        { _system.GetSurface(id).SetMaxShieldHp(controller.ShieldMaxCharge * Controller.ConvToHp); }

        private static void SynchronizeIntegrity(Controller controller, long id, Binding binding)
        {
            var state = controller.DsState.State;
            // Negative ShieldPercent is DS's uninitialized value; retain the previous tint.
            if (!MathEx.Finite(state.ShieldPercent) || state.ShieldPercent < 0) return;
            var sides = state.ShieldSides;
            if (controller.ChargeMgr != null && sides != null && sides.Length > 0 &&
                MathEx.Finite(controller.ShieldChargeBase) && controller.ShieldChargeBase > 0)
            {
                for (int physical = 0; physical < 6; physical++)
                {
                    var side = ResolveSide(controller, physical); int index = (int)side;
                    if (index < 0 || index >= sides.Length || sides[index] == null || !MathEx.Finite(sides[index].Charge)) continue;
                    bool offline;
                    float value = controller.ChargeMgr.SideHealthRatio(side, out offline);
                    if (MathEx.Finite(value)) binding.SideIntegrity[physical] = MathEx.Clamp(value, 0, 1);
                }
            }
            _system.SetIntegrity(id, MathEx.Clamp(state.ShieldPercent / 100f, 0, 1), binding.SideIntegrity);
        }

        // Called once per accepted render event.
        public static void Hit(Controller controller, Vector3D worldPosition, float rawDamage, bool energy)
        {
            try
            {
                VisualSystem system = _system;
                if (_unloaded || system == null || controller == null || controller.Entity == null || !MathEx.Finite(rawDamage) || rawDamage < _options.DamageThreshold || rawDamage <= 0) return;
                ShieldSurface surface = system.GetSurface(controller.Entity.EntityId); if (surface == null) return;
                float range, strength, speed;
                if (!surface.CalculateImpact(rawDamage, out range, out strength, out speed)) return;
                system.QueueHit(controller.Entity.EntityId, worldPosition, strength,
                    energy ? surface.Settings.Config.EnergyImpactColor : surface.Settings.Config.KineticImpactColor, range, speed, system.Time);
            }
            catch (Exception e) { Report(e); }
        }

        public static void BlockHit(Controller controller, MyEntity attacker, IMySlimBlock block, float damage, bool energy)
        {
            try
            {
                if (_system == null || _unloaded || controller == null || block == null) return;
                Vector3D target; block.ComputeWorldCenter(out target);
                if (attacker == null) { Hit(controller, target, damage, energy); return; }
                Vector3D origin = attacker.PositionComp.WorldAABB.Center, direction = target - origin;
                if (direction.LengthSquared() < 1e-12) { Hit(controller, target, damage, energy); return; }
                direction.Normalize(); MatrixD inverse = controller.DetectMatrixOutsideInv;
                Vector3D p = Vector3D.Transform(origin, inverse), d = Vector3D.TransformNormal(direction, inverse);
                double a = d.LengthSquared(), b = 2 * Vector3D.Dot(p, d), discriminant = b * b - 4 * a * (p.LengthSquared() - 1);
                if (a > 1e-24 && discriminant >= 0)
                {
                    double t = (-b - Math.Sqrt(discriminant)) / (2 * a);
                    if (t < 0) t = (-b + Math.Sqrt(discriminant)) / (2 * a);
                    if (t >= 0) target = origin + direction * t;
                }
                Hit(controller, target, damage, energy);
            }
            catch (Exception e) { Report(e); }
        }

        public static void Draw()
        {
            try 
            { 
                if (_session != null 
                    && _session.Settings.ClientConfig.UseEnhancedVisuals 
                    && !_session.DedicatedServer
                    && !_unloaded && _system != null 
                    && MyAPIGateway.Session != null) 
                    _system.Draw(MyAPIGateway.Session.Camera); 
            }
            catch (Exception e) { Report(e); }
        }

        public static void Remove(Controller controller)
        {
            try
            {
                if (_unloaded || _system == null || controller == null || controller.Entity == null) return;
                long id = controller.Entity.EntityId; Bindings.Remove(id);
                _system.Remove(id, _options.DebrisOnControllerRemoval && _options.DebrisSeconds > 0, _options.DebrisSeconds, _options.DebrisSpeed);
            }
            catch (Exception e) { Report(e); }
        }
        public static void Unload()
        {
            try { _unloaded = true; if (_system != null) _system.Dispose(); _system = null; _session = null; Bindings.Clear(); }
            catch (Exception e) { Report(e); }
        }
        private static void Report(Exception exception)
        {
            LastError = exception.Message; ErrorCount++;
            if (DsSession.Enforced.Debug >= 2 && ErrorCount <= 3 && VRage.Utils.MyLog.Default != null) VRage.Utils.MyLog.Default.WriteLine("[DSEnhancedVisuals] " + exception);
        }
    }
}
