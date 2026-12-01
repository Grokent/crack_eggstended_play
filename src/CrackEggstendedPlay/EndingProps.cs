using System;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>
    /// Puts the ending props back to their pre-ending state so a second Escaped or
    /// Cooked ending can actually run: the exit gate is rebuilt, the oven can accept a
    /// chicken again, and the dispatch box returns to its rest pose.
    /// </summary>
    internal static class EndingProps
    {
        internal static void ResetServer()
        {
            ExitDoor[] doors = UnityEngine.Object.FindObjectsByType<ExitDoor>(FindObjectsSortMode.None);
            foreach (ExitDoor door in doors)
            {
                if (door == null)
                {
                    continue;
                }
                Set(door, "_taken", false);
                door.Network_open = false;
                ResetDoorVisuals(door);
            }

            CoopOven oven = UnityEngine.Object.FindAnyObjectByType<CoopOven>();
            if (oven != null)
            {
                ResetOven(oven);
            }

            ChickenBox box = UnityEngine.Object.FindAnyObjectByType<ChickenBox>();
            if (box != null)
            {
                ResetBox(box);
            }
        }

        internal static void ResetClients()
        {
            ExitDoor[] doors = UnityEngine.Object.FindObjectsByType<ExitDoor>(FindObjectsSortMode.None);
            foreach (ExitDoor door in doors)
            {
                ResetDoorVisuals(door);
            }

            ChickenBox box = UnityEngine.Object.FindAnyObjectByType<ChickenBox>();
            if (box != null)
            {
                ResetBoxVisuals(box);
            }
            ClearToolboxHint();
        }

        /// <summary>
        /// Set once an overtime reset has run. The toolbox hint exists to point a
        /// first-time player at the refill shelf; after the crew has finished the game it
        /// is noise with no trigger left to clear it, so the component is disabled and
        /// its Update is suppressed for the rest of the session.
        /// </summary>
        internal static bool ToolboxHintSuppressed { get; private set; }

        private static void ClearToolboxHint()
        {
            ToolboxHintSuppressed = true;
            HudWaypoints.Clear("toolbox");
            Tips.MarkSeenQuietly("Hint_ToolboxRefill");

            // Include inactive objects: the hint marker is frequently inactive at wake
            // time, and FindAnyObjectByType skips it, which is why the marker kept
            // coming back. Disabling the component beats poking its private flag.
            ToolboxHintWaypoint[] hints = UnityEngine.Object.FindObjectsByType<ToolboxHintWaypoint>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (ToolboxHintWaypoint hint in hints)
            {
                if (hint == null)
                {
                    continue;
                }
                Set(hint, "_hinted", true);
                hint.enabled = false;
            }
            EggstendedPlayPlugin.Log?.LogInfo(
                $"[Overtime] toolbox hint suppressed ({hints.Length} instance(s) found).");
        }

        private static void ResetDoorVisuals(ExitDoor door)
        {
            Transform gate = Get<Transform>(door, "gate");
            if (gate != null)
            {
                gate.gameObject.SetActive(true);
            }

            Animation shattered = Get<Animation>(door, "shatteredGate");
            if (shattered != null)
            {
                shattered.Stop();
                shattered.Rewind();
                shattered.gameObject.SetActive(false);
            }

            GameObject explosion = Get<GameObject>(door, "explosion");
            if (explosion != null)
            {
                explosion.SetActive(false);
            }

            Light glow = Get<Light>(door, "glowLight");
            if (glow != null)
            {
                glow.intensity = 0f;
            }
            Light flash = Get<Light>(door, "impactFlash");
            if (flash != null)
            {
                flash.intensity = 0f;
            }
        }

        private static void ResetOven(CoopOven oven)
        {
            oven.StopAllCoroutines();
            Set(oven, "_sequence", null);
            Set(oven, "_cookingForReal", false);
            Set(oven, "_piecesRevealed", false);
            Set(oven, "_power", 0f);
            Set(oven, "_steamPower", 0f);
            Set(oven, "_firePower", 0f);

            CookedChicken spawned = Get<CookedChicken>(oven, "_spawnedChicken");
            if (spawned != null)
            {
                Set(oven, "_spawnedChicken", null);
                if (spawned.gameObject != null)
                {
                    NetworkServer.Destroy(spawned.gameObject);
                }
            }

            GameObject live = Get<GameObject>(oven, "_liveChicken");
            if (live != null)
            {
                live.SetActive(true);
            }
            GameObject cooked = Get<GameObject>(oven, "_cookedChicken");
            if (cooked != null)
            {
                cooked.SetActive(false);
            }

            System.Collections.Generic.List<ParticleSystem> steam = Get<System.Collections.Generic.List<ParticleSystem>>(oven, "_steamSystems");
            if (steam != null)
            {
                foreach (ParticleSystem ps in steam)
                {
                    if (ps != null)
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }
            System.Collections.Generic.List<ParticleSystem> stop = Get<System.Collections.Generic.List<ParticleSystem>>(oven, "_particlesToStop");
            if (stop != null)
            {
                foreach (ParticleSystem ps in stop)
                {
                    if (ps != null)
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }

            EggstendedPlayPlugin.Log?.LogInfo("[Props] oven reset; accepts a chicken again.");
        }

        private static void ResetBox(ChickenBox box)
        {
            PropertyInfo stateProp = AccessTools.Property(typeof(ChickenBox), "Network_state");
            if (stateProp != null)
            {
                stateProp.SetValue(box, Enum.ToObject(stateProp.PropertyType, 0));
            }
            ResetBoxVisuals(box);
        }

        private static void ResetBoxVisuals(ChickenBox box)
        {
            Transform moving = Get<Transform>(box, "_movingBox");
            Vector3 rest = GetVector(box, "_restPos");
            if (moving != null)
            {
                LeanTween.cancel(moving.gameObject);
                moving.position = rest;
                moving.rotation = Quaternion.identity;
                moving.localScale = Vector3.one;
            }
            Set(box, "_shown", false);

            GameObject boxed = Get<GameObject>(box, "_boxedChicken");
            if (boxed != null)
            {
                boxed.SetActive(false);
            }

            Animator lid = Get<Animator>(box, "_lidAnimator");
            if (lid != null)
            {
                lid.Rebind();
                lid.Update(0f);
            }

            FieldInfo rollField = AccessTools.Field(typeof(ChickenBox), "_roll");
            object roll = rollField?.GetValue(box);
            if (roll != null)
            {
                MethodInfo stop = AccessTools.Method(roll.GetType(), "Stop", new Type[] { typeof(float) });
                stop?.Invoke(roll, new object[] { 0.2f });
            }

            PropertyInfo pos = AccessTools.Property(typeof(ChickenBox), "Network_boxedPos");
            PropertyInfo rot = AccessTools.Property(typeof(ChickenBox), "Network_boxedRot");
            PropertyInfo scale = AccessTools.Property(typeof(ChickenBox), "Network_boxedScale");
            pos?.SetValue(box, rest);
            rot?.SetValue(box, Quaternion.identity);
            scale?.SetValue(box, Vector3.one);
        }

        private static T Get<T>(object target, string field) where T : class
        {
            return AccessTools.Field(target.GetType(), field)?.GetValue(target) as T;
        }

        private static Vector3 GetVector(object target, string field)
        {
            FieldInfo info = AccessTools.Field(target.GetType(), field);
            return info != null ? (Vector3)info.GetValue(target) : Vector3.zero;
        }

        private static void Set(object target, string field, object value)
        {
            AccessTools.Field(target.GetType(), field)?.SetValue(target, value);
        }
    }
}
