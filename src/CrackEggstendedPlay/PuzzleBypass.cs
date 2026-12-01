using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using TMPro;
using UnityEngine;

namespace CrackEggstendedPlay
{
    public struct PuzzleBypassMessage : NetworkMessage
    {
    }

    public struct PuzzleBypassResultMessage : NetworkMessage
    {
        public byte code;
    }

    /// <summary>
    /// Paid near-instant solve for the current containment puzzle. Everything visible on
    /// the device comes from the game's own badge reader prefab: its display widget, its
    /// slot transforms and its insert animation. This component only drives the text and
    /// starts the insert.
    /// </summary>
    internal sealed class PuzzleBypassReader : Interactable
    {
        private TMP_Text _label;
        private BadgeReader _readerProxy;
        private IdBadge _insertedBadge;
        private float _badgeReturnAt;
        private float _boughtUntil;
        private float _nextRefresh;
        private bool _syncingDisplay;

        internal void Init(TMP_Text label, BadgeReader readerProxy)
        {
            _label = label;
            _readerProxy = readerProxy;
            if (_readerProxy != null)
            {
                // The game's own badge tween also drives this display: IdBadge calls
                // SetDisplayState(true) when the badge lands and SetDisplayState(false)
                // when it is pulled out, which stamps the prefab's placeholder text and
                // then switches the screen off. Listening to the event (fired at the end
                // of SetDisplayState, i.e. after the text is written) lets us put our text
                // back in the same frame, and keep the device lit.
                _readerProxy.OnDisplayStateChanged += OnDisplayToggled;
                // Show the device's "on" display so the prefab's placeholder text is not
                // what the player reads before anyone interacts.
                _readerProxy.SetDisplayState(true);
            }
            Refresh(true);
        }

        private void OnDestroy()
        {
            if (_readerProxy != null)
            {
                _readerProxy.OnDisplayStateChanged -= OnDisplayToggled;
            }
        }

        private void OnDisplayToggled(bool on)
        {
            if (_syncingDisplay || _readerProxy == null)
            {
                return;
            }
            _syncingDisplay = true;
            try
            {
                // This is a service reader, not a sign-in station: the badge coming back
                // out should not leave the screen dark. The guard stops the re-entrant
                // event from looping.
                if (!on)
                {
                    _readerProxy.SetDisplayState(true);
                }
                Refresh(true);
            }
            finally
            {
                _syncingDisplay = false;
            }
        }

        public override string PromptKey => "Prompt_PuzzleBypass";

        public override bool CanInteract(PlayerItemHolder holder)
        {
            CreatureWarningDirector director = CreatureWarningDirector.instance;
            return director != null && director.WarningActive;
        }

        public override void Interact(PlayerItemHolder holder)
        {
            if (NetworkClient.active)
            {
                NetworkClient.Send(new PuzzleBypassMessage());
            }

            // The game's own insert: IdBadge tweens the held badge into this reader's
            // SlideInStart/End, exactly like every other badge reader in the lab.
            IdBadge badge = holder != null ? holder.Badge : null;
            if (badge != null && _readerProxy != null)
            {
                _insertedBadge = badge;
                badge.InsertIntoReader(_readerProxy);
                _badgeReturnAt = Time.time + Mathf.Max(1.4f, badge.InsertDuration + 0.8f);
            }
        }

        internal void ShowPurchased()
        {
            _boughtUntil = Time.unscaledTime + 4f;
            if (_readerProxy != null)
            {
                // Fires OnDisplayStateChanged, which rewrites the text for the new state.
                _readerProxy.SetDisplayState(true);
                return;
            }
            Refresh(true);
        }

