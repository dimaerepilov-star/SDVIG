#if UNITY_EDITOR || SDVIG_LAB
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Sdvig.Yard
{
    [RequireComponent(typeof(SettlementWalk))]
    public sealed class SettlementLive : MonoBehaviour
    {
        [Serializable] sealed class Layout
        {
            public int width = SettlementLab.Size, depth = SettlementLab.Size, seed = SettlementLab.Seed;
            public int startX, startZ;
            public SettlementLab.Point[] points;
            public Block[] blocks;
            public Route vehicle;
        }
        [Serializable] sealed class Route { public float x, south, north, halfWidth, halfLength; }
        [Serializable] sealed class Block { public float x, z, w, d, h, y; }
        [Serializable] sealed class Header { public string type; }
        [Serializable] sealed class Ping { public string type = "ping"; public int id; }
        [Serializable] sealed class Pong { public int id, online; }
        [Serializable] sealed class State { public Actor me; }
        [Serializable] sealed class Scene { public int id, seed, width, depth; public string theme; }
        [Serializable] sealed class Frame { public int id; public Actor[] players, targets, drops; }
        [Serializable] sealed class Actor
        {
            public int id, hp, cargo, ammo, reserve;
            public float x, y, z, yaw, pitch;
            public string kind;
            public Prompt prompt;
        }
        [Serializable] sealed class Prompt { public int id; public string verb; }
        [Serializable] sealed class Interaction { public string type = "interact", text = "take"; public int id, tile; }
        [Serializable] sealed class ReloadCommand { public string type = "reload"; public int id; }
        [Serializable] sealed class VehicleCommand { public string type = "settlementVehicle"; public int id; }
        [Serializable] sealed class Notice { public string message, tone; }
        [Serializable] sealed class Movement { public string type = "input"; public Axes input = new Axes(); }
        [Serializable] sealed class Axes { public int zone, seq; public float forward, right, yaw, pitch; public bool fire, drive, brake; }
        [Serializable] internal sealed class TruckState
        {
            public int zone, driver, revision;
            public float x, z, yaw, speed, doorX, doorZ;
            public bool blocked;
            public string action;
        }
        [Serializable] sealed class WeaponCue
        {
            public int zone, actor, seq, tick, magazine, reserve;
            public string kind, weapon;
            public float duration;
        }
        sealed class Peer
        {
            public readonly GameObject Root;
            public readonly SettlementCombatView Weapon;
            public Peer(GameObject root, SettlementCombatView weapon)
            {
                Root = root;
                Weapon = weapon;
            }
        }

        [SerializeField] string layoutHash;
        public GameObject peerModel;
        public Transform truck;
        public SettlementCombatView selfWeapon;
        public GameObject resident, item, interior;
        readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        readonly Dictionary<int, Vector2> peerPositions = new Dictionary<int, Vector2>();
        readonly Dictionary<int, (int magazine, int reserve)> weaponState = new Dictionary<int, (int, int)>();
        readonly Queue<WeaponCue> weaponCues = new Queue<WeaponCue>();
        readonly Movement movement = new Movement();
        YardSocket socket;
        Camera eyes;
        string screenshot;
        string combatImages;
        string driveImages;
        TruckState truckState;
        SettlementDriveProof driveProof;
        SettlementMeasure measure;
        Action<int> measurePing;
        Vector2 feet;
        int truckRevision = -1;
        bool wasDriving, turnedLeft, turnedRight;
        public bool Driving => truckState != null && self != 0 && truckState.driver == self;
        int self, zone;
        bool hello, spawned, captured;
        bool shotPending, combatProof;
        bool observedPeerMove;
        int lastWeaponSeq, proofPhase;
        float proofStartX;
        bool interiorLoaded;
        Prompt prompt;
        string reportedState;
        float sendAfter;

        public string Configure(SettlementLab.Point[] points, Bounds[] bounds)
        {
            var start = points.Single(p => p.kind == "start");
            var north = points.Single(p => p.id == "north");
            string layout = JsonUtility.ToJson(new Layout {
                startX = start.x, startZ = start.z, points = points,
                vehicle = new Route { x = start.x, south = start.z, north = north.z,
                    halfWidth = SettlementDriveRoute.HalfWidth, halfLength = SettlementDriveRoute.HalfLength },
                blocks = bounds.Select(b => new Block {
                    x = b.center.x, z = -b.center.z, w = b.size.x, d = b.size.z, h = b.size.y, y = b.min.y
                }).ToArray()
            }, true);
            using var sha = SHA256.Create();
            layoutHash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(layout))).Replace("-", "");
            return layout;
        }

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            string Value(string key)
            {
                int i = Array.IndexOf(args, key);
                return i >= 0 && i < args.Length - 1 ? args[i + 1] : null;
            }
            string host = Value("-settlementServer"), profile = Value("-settlementProfile");
            if (string.IsNullOrEmpty(host) || !host.StartsWith("127.0.0.1:", StringComparison.Ordinal) ||
                !ushort.TryParse(host.Substring(10), out ushort port) || port == 0 || string.IsNullOrEmpty(profile))
            {
                Fail("Specify a loopback -settlementServer and dedicated -settlementProfile.");
                return;
            }
            screenshot = Value("-settlementScreenshot");
            combatImages = Value("-settlementCombatImages");
            driveImages = Value("-settlementDriveImages");
            bool drive = Array.IndexOf(args, "-settlementDriveProof") >= 0;
            bool observeDrive = Array.IndexOf(args, "-settlementDriveObserver") >= 0;
            if (drive || observeDrive) driveProof = new SettlementDriveProof(drive);
            combatProof = Array.IndexOf(args, "-settlementCombatProof") >= 0;
            eyes = GetComponent<SettlementWalk>().eyes;
            string measureDir = Value("-settlementMeasure");
            if (!string.IsNullOrEmpty(measureDir))
            {
                if (!long.TryParse(Value("-settlementMeasureEpoch"), out long epoch) || epoch <= 0 ||
                    combatProof || driveProof != null)
                {
                    Fail("Measurement requires an epoch and a dedicated gameplay scenario.");
                    return;
                }
                measure = gameObject.AddComponent<SettlementMeasure>();
                measure.Configure(measureDir, epoch, eyes);
                measurePing = SendMeasurePing;
            }
            Application.runInBackground = true;
            socket = new YardSocket(host, "", profile, 1);
        }

        void Update()
        {
            if (socket == null) return;
            while (socket.Read(out var text))
            {
                switch (JsonUtility.FromJson<Header>(text).type)
                {
                    case "hello":
                        var welcome = JsonUtility.FromJson<YardSocket.Welcome>(text);
                        if (socket.Seed != SettlementLab.Seed || !socket.Accept(welcome)) { Fail("Unexpected server."); return; }
                        hello = true;
                        break;
                    case "state":
                        self = JsonUtility.FromJson<State>(text).me.id;
                        break;
                    case "scene":
                        var scene = JsonUtility.FromJson<Scene>(text);
                        if (!hello || scene.seed != SettlementLab.Seed || scene.width != SettlementLab.Size ||
                            scene.depth != SettlementLab.Size || scene.theme != layoutHash)
                        { Fail("Scene does not match the client build."); return; }
                        zone = movement.input.zone = scene.id;
                        Debug.Log($"Settlement live world={socket.World} self={self} zone={zone} size={scene.width}x{scene.depth} layout={layoutHash}");
                        break;
                    case "frame":
                        var frame = JsonUtility.FromJson<Frame>(text);
                        if (zone != 0 && frame.id == zone) Render(frame);
                        break;
                    case "settlementVehicle":
                        var vehicle = JsonUtility.FromJson<TruckState>(text);
                        if (vehicle.zone == zone) truckState = vehicle;
                        break;
                    case "notice":
                        var notice = JsonUtility.FromJson<Notice>(text);
                        Debug.Log($"Settlement notice self={self} tone={notice.tone} {notice.message}");
                        break;
                    case "pong":
                        if (measure)
                        {
                            var pong = JsonUtility.FromJson<Pong>(text);
                            measure.Pong(pong.id, pong.online);
                        }
                        break;
                    case "settlementWeapon":
                        var cue = JsonUtility.FromJson<WeaponCue>(text);
                        if (zone != 0 && cue.zone == zone && cue.seq > lastWeaponSeq)
                        {
                            lastWeaponSeq = cue.seq;
                            weaponCues.Enqueue(cue);
                        }
                        break;
                    case "refused": Fail("Server refused the connection."); return;
                }
            }
            while (weaponCues.Count > 0) Present(weaponCues.Dequeue());
            if (measure && spawned) measure.Tick(self, peers.Count, feet, measurePing);
            if (socket.Closed) Fail("Connection ended. " + socket.Error);
        }

        void Render(Frame frame)
        {
            var actors = frame.players;
            var me = actors.FirstOrDefault(a => a.id == self);
            if (me == null) return;
            transform.position = Position(me);
            feet = new Vector2(me.x, me.z);
            prompt = me.prompt;
            ReportWeaponState(me);
            if (!spawned)
            {
                transform.rotation = Rotation(me);
                spawned = true;
            }
            foreach (int id in peers.Keys.Where(id => actors.All(a => a.id != id)).ToArray())
            {
                Destroy(peers[id].Root);
                peers.Remove(id);
                peerPositions.Remove(id);
                weaponState.Remove(id);
                if (!string.IsNullOrEmpty(combatImages) && Directory.Exists(combatImages))
                    StartCoroutine(CaptureDeparture(id));
            }
            foreach (var actor in actors)
            {
                if (actor.id == self) continue;
                if (!peers.TryGetValue(actor.id, out var peer))
                {
                    var model = Instantiate(peerModel);
                    model.name = $"Settlement player {actor.id}";
                    var weapons = model.GetComponentsInChildren<SettlementCombatView>(true);
                    if (weapons.Length != 1 || weapons[0].firstPerson || weapons[0].rig != model.transform)
                    {
                        Destroy(model);
                        Fail("Peer requires one weapon controller bound to its own root.");
                        return;
                    }
                    peer = new Peer(model, weapons[0]);
                    peers.Add(actor.id, peer);
                    model.transform.SetPositionAndRotation(Position(actor), Rotation(actor));
                    model.SetActive(true);
                    Debug.Log($"Settlement frame self={self} peer={actor.id} selfPos={Position(me):F2} peerPos={Position(actor):F2}");
                }
                var location = new Vector2(actor.x, actor.z);
                if (!observedPeerMove && peerPositions.TryGetValue(actor.id, out var previous) &&
                    (previous - location).sqrMagnitude > .0025f)
                {
                    observedPeerMove = true;
                    Debug.Log(FormattableString.Invariant($"Settlement peer moved self={self} peer={actor.id} x={actor.x:F3} z={actor.z:F3}"));
                }
                peerPositions[actor.id] = location;
                peer.Root.transform.SetPositionAndRotation(Position(actor), Rotation(actor));
                peer.Root.SetActive(truckState == null || truckState.driver != actor.id);
                peer.Weapon.Pitch = -actor.pitch * Mathf.Rad2Deg;
                ReportWeaponState(actor);
            }
            RenderInterior(frame, me);
            RenderTruck(me);
        }

        void RenderTruck(Actor me)
        {
            if (!truck || truckState == null) return;
            var state = truckState;
            truck.SetPositionAndRotation(new Vector3(state.x, 0, -state.z), Quaternion.Euler(0, state.yaw * Mathf.Rad2Deg, 0));
            if (Driving)
            {
                // Chase view leaves the cab and the obstacle visible while steering.
                transform.SetPositionAndRotation(truck.TransformPoint(new Vector3(0, 1.65f, -5.8f)), truck.rotation);
            }
            if (Driving != wasDriving)
            {
                GetComponent<CharacterController>().enabled = !Driving;
                selfWeapon.gameObject.SetActive(!Driving);
                selfWeapon.rig.gameObject.SetActive(!Driving);
                if (!Driving) transform.rotation = Rotation(me);
                GetComponent<SettlementWalk>().LevelView();
                shotPending = false;
                wasDriving = Driving;
            }
            if (truckRevision != state.revision)
            {
                truckRevision = state.revision;
                Debug.Log(FormattableString.Invariant($"Settlement truck self={self} action={state.action} revision={state.revision} driver={state.driver} x={state.x:F4} z={state.z:F4} yaw={state.yaw:F4} speed={state.speed:F4} feetX={me.x:F4} feetZ={me.z:F4}"));
                CaptureTruck($"{state.revision:D2}-{state.action}");
            }
            if (state.driver != 0 && state.yaw < -.06f && !turnedLeft)
            {
                turnedLeft = true;
                CaptureTruck("turn-left");
            }
            if (state.driver != 0 && state.yaw > .06f && !turnedRight)
            {
                turnedRight = true;
                CaptureTruck("turn-right");
            }
        }

        void CaptureTruck(string label)
        {
            if (!string.IsNullOrEmpty(driveImages) && Directory.Exists(driveImages))
                StartCoroutine(CaptureTruckFrame(label));
        }

        IEnumerator CaptureTruckFrame(string label)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(driveImages, label + ".png"));
        }

        void ReportWeaponState(Actor actor)
        {
            var ammo = (actor.ammo, actor.reserve);
            if (weaponState.TryGetValue(actor.id, out var previous) && previous == ammo) return;
            weaponState[actor.id] = ammo;
            Debug.Log($"Settlement frame ammo self={self} actor={actor.id} magazine={actor.ammo} reserve={actor.reserve}");
        }

        void RenderInterior(Frame frame, Actor me)
        {
            // Keep the shell and its collision present. Only local presentation is culled.
            var offset = transform.position - interior.transform.position;
            float radius = interiorLoaded ? 46 : 42;
            interiorLoaded = offset.x * offset.x + offset.z * offset.z <= radius * radius;
            var npc = frame.targets?.FirstOrDefault(actor => actor.kind == "resident");
            var drop = frame.drops?.FirstOrDefault(actor => actor.kind == "material");
            if (npc != null) resident.transform.position = Position(npc);
            if (drop != null) item.transform.position = Position(drop) + Vector3.up * .32f;
            resident.SetActive(npc != null && npc.hp > 0);
            item.SetActive(drop != null);
            interior.SetActive(interiorLoaded);
            string state = $"loaded={interiorLoaded} item={drop?.id ?? 0} resident={npc?.id ?? 0} hp={npc?.hp ?? 0} cargo={me.cargo}";
            if (state != reportedState)
            {
                Debug.Log($"Settlement interior self={self} x={me.x:F2} z={me.z:F2} {state}");
                reportedState = state;
            }
        }

        void LateUpdate()
        {
            if (captured || string.IsNullOrEmpty(screenshot) || !spawned) return;
            foreach (var peer in peers)
            {
                var view = eyes.WorldToViewportPoint(peer.Value.Root.transform.position + Vector3.up);
                if (view.z <= 0 || view.x < .1f || view.x > .9f || view.y < .1f || view.y > .9f) continue;
                ScreenCapture.CaptureScreenshot(screenshot);
                ReportProjection("start", peer.Key, peer.Value);
                Debug.Log($"Settlement screenshot self={self} peer={peer.Key}");
                captured = true;
                break;
            }
        }

        static Vector3 Position(Actor actor) => new Vector3(actor.x, actor.y, -actor.z);
        static Quaternion Rotation(Actor actor) => Quaternion.Euler(0, actor.yaw * Mathf.Rad2Deg, 0);

        public void Send(Vector3 direction, float yaw, float pitch, bool shot, bool brake)
        {
            if (measure && spawned)
            {
                measure.Walk(feet, ref direction, ref yaw);
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                shot = false;
            }
            if (driveProof != null && spawned && truckState != null)
            {
                bool observerReady = peerPositions.Values.Any(p => Vector2.Distance(p, new Vector2(118, 219)) < .55f);
                driveProof.Update(this, truckState, feet, observerReady, ref direction, ref yaw, ref brake);
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                shot = false;
            }
            if (combatProof && spawned && peers.Count > 0)
            {
                if (proofPhase == 0)
                {
                    proofStartX = transform.position.x;
                    proofPhase = 1;
                }
                if (proofPhase == 1 && Mathf.Abs(transform.position.x - proofStartX) > 1.8f)
                {
                    Debug.Log(FormattableString.Invariant($"Settlement proof moved self={self} fromX={proofStartX:F3} x={transform.position.x:F3}"));
                    proofPhase = 2;
                    shot = true;
                }
                direction = proofPhase == 1 ? Vector3.left : Vector3.zero;
                yaw = 0;
                pitch = 0;
                transform.rotation = Quaternion.identity;
            }
            if (!spawned || socket == null) return;
            shotPending |= shot;
            if (Time.unscaledTime < sendAfter) return;
            sendAfter = Time.unscaledTime + 1f / 30;
            var input = movement.input;
            input.seq++;
            input.forward = direction.z;
            input.right = direction.x;
            input.yaw = yaw * Mathf.Deg2Rad;
            input.pitch = pitch * -Mathf.Deg2Rad;
            input.fire = shotPending;
            input.drive = Driving;
            input.brake = Driving && brake;
            shotPending = false;
            socket.Send(JsonUtility.ToJson(movement));
        }

        void SendMeasurePing(int id) => socket.Send(JsonUtility.ToJson(new Ping { id = id }));

        public void Reload()
        {
            if (!spawned || socket == null) return;
            socket.Send(JsonUtility.ToJson(new ReloadCommand { id = zone }));
        }

        void Present(WeaponCue cue)
        {
            var view = cue.actor == self ? selfWeapon : peers.TryGetValue(cue.actor, out var peer) ? peer.Weapon : null;
            if (!view) return;
            string clip = view.Present(cue.kind, cue.duration);
            Debug.Log(FormattableString.Invariant($"Settlement weapon self={self} actor={cue.actor} seq={cue.seq} tick={cue.tick} kind={cue.kind} magazine={cue.magazine} reserve={cue.reserve} clip={clip}"));
            if (!string.IsNullOrEmpty(combatImages) && Directory.Exists(combatImages))
                StartCoroutine(CaptureCombat(view, cue));
            if (!combatProof || cue.actor != self) return;
            if (proofPhase == 2 && cue.kind == "shot")
            {
                proofPhase = 3;
                Reload();
            }
            else if (proofPhase == 3 && cue.kind == "reloadEnd")
            {
                proofPhase = 4;
                Debug.Log($"Settlement proof combat complete self={self}");
            }
        }

        IEnumerator CaptureCombat(SettlementCombatView view, WeaponCue cue)
        {
            if (cue.kind == "reloadStart") yield return new WaitForSecondsRealtime(cue.duration * .42f);
            yield return new WaitForEndOfFrame();
            if (!view) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(combatImages, $"{cue.seq:D3}-{cue.kind}.png"));
            Debug.Log(FormattableString.Invariant($"Settlement combat image self={self} actor={cue.actor} kind={cue.kind} phase={view.ReloadPhase:F3} kick={view.Kick:F3}"));
            if (peers.TryGetValue(cue.actor, out var peer)) ReportProjection(cue.kind, cue.actor, peer);
        }

        void ReportProjection(string phase, int id, Peer peer)
        {
            if (string.IsNullOrEmpty(combatImages) || !peerPositions.TryGetValue(id, out var frame)) return;
            var root = peer.Root.transform.position;
            var server = new Vector3(frame.x, root.y, -frame.y);
            var screen = eyes.WorldToScreenPoint(root + Vector3.up);
            var expected = eyes.WorldToScreenPoint(server + Vector3.up);
            Debug.Log(FormattableString.Invariant($"Settlement projection phase={phase} peer={id} serverX={frame.x:F4} serverZ={frame.y:F4} rootX={root.x:F4} rootZ={-root.z:F4} pixelX={screen.x:F2} pixelY={Screen.height-screen.y:F2} expectedX={expected.x:F2} expectedY={Screen.height-expected.y:F2}"));
        }

        IEnumerator CaptureDeparture(int id)
        {
            yield return new WaitForEndOfFrame();
            bool intact = selfWeapon && selfWeapon.rig && selfWeapon.rig.gameObject.activeInHierarchy &&
                selfWeapon.rig.IsChildOf(eyes.transform);
            Debug.Log($"Settlement peer departure self={self} peer={id} localArmsIntact={intact}");
            ScreenCapture.CaptureScreenshot(Path.Combine(combatImages, "peer-departure.png"));
        }

        public void Interact()
        {
            if (!spawned || socket == null) return;
            if (truckState != null && (Driving || prompt?.verb != "take"))
            {
                socket.Send(JsonUtility.ToJson(new VehicleCommand { id = zone }));
                return;
            }
            if (prompt?.verb != "take") return;
            Debug.Log($"Settlement interact self={self} item={prompt.id}");
            socket.Send(JsonUtility.ToJson(new Interaction { id = zone, tile = prompt.id }));
        }

        void Fail(string reason)
        {
            Debug.LogError("Settlement live: " + reason);
            socket?.Dispose();
            socket = null;
            foreach (var peer in peers.Values) Destroy(peer.Root);
            peers.Clear();
        }

        void OnDestroy() => socket?.Dispose();
    }
}
#endif
