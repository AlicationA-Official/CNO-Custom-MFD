using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using CnoEvil.Components;
using CnoEvil.Config;
using CnoEvil.Patches;
using HarmonyLib;

namespace CnoCustomMfd
{
    internal static class CockpitPatches
    {
        private sealed class Screen
        {
            internal TacScreen TacScreen;
            internal Aircraft Aircraft;
            internal Cockpit Cockpit;
        }

        private static readonly List<Screen> Screens = new List<Screen>();
        private static readonly AccessTools.FieldRef<FlightHud, Aircraft> HudAircraft =
            AccessTools.FieldRefAccess<FlightHud, Aircraft>("aircraft");
        internal static readonly AccessTools.FieldRef<TacScreenPortalMFD, Aircraft> PortalAircraft =
            AccessTools.FieldRefAccess<TacScreenPortalMFD, Aircraft>("_aircraft");
        private static readonly MethodInfo PortalPredicate = AccessTools.Method(
            typeof(TacScreenPortalMFD), "IsPresetActive");
        private static readonly MethodInfo AdvancedPredicate = AccessTools.Method(
            typeof(TacScreenPatches), "IsAdvancedCanvasActive");
        private static readonly MethodInfo SuppressPredicate = AccessTools.Method(
            typeof(TacScreenPatches), "IsVanillaRadarSuppressed");
        private static bool refresh;

        internal static Aircraft ViewAircraft => FlightHud.i ? HudAircraft(FlightHud.i) : null;

        internal static void Install(Harmony harmony)
        {
            Patch(harmony, typeof(BootHandler), "StartScreens", null, nameof(TrackScreenStartup));
            Patch(harmony, typeof(TacScreenPatches), "ApplyPreset", nameof(RememberScreen), nameof(ApplyPresetPolicy));
            // 1.1.9 builds the screen in stages. ApplyPreset and Update still
            // select the preset, but only older versions also check it here.
            var initialize = AccessTools.Method(typeof(TacScreenPortalMFD), "Initialize");
            if (initialize != null && PatchProcessor.GetOriginalInstructions(initialize)
                .Exists(instruction => instruction.Calls(PortalPredicate)))
                Patch(harmony, typeof(TacScreenPortalMFD), "Initialize", null, nameof(PortalInstancePolicy));
            Patch(harmony, typeof(TacScreenPortalMFD), "Update", null, nameof(PortalUpdatePolicy));
            Patch(harmony, typeof(HMDPortalPages), "CanShow", null, nameof(PortalInstancePolicy));
            Patch(harmony, typeof(CockpitAttitudeDisplay), "Update", null, nameof(AttitudePolicy));

            foreach (string method in new[]
            {
                "TacScreen_OnRadarWarning_Prefix", "TacScreen_OnRadarWarning_Postfix",
                "UpdateMissileWarning_Prefix", "TacScreen_OnRadarScan_Prefix", "TacScreen_OnOpticalScan_Prefix"
            })
                Patch(harmony, typeof(TacScreenPatches), method, null, nameof(ViewPolicy));
            Patch(harmony, typeof(NozzleGaugePatches), "Refresh_Postfix", null, nameof(ViewPolicy));
        }

        private static void Patch(Harmony harmony, Type type, string name, string prefix, string transpiler)
        {
            var original = AccessTools.Method(type, name);
            if (original == null)
                throw new MissingMethodException(type.FullName, name);
            harmony.Patch(original,
                prefix: prefix == null ? null : new HarmonyMethod(typeof(CockpitPatches), prefix),
                transpiler: new HarmonyMethod(typeof(CockpitPatches), transpiler));
        }

        private static void RememberScreen(TacScreen __0, Aircraft __1, Cockpit __2)
        {
            if (!__0 || !__1)
                return;
            Screens.RemoveAll(screen => !screen.TacScreen || !screen.Aircraft);
            var existing = Screens.Find(screen => screen.TacScreen == __0);
            if (existing == null)
            {
                existing = new Screen { TacScreen = __0 };
                Screens.Add(existing);
            }
            existing.Aircraft = __1;
            existing.Cockpit = __2;
        }

        internal static void RequestRefresh() => refresh = true;

        internal static void Refresh()
        {
            if (!refresh)
                return;
            refresh = false;
            foreach (var screen in Screens.ToArray())
                if (screen.TacScreen && screen.Aircraft && !screen.Aircraft.disabled)
                    TacScreenPatches.ApplyPreset(screen.TacScreen, screen.Aircraft, screen.Cockpit);
        }

        internal static void Restore()
        {
            RequestRefresh();
            Refresh();
            Screens.Clear();
        }

        private static bool PortalOn(Aircraft aircraft)
        {
            if (!CnoEvilConfig.IsModActive)
                return false;
            var mode = Plugin.Instance?.ModeFor(aircraft) ?? CockpitMode.FollowCNO;
            return mode == CockpitMode.PortalMFD ||
                (mode == CockpitMode.FollowCNO &&
                CnoEvilConfig.TacScreenDisplayPreset.Value == CnoEvilConfig.TacScreenPreset.PortalMFD);
        }