        private void Update()
        {
            float now = Time.unscaledTime;

            if (_badgeReturnAt > 0f && Time.time >= _badgeReturnAt)
            {
                _badgeReturnAt = 0f;
                if (_insertedBadge != null)
                {
                    _insertedBadge.ReturnFromReader();
                    _insertedBadge = null;
                }
            }

            if (now < _nextRefresh)
            {
                return;
            }
            _nextRefresh = now + 0.2f;

            if (_boughtUntil > 0f && now >= _boughtUntil)
            {
                _boughtUntil = 0f;
            }
            Refresh(false);
        }

        private void Refresh(bool force)
        {
            if (_label == null)
            {
                return;
            }
            CreatureWarningDirector director = CreatureWarningDirector.instance;
            bool bought = _boughtUntil > Time.unscaledTime;
            bool active = director != null && director.WarningActive;

            string text;
            if (bought)
            {
                text = "PURCHASED";
            }
            else if (active)
            {
                int cents = PuzzleBypassFlow.PriceCentsForStep(director.SolvesThisCycle);
                text = "AUTO-SEDATE\n$" + (cents / 100).ToString("N0");
            }
            else
            {
                text = "AUTO-SEDATE\nIDLE";
            }

            if (force || _label.text != text)
            {
                _label.text = text;
            }
            _label.color = bought ? new Color(0.75f, 1f, 0.8f) : Color.white;
        }
    }

    /// <summary>Logs when the reader is torn down, so a destroy loop is visible in the log.</summary>
    internal sealed class PuzzleBypassReaderProbe : MonoBehaviour
    {
        private static int _reports;

        private void OnDestroy()
        {
            if (_reports >= 3)
            {
                return;
            }
            _reports++;
            EggstendedPlayPlugin.Log?.LogWarning(
                "[Bypass] reader destroyed at " + (this != null ? transform.position.ToString() : "?") +
                "\n" + System.Environment.StackTrace);
        }
    }

    internal static class PuzzleBypassFlow
    {
        private static bool _serverRegistered;
        private static bool _clientRegistered;
        private static bool _serializersReady;
        private static bool _spawned;
        private static bool _spawnRunning;
        private static GameObject _reader;
        private static float _retryAfter;
        private static int _spawnLogs;

        internal static void ResetForScene()
        {
            _spawned = false;
            _spawnRunning = false;
            if (_reader != null)
            {
                UnityEngine.Object.Destroy(_reader);
                _reader = null;
            }
        }

        /// <summary>Debug: drop the reader in front of the camera so it can be eyeballed.</summary>
        internal static void Update()
        {
            if (!_serializersReady)
            {
                Writer<PuzzleBypassMessage>.write = WriteEmpty;
                Reader<PuzzleBypassMessage>.read = ReadEmpty;
                Writer<PuzzleBypassResultMessage>.write = WriteResult;
                Reader<PuzzleBypassResultMessage>.read = ReadResult;
                _serializersReady = true;
            }

            if (NetworkServer.active)
            {
                if (!_serverRegistered)
                {
                    NetworkServer.RegisterHandler<PuzzleBypassMessage>(OnServerRequest, false);
                    _serverRegistered = true;
                }
            }
            else
            {
                _serverRegistered = false;
            }

            if (NetworkClient.active)
            {
                if (!_clientRegistered)
                {
                    NetworkClient.RegisterHandler<PuzzleBypassResultMessage>(OnClientResult, false);
                    _clientRegistered = true;
                }
            }
            else
            {
                _clientRegistered = false;
            }

            // OnSceneLoaded can fire before the director exists, or the plugin can load
            // after the scene. Try again from Update until a reader exists. The game can
            // also unload the room's scene, which destroys the reader without our field
            // being cleared; treat that as "not spawned yet".
            if ((!_spawned || _reader == null) && !_spawnRunning && Time.unscaledTime >= _retryAfter &&
                EggstendedPlayPlugin.BypassReaderEnabled.Value &&
                CreatureWarningDirector.instance != null && EggstendedPlayPlugin.Instance != null)
            {
                _spawned = false;
                _spawnRunning = true;
                _retryAfter = Time.unscaledTime + 1f;
                EggstendedPlayPlugin.Instance.StartCoroutine(SpawnWhenReady());
            }
        }

