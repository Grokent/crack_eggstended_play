using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace CrackEggstendedPlay
{
    /// <summary>Server tells every client the overtime world is live and it is time to wake up.</summary>
    public struct OvertimeWakeMessage : NetworkMessage
    {
    }

    /// <summary>Server tells clients to rebuild the new egg at the overtime height.</summary>
    public struct OvertimeEggResizeMessage : NetworkMessage
    {
        public float totalHeight;
        public int eggSeed;
    }

    /// <summary>Server tells clients to black out for the reset/wake transition.</summary>
    public struct OvertimeBlackoutMessage : NetworkMessage
    {
    }

    internal static class OvertimeFlow
    {
        /// <summary>Server: an overtime world is loaded and the hatch event is armed.</summary>
        internal static bool Pending;

        /// <summary>Set while our own reset is loading so the save marker hook stays quiet.</summary>
        internal static bool SuppressMarker;

        private static bool _resetting;
        private static bool _endingSeen;
        private static bool _handlersRegistered;

        internal static void Init()
        {
            Writer<OvertimeWakeMessage>.write = WriteWake;
            Reader<OvertimeWakeMessage>.read = ReadWake;
            Writer<OvertimeEggResizeMessage>.write = WriteEggResize;
            Reader<OvertimeEggResizeMessage>.read = ReadEggResize;
            Writer<OvertimeBlackoutMessage>.write = WriteBlackout;
            Reader<OvertimeBlackoutMessage>.read = ReadBlackout;
            EnsureHandlers();
            EnsureOvertimeAnnouncement();
        }

        internal static void SendEggCatchUp(NetworkConnectionToClient conn)
        {
            if (!NetworkServer.active || conn == null || !EggEnlargement.EggSeedActive)
            {
                return;
            }
            float height = EggEnlargement.AppliedHeight > 0f
                ? EggEnlargement.AppliedHeight
                 : EggstendedPlayPlugin.EggHeight;
            conn.Send(new OvertimeEggResizeMessage
            {
                totalHeight = height,
                eggSeed = EggEnlargement.EggSeed
            });
            EggstendedPlayPlugin.Log?.LogInfo($"[Egg] sent overtime resize catch-up to connection {conn.connectionId}.");
        }

        internal static void ResetForNewScene()
        {
            Pending = false;
            _endingSeen = false;
            _resetting = false;
        }

        internal static void EnsureHandlers()
        {
            if (!NetworkClient.active)
            {
                _handlersRegistered = false;
                return;
            }
            if (_handlersRegistered)
            {
                return;
            }

            NetworkClient.RegisterHandler<OvertimeWakeMessage>(OnWake, false);
            NetworkClient.RegisterHandler<OvertimeEggResizeMessage>(OnEggResize, false);
            NetworkClient.RegisterHandler<OvertimeBlackoutMessage>(OnBlackout, false);
            _handlersRegistered = true;
            EggstendedPlayPlugin.Verbose("[Overtime] network handlers registered.");
        }

        private static void WriteWake(NetworkWriter writer, OvertimeWakeMessage message)
        {
        }

        private static OvertimeWakeMessage ReadWake(NetworkReader reader)
        {
            return default;
        }

        private static void WriteEggResize(NetworkWriter writer, OvertimeEggResizeMessage message)
        {
            writer.WriteFloat(message.totalHeight);
            writer.WriteInt(message.eggSeed);
        }

        private static OvertimeEggResizeMessage ReadEggResize(NetworkReader reader)
        {
            return new OvertimeEggResizeMessage
            {
                totalHeight = reader.ReadFloat(),
                eggSeed = reader.ReadInt()
            };
        }

        private static void WriteBlackout(NetworkWriter writer, OvertimeBlackoutMessage message)
        {
        }

        private static OvertimeBlackoutMessage ReadBlackout(NetworkReader reader)
        {
            return default;
        }

        private static void OnBlackout(OvertimeBlackoutMessage message)
        {
            EndUi.ShowBlackout();
        }

        private static void OnEggResize(OvertimeEggResizeMessage message)
        {
            EggstendedPlayPlugin.Log?.LogInfo($"[Egg] resize message: {message.totalHeight:0.###} m, seed {message.eggSeed}.");
            EggEnlargement.SetSeed(message.eggSeed);
            EggstendedPlayPlugin.Instance.StartCoroutine(EggEnlargement.ResizeAndRebuild(message.totalHeight, true));
        }

        private static void OnWake(OvertimeWakeMessage message)
        {
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] wake received.");
            EnsureOvertimeAnnouncement();
            EndUi.Wake();
        }

        // ------------------------------------------------------------- server side

        internal static void OnServerEndGame(GameEnding ending)
        {
            if (!NetworkServer.active || ending == GameEnding.None || _endingSeen || _resetting)
            {
                return;
            }

            _endingSeen = true;
            EggstendedPlayPlugin.Log?.LogInfo($"[Overtime] ending {ending} seen; overtime is queued.");
            EggstendedPlayPlugin.Instance.StartCoroutine(FallbackTimer());
        }

        private static IEnumerator FallbackTimer()
        {
            float fallback = EggstendedPlayPlugin.CreditsFallbackSeconds;
            if (fallback <= 0f)
            {
                yield break;
            }
            float started = Time.realtimeSinceStartup;
            while (_endingSeen && !_resetting && Time.realtimeSinceStartup - started < fallback)
            {
                yield return null;
            }
            if (_endingSeen && !_resetting)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Overtime] credits never finished; starting the reset on the fallback timer.");
                ServerCreditsDone();
            }
        }

        /// <summary>The host pressed the ending's Exit to Menu button; continue instead.</summary>
        internal static void ServerExitToMenuPressed()
        {
            if (!NetworkServer.active)
            {
                return;
            }
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] exit-to-menu intercepted; starting overtime.");
            _endingSeen = true;
            ServerCreditsDone();
        }

        /// <summary>
        /// Console command: replace the egg now, reusing the same reset/setup routine as a
        /// real ending, but without the ending sequence or credits. The routine blacks the
        /// screen, saves, loads the checkpoint, rebuilds the egg with a new seed and wakes the
        /// crew in their beds; the hatch then starts the normal delivery.
        /// </summary>
        internal static bool ServerTossEgg(out string message)
        {
            if (!NetworkServer.active)
            {
                message = "EGG TOSS is host-side.";
                return false;
            }
            if (_resetting)
            {
                message = "A reset is already running.";
                return false;
            }
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] EGG TOSS: rebuilding the egg without an ending.");
            _endingSeen = true;
            ServerCreditsDone();
            message = "Egg tossed: resetting the world and rebuilding the egg.";
            return true;
        }

        /// <summary>Called by the host client when its credits finish or are skipped.</summary>
        internal static void ServerCreditsDone()
        {
            if (!NetworkServer.active || _resetting || !_endingSeen)
            {
                return;
            }
            _endingSeen = false;
            EggstendedPlayPlugin.Instance.StartCoroutine(ServerResetRoutine());
        }

        private static IEnumerator ServerResetRoutine()
        {
            _resetting = true;
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] starting world reset.");
            if (NetworkServer.active)
            {
                NetworkServer.SendToReady(default(OvertimeBlackoutMessage));
            }
            if (NetworkClient.active)
            {
                EndUi.ShowBlackout();
            }

            SaveManager save = SaveManager.Instance;
            if (save == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] no SaveManager; reset aborted.");
                _resetting = false;
                yield break;
            }

            float waitUntil = Time.realtimeSinceStartup + 60f;
            while ((save.IsLoading || save.AsyncSaveRunning) && Time.realtimeSinceStartup < waitUntil)
            {
                yield return null;
            }

            // Never replace the egg during the ending's aerial shot. The host's
            // cinematic keeps the camera over the old work until it cuts away.
            float cinemaUntil = Time.realtimeSinceStartup + 45f;
            while (CinematicSequence.AnyPlaying && Time.realtimeSinceStartup < cinemaUntil)
            {
                yield return null;
            }
            if (CinematicSequence.AnyPlaying)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Overtime] cinematic never ended; stopping it before the reset.");
                EndUi.StopCinematics();
            }

            // Drop rack-stowed tools, pop planted mining rigs off the old egg and eject
            // embedded support spikes only now, after the aerial shot and during the
            // credits/black, so the player's last view of their work is intact.
            int released = RackTools.ServerDropAllRackTools();
            int rigs = StoryMiningRig.ServerDetachAllRigs();
            int spikes = EjectSupportSpikes();
            if (released > 0 || rigs > 0 || spikes > 0)
            {
                yield return new WaitForSecondsRealtime(3f);
            }

            if (save.SaveBlockedReason != null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] saving is blocked: " + save.SaveBlockedReason + "; reset aborted.");
                _resetting = false;
                yield break;
            }

            save.Save();
            yield return null;

            string path = SaveSlots.WorldPath(SaveSlots.SelectedSlot);
            SaveFile.ReadResult read = SaveFile.Read(path, SaveFile.LocalHostId);
            if (!read.ok)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] couldn't read the ending save: " + read.error + "; reset aborted.");
                _resetting = false;
                yield break;
            }

            WorldSaveData data;
            try
            {
                data = JsonUtility.FromJson<WorldSaveData>(read.json);
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] ending save is unreadable: " + ex.Message + "; reset aborted.");
                _resetting = false;
                yield break;
            }

            if (data == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] ending save decoded to nothing; reset aborted.");
                _resetting = false;
                yield break;
            }

            // The egg, all loose egg material, and every player-built scaffold go away.
            data.egg = null;
            data.scaffold = null;
            data.pickups = null;
            data.removedDepositIndices = null;

            // Put vehicles and pushable scaffolds back where the day-zero baseline had them.
            string baselinePath = SaveSlots.BaselinePath(SaveSlots.SelectedSlot);
            SaveFile.ReadResult baselineRead = SaveFile.Read(baselinePath, SaveFile.LocalHostId);
            if (baselineRead.ok)
            {
                try
                {
                    WorldSaveData baseline = JsonUtility.FromJson<WorldSaveData>(baselineRead.json);
                    if (baseline != null)
                    {
                        data.vehicles = baseline.vehicles;
                        data.pushableScaffolds = baseline.pushableScaffolds;
                    }
                }
                catch (Exception ex)
                {
                    EggstendedPlayPlugin.Log?.LogWarning("[Overtime] baseline is unreadable, leaving vehicle positions alone: " + ex.Message);
                }
            }

            try
            {
                SaveFile.Write(path, JsonUtility.ToJson(data), SaveFile.LocalHostId);
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] couldn't write the overtime save: " + ex.Message + "; reset aborted.");
                _resetting = false;
                yield break;
            }

            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] overtime save written; loading checkpoint.");

            // Recover the ragdoll before the checkpoint's plain teleport, otherwise
            // its bones stay in the lab and the player is flung through the geometry.
            RecoverAllPlayersToSpawns();
            SuppressMarker = true;
            save.LoadCheckpoint();
            yield return null;
            yield return null;

            float loadUntil = Time.realtimeSinceStartup + 300f;
            while (save.IsLoading && Time.realtimeSinceStartup < loadUntil)
            {
                yield return null;
            }
            SuppressMarker = false;

            if (save.IsLoading)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] checkpoint load did not finish; overtime remains armed but clients may desync.");
            }

            float eggHeight = EggstendedPlayPlugin.EggHeight;
            int eggSeed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            EggEnlargement.SetSeed(eggSeed);
            yield return EggEnlargement.ResizeAndRebuild(eggHeight, true);
            EggEnlargement.WriteMarker(eggHeight, eggSeed);
            if (NetworkServer.active)
            {
                NetworkServer.SendToReady(new OvertimeEggResizeMessage { totalHeight = eggHeight, eggSeed = eggSeed });
            }

            ReArmEnding();
            RecoverAllPlayersToSpawns();
            SleepAllPlayersInBeds();
            yield return new WaitForSecondsRealtime(1.5f);
            WakeAllPlayersOnly();
            // Guarantee the crew is in the quarters after the reset, even if the sleep/wake
            // path stalls (seen when tossing twice in a row).
            RecoverAllPlayersToSpawns();
            Pending = true;
            NetworkServer.SendToReady(new OvertimeWakeMessage());
            if (NetworkClient.active)
            {
                // The host's own loopback message may arrive a frame later; waking twice is harmless.
                EndUi.Wake();
            }
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] world reset complete; waiting for the hatch.");
            _resetting = false;
        }

        private static void RecoverAllPlayersToSpawns()
        {
            if (GameManager.instance == null)
            {
                return;
            }
            foreach (PlayerController controller in GameManager.instance.GetAllPlayerControllers())
            {
                if (controller == null || controller.player == null)
                {
                    continue;
                }
                // RecoverTo clears a live ragdoll before moving the capsule. A plain
                // teleport while the ragdoll bones are still in the lab is what threw
                // the player through the map.
                var (position, rotation) = GameManager.instance.GetSpawnPoint(controller.index);
                controller.player.ServerRecoverTo(position, rotation);
                controller.player.ServerWakeUp();
            }
        }

        private static void SleepAllPlayersInBeds()
        {
            if (GameManager.instance == null)
            {
                return;
            }
            foreach (PlayerController controller in GameManager.instance.GetAllPlayerControllers())
            {
                if (controller == null || controller.player == null)
                {
                    continue;
                }
                Vector3 position;
                Quaternion rotation;
                Bed bed = Bed.GetForPlayer(controller.index);
                if (bed != null && bed.SleepPoint != null)
                {
                    position = bed.SleepPoint.position;
                    rotation = bed.SleepPoint.rotation;
                }
                else
                {
                    (position, rotation) = GameManager.instance.GetSpawnPoint(controller.index);
                }
                controller.player.ServerRecoverTo(position, rotation);
                controller.player.ServerSleepInBed(position, 0f, tweenOntoBed: false);
            }
        }

        private static void WakeAllPlayersOnly()
        {
            if (GameManager.instance == null)
            {
                return;
            }
            foreach (PlayerController controller in GameManager.instance.GetAllPlayerControllers())
            {
                if (controller != null && controller.player != null)
                {
                    controller.player.ServerWakeUp();
                }
            }
        }

        private static int EjectSupportSpikes()
        {
            TerrainSpike[] spikes = UnityEngine.Object.FindObjectsByType<TerrainSpike>(FindObjectsSortMode.None);
            EggMeshGenerator egg = UnityEngine.Object.FindAnyObjectByType<EggMeshGenerator>();
            Vector3 centre = egg != null ? egg.transform.position : Vector3.zero;
            int ejected = 0;
            foreach (TerrainSpike spike in spikes)
            {
                if (spike == null || !spike.IsEmbedded || spike.Holder != null)
                {
                    continue;
                }
                spike.ServerComeLoose();
                Rigidbody body = spike.GetComponent<Rigidbody>();
                if (body == null)
                {
                    continue;
                }
                body.isKinematic = false;
                body.useGravity = true;
                Vector3 outward = spike.transform.position - centre;
                if (outward.sqrMagnitude < 0.01f)
                {
                    outward = Vector3.up;
                }
                Vector3 velocity = outward.normalized * 12f + Vector3.up * 3f + UnityEngine.Random.insideUnitSphere * 2f;
                body.linearVelocity = velocity;
                body.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;
                ejected++;
            }
            if (ejected > 0)
            {
                EggstendedPlayPlugin.Log?.LogInfo($"[Overtime] ejected {ejected} embedded support spike(s).");
            }
            return ejected;
        }

        private static void ReArmEnding()
        {
            GameEndController end = UnityEngine.Object.FindAnyObjectByType<GameEndController>();
            if (end != null)
            {
                end.Network_ending = GameEnding.None;
                SetField(end, "_endingUnderway", false);
                SetField(end, "_registered", 0);
                SetField(end, "_eaten", 0);
                SetField(end, "_debugNames", null);
            }
            else
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Overtime] no GameEndController to re-arm.");
            }

            BreakManager breakManager = BreakManager.instance;
            if (breakManager != null)
            {
                SetField(breakManager, "_endGameStarted", false);
                // ServerBeginEndGame freezes the day clock for the credits. The frozen
                // flag is a plain server field and survives the checkpoint load, so
                // StartWork's Resume would otherwise be a no-op and the work clock would
                // never tick again.
                breakManager.Clock?.Unfreeze();
            }

            EndingProps.ResetServer();
        }

        // ------------------------------------------------------------- hatch

        internal static void OnStartWork()
        {
            if (!NetworkServer.active || !Pending)
            {
                return;
            }

            Pending = false;
            EggstendedPlayPlugin.Log?.LogInfo("[Overtime] hatch opened; playing the replacement egg delivery.");

            OvertimeWorkOrders.Begin();

            BreakManager breakManager = BreakManager.instance;
            EggClawIntro claw = UnityEngine.Object.FindAnyObjectByType<EggClawIntro>();
            if (breakManager != null && claw != null)
            {
                breakManager.Network_eggTouchdownTime = GameTime.Now + claw.SecondsUntilTouchdown;
            }

            // The ending froze the day clock; StartWork's own Resume already ran (and
            // no-opped) before this postfix. Clear the freeze and start it explicitly so
            // the workday counts up again as soon as the hatch opens.
            if (GameMode.IsStory && breakManager != null && breakManager.Clock != null)
            {
                breakManager.Clock.Unfreeze();
                breakManager.Clock.Resume();
                EggstendedPlayPlugin.Log?.LogInfo("[Overtime] day clock unfrozen and resumed with the hatch.");
            }

            // Arm before the RPC: the host's EventDirector.Update can run before the
            // loopback Play arrives, and a due day event would otherwise start first.
            if (claw != null)
            {
                EggDeliveryLock.Begin("overtime hatch");
            }

            AnnounceOvertime();

            MethodInfo playClaw = AccessTools.Method(typeof(BreakManager), "RpcPlayClawIntro");
            if (playClaw != null && breakManager != null)
            {
                playClaw.Invoke(breakManager, null);
            }
            else
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] could not find BreakManager.RpcPlayClawIntro.");
            }
        }

        private static void AnnounceOvertime()
        {
            PADirector director = PADirector.instance;
            if (director == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] no PADirector; overtime announcement not played.");
                return;
            }

            EnsureOvertimeAnnouncement();
            director.ServerAnnounce("IncOvertimeBegin");
            director.ServerAnnounce("OvertimeApproved");
        }

        private static void EnsureOvertimeAnnouncement()
        {
            PAScript script = PAScript.Instance;
            if (script == null)
            {
                EggstendedPlayPlugin.Log?.LogError("[Overtime] no PAScript; cannot add the overtime line.");
                return;
            }
            if (script.Find("OvertimeApproved") == null)
            {
                PAAnnouncementDef def = new PAAnnouncementDef
                {
                    id = "OvertimeApproved",
                    occurrences = new List<PAOccurrence>
                    {
                        new PAOccurrence
                        {
                            options = new List<List<PALine>>
                            {
                                new List<PALine>
                                {
                                    new PALine { key = "PA_OvertimeApproved" }
                                }
                            }
                        }
                    }
                };
                script.announcements.Add(def);
                EggstendedPlayPlugin.Verbose("[Overtime] added the OvertimeApproved PA line.");
            }
        }

        // ------------------------------------------------------------- helpers

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = AccessTools.Field(target.GetType(), name);
            if (field == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning($"[Overtime] field '{name}' not found on {target.GetType().Name}.");
                return;
            }
            field.SetValue(target, value);
        }

    }
}