        private static bool AdvancedOn(Aircraft aircraft) => CnoEvilConfig.IsModActive &&
            (Plugin.Instance?.ModeFor(aircraft) ?? CockpitMode.FollowCNO) == CockpitMode.FollowCNO &&
            CnoEvilConfig.TacScreenDisplayPreset.Value == CnoEvilConfig.TacScreenPreset.AdvancedCanvas;

        private static bool SuppressFor(Aircraft aircraft) => PortalOn(aircraft) || AdvancedOn(aircraft);

        private static bool AllowAttitude(bool wanted, Aircraft aircraft) =>
            wanted && Plugin.Instance?.ModeFor(aircraft) != CockpitMode.KeepAircraft;

        private static IEnumerable<CodeInstruction> AttitudePolicy(IEnumerable<CodeInstruction> il)
        {
            var type = typeof(CockpitAttitudeDisplay);
            var wanted = AccessTools.Method(type, "Wanted");
            var aircraft = AccessTools.Field(type, "_aircraft");
            bool replaced = false;
            foreach (var instruction in il)
            {
                yield return instruction;
                if (!instruction.Calls(wanted))
                    continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, aircraft);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CockpitPatches), nameof(AllowAttitude)));
                replaced = true;
            }
            if (!replaced)
                throw new InvalidOperationException("The installed CNO-EVIL attitude display did not match.");
        }

        private static IEnumerable<CodeInstruction> ApplyPresetPolicy(IEnumerable<CodeInstruction> il) =>
            ReplacePredicates(il, () => new[] { new CodeInstruction(OpCodes.Ldarg_1) });

        // StartScreens launches one asynchronous fade per panel. The game clears
        // IsBooting before those fades finish, so CNO can snapshot a zero alpha.
        private sealed class Startup { internal int Pending; }
        private static readonly ConditionalWeakTable<BootHandler, Startup> Startups =
            new ConditionalWeakTable<BootHandler, Startup>();

        private static async UniTask TrackFade(UniTask fade, BootHandler handler)
        {
            var startup = Startups.GetValue(handler, _ => new Startup());
            startup.Pending++;
            try { await fade; }
            finally { startup.Pending--; }
        }

        private static bool StillStarting(bool booting, BootHandler handler) =>
            booting || (!ReferenceEquals(handler, null) &&
                Startups.TryGetValue(handler, out var startup) && startup.Pending > 0);

        private static IEnumerable<CodeInstruction> TrackScreenStartup(IEnumerable<CodeInstruction> il)
        {
            var activate = AccessTools.Method(typeof(BootHandler), "ActivateWithDelay");
            bool found = false;
            foreach (var instruction in il)
            {
                yield return instruction;
                if (!instruction.Calls(activate))
                    continue;
                // Pass the wrapped task to the game's existing Forget() exactly once.
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CockpitPatches), nameof(TrackFade)));
                found = true;
            }
            if (!found)
                throw new InvalidOperationException("BootHandler screen activation did not match.");
        }

        private static IEnumerable<CodeInstruction> PortalUpdatePolicy(
            IEnumerable<CodeInstruction> il, MethodBase __originalMethod)
        {
            var type = typeof(TacScreenPortalMFD);
            var isBooting = AccessTools.Method(type, "IsBooting");
            var handler = AccessTools.Field(type, "_bootHandler");
            bool found = false;
            foreach (var instruction in PortalInstancePolicy(il, __originalMethod))
            {
                yield return instruction;
                if (!instruction.Calls(isBooting))
                    continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, handler);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CockpitPatches), nameof(StillStarting)));
                found = true;
            }
            if (!found)
                throw new InvalidOperationException("CNO-EVIL cockpit startup check did not match.");
        }

        private static IEnumerable<CodeInstruction> PortalInstancePolicy(
            IEnumerable<CodeInstruction> il, MethodBase __originalMethod)
        {
            var aircraft = AccessTools.Field(__originalMethod.DeclaringType, "_aircraft");
            return ReplacePredicates(il, () => new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, aircraft)
            });
        }

        private static IEnumerable<CodeInstruction> ViewPolicy(IEnumerable<CodeInstruction> il) =>
            ReplacePredicates(il, () => new[]
            {
                new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(CockpitPatches), nameof(ViewAircraft)))
            });

        private static IEnumerable<CodeInstruction> ReplacePredicates(
            IEnumerable<CodeInstruction> il, Func<CodeInstruction[]> loadAircraft)
        {
            bool replaced = false;
            foreach (var instruction in il)
            {
                string target = null;
                if (instruction.Calls(PortalPredicate)) target = nameof(PortalOn);
                if (instruction.Calls(AdvancedPredicate)) target = nameof(AdvancedOn);
                if (instruction.Calls(SuppressPredicate)) target = nameof(SuppressFor);
                if (target != null)
                {
                    var loads = loadAircraft();
                    loads[0].labels.AddRange(instruction.labels);
                    instruction.labels.Clear();
                    foreach (var load in loads)
                        yield return load;
                    instruction.operand = AccessTools.Method(typeof(CockpitPatches), target);
                    replaced = true;
                }
                yield return instruction;
            }
            if (!replaced)
                throw new InvalidOperationException("The installed CNO-EVIL display predicates did not match.");
        }
    }
}