        internal static int PriceCentsForStep(int step)
        {
            switch (Mathf.Clamp(step, 0, 2))
            {
                case 0:
                    return 5000;
                case 1:
                    return 15000;
                default:
                    return 25000;
            }
        }

        internal static IEnumerator SpawnWhenReady()
        {
            if (!EggstendedPlayPlugin.BypassReaderEnabled.Value || _spawned)
            {
                _spawnRunning = false;
                yield break;
            }
            EggstendedPlayPlugin.Log?.LogInfo("[Bypass] waiting for the calming station...");
            for (int i = 0; i < 600; i++)
            {
                CreatureWarningDirector director = CreatureWarningDirector.instance;
                if (director != null)
                {
                    if (TrySpawn(director))
                    {
                        _spawned = true;
                        _spawnRunning = false;
                        yield break;
                    }
                }
                yield return null;
            }
            _spawnRunning = false;
            EggstendedPlayPlugin.Log?.LogWarning("[Bypass] timed out waiting for the calming station.");
        }

        private static bool TrySpawn(CreatureWarningDirector director)
        {
            if (_reader != null)
            {
                return true;
            }
            ComputerStation station = StationOf(director);
            if (station == null)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Bypass] calming station not found.");
                return false;
            }
            BadgeReader anchor = AccessTools.Field(typeof(ComputerStation), "badgeReader")?.GetValue(station) as BadgeReader;
            BadgeReader visual = anchor;
            if (visual == null)
            {
                visual = FindDeskReader();
            }
            RectTransform screen = AccessTools.Field(typeof(ComputerStation), "screenRect")?.GetValue(station) as RectTransform;
            LogSceneOnce(station);

            float height = EggstendedPlayPlugin.BypassReaderHeight.Value;
            float rightOffset = EggstendedPlayPlugin.BypassReaderRight.Value;
            float forwardOffset = EggstendedPlayPlugin.BypassReaderForward.Value;
            Vector3 position;
            Quaternion rotation;
            Transform parent = station.transform;
            if (anchor != null)
            {
                position = anchor.transform.position;
                rotation = anchor.transform.rotation;
            }
            else if (TryReferenceSpot(station, visual, out Vector3 refPosition, out Quaternion refRotation))
            {
                // Reproduce the exact offset another desk uses between its monitor and
                // its badge reader, so this one sits and faces the same way.
                position = refPosition;
                rotation = refRotation;
            }
            else if (TryDeskSpot(station, out Vector3 deskPosition, out Quaternion deskRotation, out Transform desk))
            {
                // Sit on the bare right-hand end of the desk: the screen is centred under
                // the monitor, which put the reader inside the monitor shell.
                position = deskPosition;
                rotation = deskRotation;
                parent = desk;
            }
            else
            {
                position = station.transform.position + Vector3.up * 0.95f;
                rotation = station.transform.rotation;
            }

            // Nudge in the reader's own frame: right moves towards the monitor, forward
            // moves towards the front edge of the desk.
            position += rotation * Vector3.right * rightOffset
                + rotation * Vector3.forward * forwardOffset
                + Vector3.up * height;

            GameObject readerObject;
            try
            {
                readerObject = BuildReaderProp(parent, position, rotation, visual);
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Bypass] couldn't build the reader prop: " + ex);
                return false;
            }

            _reader = readerObject;
            Camera camera = Camera.main;
            Renderer body = readerObject.GetComponentInChildren<Renderer>(true);
            if (_spawnLogs++ < 3)
            {
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Bypass] card reader spawned at {position} (rot {rotation.eulerAngles}, " +
                    $"visual={(visual != null ? visual.name : "primitives")}); " +
                    $"bounds={(body != null ? body.bounds.ToString() : "none")}, " +
                    $"camera={(camera != null ? Vector3.Distance(camera.transform.position, position).ToString("0.0") : "?")}m, " +
                    $"parent={(readerObject.transform.parent != null ? readerObject.transform.parent.name : "none")}, " +
                    $"active={readerObject.activeInHierarchy}.");
            }
            return true;
        }

        /// <summary>
        /// Builds the reader: a clone of the game's own desk badge reader when one is
        /// available (same look and pivot), else a plain grey box with a slot and LED.
        /// </summary>
        private static GameObject BuildReaderProp(Transform parent, Vector3 position, Quaternion rotation, BadgeReader template)
        {
            GameObject root = new GameObject("PuzzleBypassReader");
            root.SetActive(false);
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(position, rotation);
            root.transform.localScale = Vector3.one;

            bool hasVisual = false;
            GameObject visual = CloneVisual(template != null ? template.gameObject : null);
            if (visual != null)
            {
                visual.name = "ReaderVisual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                StripGameplayComponents(visual);
                hasVisual = visual.GetComponentsInChildren<Renderer>(true).Length > 0;
                if (hasVisual)
                {
                    // The copy came from a temporarily deactivated template, so it is
                    // inactive too; a child stays inactive even when its parent activates.
                    visual.SetActive(true);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(visual);
                }
            }

            if (!hasVisual)
            {
                CreatePart(root.transform, "Body", new Vector3(0f, 0.16f, 0f), new Vector3(0.26f, 0.30f, 0.10f),
                    new Color(0.80f, 0.81f, 0.83f));
                CreatePart(root.transform, "Face", new Vector3(0f, 0.20f, -0.052f), new Vector3(0.20f, 0.09f, 0.008f),
                    new Color(0.10f, 0.13f, 0.15f));
                CreatePart(root.transform, "Slot", new Vector3(0f, 0.10f, -0.052f), new Vector3(0.16f, 0.012f, 0.006f),
                    new Color(0.04f, 0.04f, 0.05f));
                CreatePart(root.transform, "Led", new Vector3(0f, 0.045f, -0.052f), new Vector3(0.035f, 0.012f, 0.006f),
                    new Color(0.25f, 1f, 0.40f), true);
            }

            root.SetActive(true);

            Bounds bounds = LocalBounds(root);
            if (bounds.size.sqrMagnitude < 0.0001f)
            {
                bounds = new Bounds(new Vector3(0f, 0.16f, 0f), new Vector3(0.26f, 0.30f, 0.10f));
            }

            // The prefab already has its own display widget; drive that one instead of
            // building a second screen.
            TMP_Text label = visual != null ? visual.GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null)
            {
                label.gameObject.SetActive(true);
                label.text = "";
                label.color = Color.white;
            }

            // Reuse the prefab's own BadgeReader (disabled) so the game's badge-insert
            // tween targets the device's real slot transforms.
            BadgeReader readerProxy = visual != null
                ? visual.GetComponentInChildren<BadgeReader>(true)
                : null;
            if (readerProxy == null)
            {
                readerProxy = root.AddComponent<BadgeReader>();
                readerProxy.enabled = false;
            }

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = new Vector3(
                Mathf.Max(bounds.size.x, 0.18f),
                Mathf.Max(bounds.size.y, 0.18f),
                Mathf.Max(bounds.size.z, 0.10f));

            PuzzleBypassReader reader = root.AddComponent<PuzzleBypassReader>();
            reader.Init(label, readerProxy);
            root.AddComponent<PuzzleBypassReaderProbe>();
            return root;
        }



        /// <summary>
        /// Duplicates an active game object while it is temporarily deactivated. Cloning an
        /// active NetworkIdentity registers a duplicate scene id and Mirror destroys the
        /// copy within a frame, which is what made the earlier badge-reader clones vanish.
        /// </summary>
        private static GameObject CloneVisual(GameObject source)
        {
            if (source == null)
            {
                return null;
            }
            bool wasActive = source.activeSelf;
            try
            {
                if (wasActive)
                {
                    source.SetActive(false);
                }
                return UnityEngine.Object.Instantiate(source);
            }
            catch (Exception ex)
            {
                EggstendedPlayPlugin.Log?.LogWarning("[Bypass] visual clone failed: " + ex.Message);
                return null;
            }
            finally
            {
                if (wasActive && source != null)
                {
                    source.SetActive(true);
                }
            }
        }

        private static void StripGameplayComponents(GameObject root)
        {
            // The prefab's own BadgeReader is kept (disabled): its slideInStart/slideInEnd
            // transforms and display widget are the real device data, so nothing has to be
            // guessed. Everything else that would tick or fight the game is removed.
            List<Component> strip = new List<Component>();
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component is BadgeReader)
                {
                    continue;
                }
                if (component is NetworkIdentity || component is NetworkBehaviour ||
                    component is BadgeReaderInteractable ||
                    component is Interactable || component is Collider ||
                    component is Rigidbody)
                {
                    strip.Add(component);
                }
            }
            foreach (Component component in strip)
            {
                UnityEngine.Object.DestroyImmediate(component);
            }
            foreach (BadgeReader reader in root.GetComponentsInChildren<BadgeReader>(true))
            {
                reader.enabled = false;
            }
        }

        private static Bounds LocalBounds(GameObject root)
        {
            bool has = false;
            Bounds world = default;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                {
                    continue;
                }
                if (!has)
                {
                    world = renderer.bounds;
                    has = true;
                }
                else
                {
                    world.Encapsulate(renderer.bounds);
                }
            }
            if (!has)
            {
                return default;
            }
            Bounds local = new Bounds(
                root.transform.InverseTransformPoint(world.center),
                Vector3.zero);
            local.size = root.transform.InverseTransformVector(world.size);
            return local;
        }

        private static void CreatePart(Transform parent, string name, Vector3 localPosition, Vector3 size, Color color, bool emissive = false)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = size;

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            if (shader == null)
            {
                return;
            }
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (emissive && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
            renderer.material = material;
        }

        private static bool TryDeskSpot(ComputerStation station, out Vector3 position, out Quaternion rotation, out Transform parent)
        {
            position = Vector3.zero;
            rotation = station.transform.rotation;
            parent = null;
            Renderer desk = null;
            Renderer monitor = null;
            Renderer keyboard = null;
            float widest = 0f;
            foreach (Renderer r in station.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                {
                    continue;
                }
                string name = r.name;
                if (desk == null && name.IndexOf("Desk", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    desk = r;
                }
                else if (monitor == null && name.IndexOf("Monitor", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    monitor = r;
                }
                else if (keyboard == null && name.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    keyboard = r;
                }
                float area = r.bounds.size.x * r.bounds.size.z;
                if (desk == null && area > widest)
                {
                    widest = area;
                }
            }
            if (desk == null)
            {
                return false;
            }

            Bounds b = desk.bounds;
            Vector3 front;
            if (monitor != null && keyboard != null)
            {
                // The keyboard sits on the player's side of the monitor.
                front = Vector3.ProjectOnPlane(keyboard.bounds.center - monitor.bounds.center, Vector3.up);
            }
            else
            {
                front = Vector3.ProjectOnPlane(desk.transform.forward, Vector3.up);
            }
            if (front.sqrMagnitude < 0.0001f)
            {
                front = Vector3.forward;
            }
            front.Normalize();

            // Snap to the nearest world axis so the reader sits square to the desk.
            front = Mathf.Abs(front.x) >= Mathf.Abs(front.z)
                ? new Vector3(Mathf.Sign(front.x), 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(front.z));

            // right = front x up; using the desk's own right axis pointed the wrong way.
            Vector3 right = Vector3.Cross(front, Vector3.up).normalized;

            float halfRight = Mathf.Abs(right.x) * b.extents.x
                + Mathf.Abs(right.y) * b.extents.y
                + Mathf.Abs(right.z) * b.extents.z;

            position = b.center
                + right * (halfRight - 0.30f)
                + Vector3.up * (b.extents.y + 0.01f)
                + front * 0.12f;
            rotation = Quaternion.LookRotation(front, Vector3.up);
            parent = desk.transform;
            return true;
        }

        private static bool _sceneLogged;
        private static bool _referenceLogged;

        private static BadgeReader FindDeskReader()
        {
            BadgeReader best = null;
            float bestScore = 3f;
            foreach (BadgeReader candidate in UnityEngine.Object.FindObjectsByType<BadgeReader>(FindObjectsSortMode.None))
            {
                if (candidate == null)
                {
                    continue;
                }
                ComputerStation owner = NearestStation(candidate.transform.position);
                if (owner == null)
                {
                    continue;
                }
                float distance = Vector3.Distance(candidate.transform.position, owner.transform.position);
                if (distance > 3f)
                {
                    continue;
                }
                bool desk = candidate.name.IndexOf("Desk", StringComparison.OrdinalIgnoreCase) >= 0;
                float score = distance + (desk ? 0f : 1f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }

        private static ComputerStation NearestStation(Vector3 point)
        {
            ComputerStation best = null;
            float bestDistance = float.MaxValue;
            foreach (ComputerStation station in UnityEngine.Object.FindObjectsByType<ComputerStation>(FindObjectsSortMode.None))
            {
                if (station == null)
                {
                    continue;
                }
                float distance = Vector3.Distance(station.transform.position, point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = station;
                }
            }
            return best;
        }

        /// <summary>
        /// Copies the monitor-to-reader offset another desk uses. The calming station has no
        /// reader of its own, so this is how the reader lands and faces the way the game
        /// intends rather than at a guessed angle.
        /// </summary>
        private static bool TryReferenceSpot(ComputerStation station, BadgeReader visual, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (visual == null)
            {
                return false;
            }
            ComputerStation owner = NearestStation(visual.transform.position);
            if (owner == null || owner == station)
            {
                return false;
            }
            if (Vector3.Distance(visual.transform.position, owner.transform.position) > 3f)
            {
                return false;
            }

            Vector3 localPosition = owner.transform.InverseTransformPoint(visual.transform.position);
            Quaternion localRotation = Quaternion.Inverse(owner.transform.rotation) * visual.transform.rotation;
            position = station.transform.TransformPoint(localPosition);
            rotation = station.transform.rotation * localRotation;

            if (!_referenceLogged)
            {
                _referenceLogged = true;
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Bypass] reference '{visual.name}' on '{owner.name}': local pos {localPosition}, " +
                    $"local rot {localRotation.eulerAngles}; applied to '{station.name}' at {position}, " +
                    $"rot {rotation.eulerAngles}.");
            }
            return true;
        }

        private static void LogSceneOnce(ComputerStation station)
        {
            if (_sceneLogged)
            {
                return;
            }
            _sceneLogged = true;
            LogScene(station);
        }

        private static void LogScene(ComputerStation station)
        {
            Vector3 origin = station.transform.position;
            foreach (BadgeReader candidate in UnityEngine.Object.FindObjectsByType<BadgeReader>(FindObjectsSortMode.None))
            {
                if (candidate == null)
                {
                    continue;
                }
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Bypass] badgeReader {candidate.name} at {candidate.transform.position} " +
                    $"d={Vector3.Distance(candidate.transform.position, origin):0.00} " +
                    $"scale={candidate.transform.lossyScale}");
            }
            int logged = 0;
            foreach (Renderer r in station.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || logged >= 8)
                {
                    continue;
                }
                Bounds b = r.bounds;
                EggstendedPlayPlugin.Log?.LogInfo(
                    $"[Bypass] station renderer {r.name} y=[{b.min.y:0.00},{b.max.y:0.00}] " +
                    $"center={b.center} size={b.size}");
                logged++;
            }
        }

        private static void CreateBackplate(Transform parent)
        {
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "BypassBackplate";
            plate.transform.SetParent(parent, false);
            plate.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            plate.transform.localRotation = Quaternion.identity;
            plate.transform.localScale = new Vector3(0.22f, 0.28f, 0.07f);
            Collider collider = plate.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
            Renderer renderer = plate.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Color");
                }
                if (shader != null)
                {
                    Material material = new Material(shader);
                    if (material.HasProperty("_BaseColor"))
                    {
                        material.SetColor("_BaseColor", new Color(0.08f, 0.12f, 0.14f));
                    }
                    if (material.HasProperty("_Color"))
                    {
                        material.SetColor("_Color", new Color(0.08f, 0.12f, 0.14f));
                    }
                    renderer.material = material;
                }
            }
        }

        private static ComputerStation StationOf(CreatureWarningDirector director)
        {
            object terminal = AccessTools.Field(typeof(CreatureWarningDirector), "calmingStation")?.GetValue(director);
            if (terminal == null)
            {
                return null;
            }
            return AccessTools.Field(terminal.GetType(), "station")?.GetValue(terminal) as ComputerStation;
        }

        private static void OnServerRequest(NetworkConnectionToClient conn, PuzzleBypassMessage message)
        {
            byte code = 0;
            PlayerController controller = conn?.identity != null ? conn.identity.GetComponent<PlayerController>() : null;
            Player player = controller?.player;
            CreatureWarningDirector director = CreatureWarningDirector.instance;
            if (director == null || !director.WarningActive)
            {
                SendResult(conn, 1);
                return;
            }

            ComputerStation station = StationOf(director);
            if (player == null || station == null ||
                Vector3.Distance(player.WorldPosition, station.transform.position) > 5f)
            {
                SendResult(conn, 3);
                return;
            }

            int cents = PriceCentsForStep(director.SolvesThisCycle);
            FinanceManager finance = FinanceManager.instance;
            if (finance == null || !finance.Debit(controller.steamId, cents, controller.steamName, "Reason_PuzzleBypass"))
            {
                SendResult(conn, 2);
                return;
            }

            if (!director.ServerDebugSolve())
            {
                finance.Credit(controller.steamId, cents, controller.steamName, "Reason_PuzzleBypass");
                code = 1;
            }
            else
            {
                EggstendedPlayPlugin.Log?.LogInfo($"[Bypass] {controller.steamName} paid {cents} cents to bypass containment.");
            }
            SendResult(conn, code);
        }

        private static void SendResult(NetworkConnectionToClient conn, byte code)
        {
            if (conn != null)
            {
                conn.Send(new PuzzleBypassResultMessage { code = code });
            }
        }

        private static void OnClientResult(PuzzleBypassResultMessage message)
        {
            switch (message.code)
            {
                case 0:
                    Tips.ShowNotice("Tip_PuzzleBypass_Ok");
                    _reader?.GetComponent<PuzzleBypassReader>()?.ShowPurchased();
                    break;
                case 2:
                    Tips.ShowNotice("Tip_PuzzleBypass_Funds");
                    break;
                case 3:
                    Tips.ShowNotice("Tip_PuzzleBypass_Far");
                    break;
                default:
                    Tips.ShowNotice("Tip_PuzzleBypass_NoWarning");
                    break;
            }
        }

        private static void WriteEmpty(NetworkWriter writer, PuzzleBypassMessage message)
        {
        }

        private static PuzzleBypassMessage ReadEmpty(NetworkReader reader)
        {
            return default;
        }

        private static void WriteResult(NetworkWriter writer, PuzzleBypassResultMessage message)
        {
            writer.WriteByte(message.code);
        }

        private static PuzzleBypassResultMessage ReadResult(NetworkReader reader)
        {
            return new PuzzleBypassResultMessage { code = reader.ReadByte() };
        }
    }
}
