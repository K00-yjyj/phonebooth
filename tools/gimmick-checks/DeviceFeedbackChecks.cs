using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FactoryEscape.Audio;
using FactoryEscape.Exploration;
using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Settings;

// Run through Pipeline run_script, outside Assets so this harness never ships in the game.
public static class DeviceFeedbackChecks
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Field(object target, string name)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            var field = type.GetField(name, Private);
            if (field != null) return field.GetValue(target);
        }
        throw new Exception("Missing field " + name);
    }
    static void Check(bool value, string message, List<string> checks)
    {
        if (!value) throw new Exception("FAILED: " + message);
        checks.Add(message);
    }
    static FirstPersonPlayerController Player => NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
    static void Move(Vector3 position, Vector3 target)
    {
        var cc = Player.GetComponent<CharacterController>();
        cc.enabled = false;
        Player.transform.position = position;
        typeof(FirstPersonPlayerController).GetField("_verticalVelocity", Private).SetValue(Player, 0f);
        cc.enabled = true;
        var direction = target - Player.GetComponentInChildren<Camera>(true).transform.position;
        Player.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.z));
        float pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
        typeof(FirstPersonPlayerController).GetField("_pitch", Private).SetValue(Player, pitch);
        Player.FlashlightAimTransform.localRotation = Quaternion.Euler(pitch, 0, 0);
        Physics.SyncTransforms();
    }

    public static object Build()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop the owned play session before rebuilding assets.");
        FactoryEscape.Missions.Editor.CoreMissionArtBuilder.BuildApprovedFeedback();
        return ValidatePrefabs();
    }

    public static object ValidatePrefabs()
    {
        var checks = new List<string>();
        string[] paths = {
            "RepairStation.prefab", "SecurityKeypad.prefab",
            "Switchboard/SwitchboardMission.prefab", "Switchboard/SwitchboardRemote.prefab",
            "SynchronizedRestart/RestartDevice.prefab", "SynchronizedRestart/RestartPressureDevice.prefab"
        };
        foreach (var path in paths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Missions/" + path);
            Check(prefab != null, "prefab exists: " + path, checks);
            foreach (var behaviour in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Check(behaviour != null, "no missing script: " + path, checks);
                var data = new SerializedObject(behaviour);
                var property = data.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceInstanceIDValue != 0)
                        Check(property.objectReferenceValue != null, "valid reference: " + path + "/" + property.propertyPath, checks);
                }
            }
            var glow = prefab.GetComponent<ScanGlow>();
            var networkObject=prefab.GetComponent<NetworkObject>();
            long hash=new SerializedObject(networkObject).FindProperty("GlobalObjectIdHash").longValue;
            string saved=System.IO.File.ReadAllText("Assets/_Project/Prefabs/Missions/"+path);
            Check(saved.Contains("GlobalObjectIdHash: "+hash),"network identity persisted: "+path,checks);
            if (glow != null)
            {
                var meshes = (MeshFilter[])Field(glow, "_glowMeshes");
                Check(meshes.Length > 0 && meshes.All(m => m != null && m.sharedMesh != null && m.GetComponent<TMP_Text>() == null), "scan uses persistent geometry: " + path, checks);
            }
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
                Check(filter.sharedMesh != null && AssetDatabase.Contains(filter.sharedMesh), "saved mesh: " + path + "/" + filter.name, checks);
            if (prefab.GetComponent<SwitchboardPanel>() is { } panel)
            {
                Check(((Transform[])Field(panel,"_wireAnchors")).Length == 4, "four fixed anchors: " + path, checks);
                Check(((AudioClip)Field(panel,"_warningClip")) != null, "three-beep audio assigned: " + path, checks);
            }
        }
        var registrations=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset").PrefabList;
        var hashes=registrations.Where(p=>p.Prefab!=null).Select(p=>new SerializedObject(p.Prefab.GetComponent<NetworkObject>()).FindProperty("GlobalObjectIdHash").longValue).ToArray();
        Check(hashes.All(h=>h!=0) && hashes.Distinct().Count()==hashes.Length,"all registered prefab hashes unique",checks);
        return new { count=checks.Count, prefabs=paths.Length };
    }

    public static async Task<object> PaletteFixture()
    {
        for(int i=0;i<100 && (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Gameplay" || NetworkManager.Singleton.LocalClient.PlayerObject==null || TelephoneBooth.All.Count==0);i++)
            await Task.Delay(150);
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Gameplay" || NetworkManager.Singleton.LocalClient.PlayerObject==null)
            throw new Exception("Boot a local Gameplay host before creating the visual fixture.");
        if (GameObject.Find("Palette repair") != null) return "palette fixture already exists";
        RestartFixture();
        var restart=Mission.All.OfType<SynchronizedRestartMission>().Single(m=>Vector3.Distance(m.transform.position,new Vector3(300,0,300))<.01f);
        restart.StopAllCoroutines();
        foreach(var existing in RestartDevice.All.Where(d=>d.name.StartsWith("Palette restart",StringComparison.Ordinal)).ToArray())
            existing.NetworkObject.Despawn(true);
        var devices=(RestartDevice[])Field(restart,"_devices");
        for(int side=0;side<2;side++)
        {
            string path="Assets/_Project/Prefabs/Missions/SynchronizedRestart/"+(side==0?"RestartDevice":"RestartPressureDevice")+".prefab";
            var device=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<RestartDevice>(path),new Vector3(313+side*3,0,300),Quaternion.identity);
            device.name="Palette restart "+side;
            device.NetworkObject.Spawn(true);
            var phone=TelephoneBooth.All.Single(p=>Vector3.Distance(p.transform.position,new Vector3(300,side*9,300))<.01f);
            typeof(RestartDevice).GetMethod("Bind",Private).Invoke(device,new object[]{restart,phone,side});
            devices[side]=device;
        }
        foreach (var wall in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name.StartsWith("Wall_Part DeviceFeedback",StringComparison.Ordinal)))
        {
            wall.position = new Vector3(310, wall.position.y+1f, 300.23f);
            wall.localScale = new Vector3(40, 5, .2f);
            wall.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/MODULAR_HORROR_ASSET/Textures/Other_TExtures/concrete-grub/concrete-grub.mat");
        }
        foreach (var floor in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name.StartsWith("DeviceFeedback floor",StringComparison.Ordinal)))
        {
            floor.position = new Vector3(310, floor.position.y, 301);
            floor.localScale = new Vector3(40, .2f, 14);
        }
        string[] prefabs={"RepairStation", "SecurityKeypad", "Switchboard/SwitchboardMission"};
        string[] names={"repair", "securitycode", "switchboard"};
        for(int i=0;i<prefabs.Length;i++)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Missions/"+prefabs[i]+".prefab");
            var instance=UnityEngine.Object.Instantiate(prefab,new Vector3(304+i*3,0,300),Quaternion.identity);
            instance.name="Palette "+names[i];
            var mission=instance.GetComponent<Mission>();
            if(mission.ExtraSpotCount>0)
                typeof(Mission).GetMethod("AssignExtraSpots",Private).Invoke(mission,new object[]{new[]{new Pose(new Vector3(310,9,300),Quaternion.identity)}});
            instance.GetComponent<NetworkObject>().Spawn(true);
        }
        Physics.SyncTransforms();
        Player.enabled=false;
        return "runtime visual fixture only; game settings and scene assets unchanged";
    }

    public static async Task<object> Show(string kind, int side = 0)
    {
        foreach(var monster in UnityEngine.Object.FindObjectsByType<FactoryEscape.Monster.MonsterBrain>(FindObjectsSortMode.None)) monster.gameObject.SetActive(false);
        Transform target;
        if(kind == "restart") target=GameObject.Find("Palette restart "+side)?.transform ?? RestartDevice.All.Single(d=>d.Side==side).transform;
        else if(GameObject.Find("Palette "+kind.ToLowerInvariant()) is {} palette) target=palette.transform;
        else if(kind == "switchboard") target=UnityEngine.Object.FindObjectsByType<SwitchboardPanel>(FindObjectsSortMode.None)[side].transform;
        else target=Mission.All.First(m=>m.GetType().Name.Contains(kind,StringComparison.OrdinalIgnoreCase)).transform;
        if(kind=="restart" && RestartDevice.All.Single(d=>d.Side==side).CallConnected)
        {
            var phone=TelephoneBooth.All.Single(p=>RestartDevice.All.Single(d=>d.Side==side).BelongsTo(p));
            Move(phone.transform.TransformPoint(new Vector3(1.55f,.18f,1.95f)),target.position+Vector3.up*1.42f);
            Player.GetComponentInChildren<Camera>(true).fieldOfView=76;
        }
        else Move(target.position - target.forward * 3.2f + Vector3.up * .08f, target.position + Vector3.up * 1.5f);
        if (Flashlights.Instance.GetCharge(Player.OwnerClientId)<.5f)
            typeof(Flashlights).GetMethod("RestoreCharge",Private).Invoke(Flashlights.Instance,new object[]{Player.OwnerClientId,1f});
        if (!Flashlights.Instance.IsOn(Player.OwnerClientId))
            typeof(Flashlights).GetMethod("ToggleRpc", Private).Invoke(Flashlights.Instance,new object[]{default(RpcParams)});
        await Task.Delay(650);
        return new { kind, side, frame=Time.frameCount, position=target.position.ToString() };
    }

    static void ReachControl(Transform root, Collider control)
    {
        Move(root.position-root.forward*1.18f+Vector3.up*.05f,control.bounds.center);
        if(!InteractionTargeting.CanReach(Player,Player.transform.position+Vector3.up*1.5f,control,out _))
            throw new Exception("Control occluded: "+control.name);
    }

    public static async Task<object> RepairFill()
    {
        var checks=new List<string>();
        var mission=Mission.All.OfType<RepairMission>().Single();
        var progress=(NetworkVariable<float>)Field(mission,"_progress");
        var display=mission.GetComponent<RepairProgressDisplay>();
        var cores=(Transform[])Field(display,"_cores");
        progress.Value=.5f;
        await Task.Delay(900);
        Check(cores.All(c=>Mathf.Abs(c.localScale.y-.5f)<.005f),"all three cores half full",checks);
        Check(((TMP_Text)Field(display,"_percent")).text=="50%","50 percent on device",checks);
        progress.Value=1f;
        await Task.Delay(150);
        Check(cores.All(c=>c.localScale.y>.5f && c.localScale.y<1f),"fill moves through intermediate height",checks);
        await Task.Delay(900);
        Check(cores.All(c=>Mathf.Abs(c.localScale.y-1f)<.005f),"all three cores full",checks);
        Check(((TMP_Text)Field(display,"_percent")).text=="100%","100 percent on device",checks);
        progress.Value=0;
        return new {checks, note="Presentation driven by server progress fixture; original two-worker contribution code unchanged."};
    }

    public static async Task<object> Wiring()
    {
        var checks=new List<string>();
        var mission=Mission.All.OfType<SwitchboardMission>().Single();
        var panels=(SwitchboardPanel[])Field(mission,"_panels");
        var answers=(int[,])Field(mission,"_answers");
        int alarms=0;
        Action<NoiseEvent> onNoise=e=> { if(e.Type==NoiseType.Alarm) alarms++; };
        NoiseEvents.Emitted+=onNoise;
        int before=MissionDirector.Instance.Completed;
        for(int side=0;side<2;side++)
        {
            var panel=panels[side];
            var controls=(SwitchboardControl[])Field(panel,"_controls");
            var connected=(NetworkVariable<int>)Field(panel,"_connected");
            var wrong=Enumerable.Range(1,6).First(s=>!Enumerable.Range(0,4).Any(w=>answers[side,w]==s));
            var ports=Enumerable.Range(0,4).Select(w=>w==0?wrong:answers[side,w]).ToArray();
            for(int wire=0;wire<4;wire++)
            {
                ReachControl(panel.transform,controls[wire].GetComponent<Collider>());
                panel.Use(Player,true,wire);
                Check(panel.HeldWire==wire,"grab loose end "+side+"/"+wire,checks);
                panel.Use(Player,false,ports[wire]-1);
                Check(((connected.Value>>(wire*3))&7)==ports[wire],"accept connection without revealing correctness "+side+"/"+wire,checks);
                Check(panel.Locked==(wire==3),"only fourth connection may lock "+side+"/"+wire,checks);
            }
            Check(!panel.Repaired,"four wrong connections do not complete "+side,checks);
            Check(alarms==side+1,"exactly one monster alarm after fourth connection "+side,checks);
            await Task.Delay(180);
            Check(((TMP_Text)Field(panel,"_status")).text.Contains("ERROR") || ((TMP_Text)Field(panel,"_status")).text.Contains("오답"),"red error after all four "+side,checks);
            var speaker=(AudioSource)Field(panel,"_speaker");
            Check(speaker.isPlaying,"three-beep warning playing "+side,checks);
            int saved=connected.Value;
            panel.Use(Player,true,0);
            Check(connected.Value==saved && panel.HeldWire==-1,"lock rejects retry "+side,checks);
            ((NetworkVariable<double>)Field(panel,"_lockedUntil")).Value=0;
            await Task.Delay(400);
            ReachControl(panel.transform,controls[0].GetComponent<Collider>());
            panel.Use(Player,true,0);
            Check((connected.Value&7)==0 && panel.HeldWire==0,"wrong connection can be pulled back out "+side,checks);
            Check(!panel.CanUse(Player,false,answers[side,1]-1),"occupied socket rejected "+side,checks);
            panel.Use(Player,false,answers[side,0]-1);
            Check(panel.Repaired,"corrected four-wire panel completes "+side,checks);
            Check(mission.IsCompleted==(side==1),"both panels required "+side,checks);
        }
        Check(MissionDirector.Instance.Completed==before+1,"one common completion",checks);
        NoiseEvents.Emitted-=onNoise;
        return new {checks,count=checks.Count,frame=Time.frameCount};
    }

    public static object CreateClientEditor()
    {
        var types=AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name.Contains("Multiplayer")).SelectMany(a=>a.GetTypes()).ToArray();
        var api=types.Single(t=>t.Name=="VirtualProjectsApi");
        object[] createArgs={"DeviceFeedback350",null,null,null};
        bool created=(bool)api.GetMethod("Create").Invoke(null,createArgs);
        if(!created) throw new Exception("MPPM create failed: "+createArgs[2]+" / "+createArgs[3]);
        var project=createArgs[1];
        object[] launchArgs={null,0,Array.Empty<string>()};
        bool launched=(bool)project.GetType().GetMethod("Launch").Invoke(project,launchArgs);
        return new {created,launched,pid=launchArgs[1],error=launchArgs[0]?.ToString(),directory=project.GetType().GetProperty("Directory").GetValue(project)?.ToString()};
    }

    public static async Task<object> JoinHost()
    {
        Application.runInBackground=true;
        var network=NetworkManager.Singleton;
        network.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>().SetConnectionData("127.0.0.1",7777);
        if(!network.StartClient()) throw new Exception("Client could not start");
        for(int wait=0;wait<40 && !network.IsConnectedClient;wait++) await Task.Delay(100);
        if(!network.IsConnectedClient) throw new Exception("Client rejected: "+network.DisconnectReason);
        await Task.Delay(400);
        return new {network.IsConnectedClient,network.LocalClientId,frame=Time.frameCount};
    }

    public static async Task<object> EnterRestartPhone(int side)
    {
        var device=RestartDevice.All.Single(d=>d.Side==side);
        var phone=TelephoneBooth.All.Single(p=>device.BelongsTo(p));
        Move(phone.transform.TransformPoint(new Vector3(0,.18f,.15f)),phone.transform.position+Vector3.up*1.5f-phone.transform.forward);
        await Task.Delay(1000);
        phone.Interact(Player);
        for(int wait=0;wait<30 && phone.Holder!=Player.OwnerClientId;wait++) await Task.Delay(100);
        if(phone.Holder!=Player.OwnerClientId) throw new Exception("Receiver not acquired by local player at side "+side);
        return new {side,phone.Holder,phone.State,device.CallConnected,frame=Time.frameCount};
    }

    public static object RestartFixture()
    {
        if(GameObject.Find("DeviceFeedbackFixture")!=null) return "fixture already exists";
        var root=new GameObject("DeviceFeedbackFixture");
        var wallMaterial=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .First(r=>r.name.StartsWith("Wall_Part",StringComparison.Ordinal)).sharedMaterial;
        for(int side=0;side<2;side++)
        {
            float y=side*9f;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name="DeviceFeedback floor "+side;
            floor.transform.SetParent(root.transform);
            floor.transform.position=new Vector3(302,y-.10f,303);
            floor.transform.localScale=new Vector3(10,.20f,9);
            floor.GetComponent<Renderer>().sharedMaterial=wallMaterial;
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name="Wall_Part DeviceFeedback "+side;
            wall.transform.SetParent(root.transform);
            wall.transform.position=new Vector3(302,y+1.5f,299.6f);
            wall.transform.localScale=new Vector3(10,3,.2f);
            wall.GetComponent<Renderer>().sharedMaterial=wallMaterial;
        }
        Physics.SyncTransforms();
        if(!NetworkManager.Singleton.IsServer) return "matching client geometry ready";
        var phonePrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab");
        for(int side=0;side<2;side++)
        {
            var phone=UnityEngine.Object.Instantiate(phonePrefab,new Vector3(300,side*9,300),Quaternion.identity);
            phone.GetComponent<NetworkObject>().Spawn(true);
        }
        var entry=AssetDatabase.LoadAssetAtPath<MissionSettings>("Assets/_Project/Data/Missions/MissionSettings.asset").Missions
            .Single(e=>e.Prefab.GetComponent<SynchronizedRestartMission>()!=null);
        var instance=UnityEngine.Object.Instantiate(entry.Prefab,new Vector3(300,0,300),Quaternion.identity);
        typeof(Mission).GetMethod("AssignExtraSpots",Private).Invoke(instance.GetComponent<Mission>(),new object[]{new[]{new Pose(new Vector3(300,9,300),Quaternion.identity)}});
        instance.Spawn(true);
        return "paired real network prefabs spawned in isolated two-floor fixture";
    }

    public static object DialRestartPartner(int side)
    {
        var own=TelephoneBooth.All.Single(p=>RestartDevice.All.Single(d=>d.Side==side).BelongsTo(p));
        var peer=TelephoneBooth.All.Single(p=>RestartDevice.All.Single(d=>d.Side!=side).BelongsTo(p));
        own.RequestDial(peer);
        return new {own=own.State,peer=peer.State};
    }

    public static async Task<object> PrepareRestart(int side)
    {
        var checks=new List<string>();
        var device=RestartDevice.All.Single(d=>d.Side==side);
        var mission=device.Mission;
        var phone=TelephoneBooth.All.Single(p=>device.BelongsTo(p));
        Check(device.CallConnected,"paired call really connected "+side,checks);
        var focus=(TelephoneDeviceFocus)Field(phone.GetComponentInChildren<TelephoneScreen>(true),"_deviceFocus");
        focus.StartWalking();
        await Task.Delay(250);
        Move(phone.transform.TransformPoint(new Vector3(1.55f,.18f,1.35f)),device.transform.position+Vector3.up*1.4f);
        await Task.Delay(250);
        Check(phone.Holder==Player.OwnerClientId,"receiver retained beside device "+side,checks);
        var controls=(RestartControl[])Field(device,"_controls");
        Check(!device.CanUse(Player,1) && !device.CanUse(Player,2),"order and early restart rejected "+side,checks);
        var motion=device.GetComponent<RestartDeviceMotion>();
        var first=(Transform)Field(motion,"_firstControl");
        var second=(Transform)Field(motion,"_secondControl");
        var firstBefore=first.localRotation;
        var secondBefore=second.localPosition;
        for(int step=0;step<2;step++)
        {
            var collider=controls[step].GetComponent<Collider>();
            var camera=Player.GetComponentInChildren<Camera>(true);
            var direction=collider.bounds.center-camera.transform.position;
            Player.transform.rotation=Quaternion.LookRotation(new Vector3(direction.x,0,direction.z));
            float pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
            typeof(FirstPersonPlayerController).GetField("_pitch",Private).SetValue(Player,pitch);
            Player.FlashlightAimTransform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            Check(InteractionTargeting.CanReach(Player,Player.transform.position+Vector3.up*1.5f,collider,out _),"server reach actual control "+side+"/"+step,checks);
            Check(Player.FindInteractionCollider()==collider,"common targeting matches control "+side+"/"+step,checks);
            Check(device.CanUse(Player,step),"call operator can use "+side+"/"+step,checks);
            device.Use(Player,step);
            await Task.Delay(180);
            Check((mission.Preparations&(1<<(side*2+step)))!=0,"RPC preparation replicated "+side+"/"+step,checks);
            if(step==0) Check(Quaternion.Angle(firstBefore,first.localRotation)>1,"first control actually moving "+side,checks);
            await Task.Delay(1150);
        }
        if(side==0)
        {
            Check(Mathf.Abs(Mathf.DeltaAngle(first.localEulerAngles.z,90))<.1f,"isolator reaches OFF",checks);
            Check(Mathf.Abs(second.localPosition.z-secondBefore.z+.08f)<.001f,"fuse seats by eight centimetres",checks);
        }
        else
        {
            var needle=(Transform)Field(motion,"_needle");
            var coolant=(Transform)Field(motion,"_coolant");
            Check(Mathf.Abs(Mathf.DeltaAngle(needle.localEulerAngles.z,125))<.1f,"pressure needle reaches zero",checks);
            Check(Mathf.Abs(coolant.localScale.y-1)<.001f,"coolant fills sight glass",checks);
        }
        return new {checks,preparations=mission.Preparations,frame=Time.frameCount};
    }

    public static async Task<object> PressRestart(int side)
    {
        var device=RestartDevice.All.Single(d=>d.Side==side);
        var controls=(RestartControl[])Field(device,"_controls");
        var control=controls[2].GetComponent<Collider>();
        var camera=Player.GetComponentInChildren<Camera>(true);
        var direction=control.bounds.center-camera.transform.position;
        Player.transform.rotation=Quaternion.LookRotation(new Vector3(direction.x,0,direction.z));
        float pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
        typeof(FirstPersonPlayerController).GetField("_pitch",Private).SetValue(Player,pitch);
        Player.FlashlightAimTransform.localRotation=Quaternion.Euler(pitch,0,0);
        Physics.SyncTransforms();
        if(!InteractionTargeting.CanReach(Player,Player.transform.position+Vector3.up*1.5f,control,out _)) throw new Exception("Restart button occluded");
        bool available=device.CanUse(Player,2);
        device.Use(Player,2);
        await Task.Delay(150);
        var mission=device.Mission;
        return new {available,mission.Preparations,mission.FirstSide,mission.Deadline,mission.IsCompleted,frame=Time.frameCount};
    }

    public static async Task<object> Keypad()
    {
        var checks=new List<string>();
        var mission=Mission.All.OfType<SecurityCodeMission>().Single();
        var keys=mission.GetComponentsInChildren<KeypadButton>();
        Move(mission.transform.position-mission.transform.forward*1.4f+Vector3.up*.08f,mission.transform.position+Vector3.up*1.4f);
        await Task.Delay(700);
        Check(keys.Length==12,"twelve physical keys",checks);
        foreach(var key in keys)
        {
            var collider=key.GetComponent<Collider>();
            var direction=collider.bounds.center-(Player.transform.position+Vector3.up*1.5f);
            Player.transform.rotation=Quaternion.LookRotation(new Vector3(direction.x,0,direction.z));
            float pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
            typeof(FirstPersonPlayerController).GetField("_pitch",Private).SetValue(Player,pitch);
            Player.FlashlightAimTransform.localRotation=Quaternion.Euler(pitch,0,0);
            Check(Player.FindInteractionCollider()==collider,"common targeting: "+key.name,checks);
        }
        int wrong=mission.Code==1234?4321:1234;
        foreach(char digit in wrong.ToString())
        {
            mission.Use(Player,KeypadButton.Key.Digit,digit-'0');
            await Task.Delay(130);
        }
        Check(mission.EnteredCode==wrong.ToString(),"digit requests replicate",checks);
        mission.Use(Player,KeypadButton.Key.Clear,0);
        await Task.Delay(180);
        Check(mission.EnteredCode.Length==0,"C clears input",checks);
        foreach(char digit in wrong.ToString())
        {
            mission.Use(Player,KeypadButton.Key.Digit,digit-'0');
            await Task.Delay(130);
        }
        mission.Use(Player,KeypadButton.Key.Enter,0);
        await Task.Delay(250);
        Check(mission.IsLocked && !mission.IsCompleted,"wrong four digit code locks",checks);
        Check(!mission.CanUse(Player),"locked keypad rejects use",checks);
        return new {checks,client=NetworkManager.Singleton.LocalClientId,frame=Time.frameCount};
    }

    public static async Task<object> KeypadCorrect()
    {
        var mission=Mission.All.OfType<SecurityCodeMission>().Single();
        foreach(char digit in mission.Code.ToString())
        {
            mission.Use(Player,KeypadButton.Key.Digit,digit-'0');
            await Task.Delay(160);
        }
        mission.Use(Player,KeypadButton.Key.Enter,0);
        await Task.Delay(250);
        if(!mission.IsCompleted) throw new Exception("Correct keypad input did not complete");
        return new {mission.IsCompleted,client=NetworkManager.Singleton.LocalClientId,frame=Time.frameCount};
    }

    public static async Task<object> CheckLocale(string locale)
    {
        LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.Locales.Single(l=>l.Identifier.Code==locale);
        await Task.Delay(700);
        var texts=UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Where(t=>t.GetComponentInParent<RepairProgressDisplay>()!=null || t.GetComponentInParent<RestartDevice>()!=null
                || t.GetComponentInParent<SecurityCodeMission>()!=null || t.GetComponentInParent<SwitchboardPanel>()!=null).ToArray();
        var missing=new List<string>();
        foreach(var text in texts)
        {
            foreach(char c in text.text)
            {
                if(char.IsWhiteSpace(c) || c=='<' || c=='>') continue;
                if(!text.font.HasCharacter(c,true)) missing.Add(text.name+": "+c);
            }
        }
        if(missing.Count!=0) throw new Exception("Missing glyphs: "+string.Join(", ",missing.Distinct()));
        return new {locale,texts=texts.Length,missing=missing.Count};
    }

    public static object CleanUnusedMeshes()
    {
        var candidates=System.IO.File.ReadAllLines("../outputs/device-feedback-implemented/generated-mesh-candidates.txt");
        string[] prefabs={"RepairStation","SecurityKeypad","Switchboard/SwitchboardMission","Switchboard/SwitchboardRemote",
            "SynchronizedRestart/RestartDevice","SynchronizedRestart/RestartPressureDevice"};
        var dependencies=new HashSet<string>(AssetDatabase.GetDependencies(prefabs.Select(p=>"Assets/_Project/Prefabs/Missions/"+p+".prefab").ToArray(),true));
        var deleted=new List<string>();
        foreach(var candidate in candidates)
        {
            if(!candidate.StartsWith("Assets/_Project/Art/Models/CoreMissions/",StringComparison.Ordinal) || !candidate.EndsWith(".asset",StringComparison.Ordinal)) throw new Exception("Unexpected cleanup path "+candidate);
            if(!dependencies.Contains(candidate))
            {
                if(!AssetDatabase.DeleteAsset(candidate)) throw new Exception("Could not delete unused generated mesh "+candidate);
                deleted.Add(candidate);
            }
        }
        return new{deleted=deleted.Count};
    }

    public static async Task<object> WireSide(int side, int[] ports)
    {
        var checks=new List<string>();
        var panel=UnityEngine.Object.FindObjectsByType<SwitchboardPanel>(FindObjectsSortMode.None)
            .Single(p=>((NetworkVariable<int>)Field(p,"_side")).Value==side);
        var controls=(SwitchboardControl[])Field(panel,"_controls");
        var connected=(NetworkVariable<int>)Field(panel,"_connected");
        for(int wire=0;wire<4;wire++)
        {
            ReachControl(panel.transform,controls[wire].GetComponent<Collider>());
            await Task.Delay(550);
            Check(Player.FindInteractionCollider()==controls[wire].GetComponent<Collider>(),"common target is torn end "+wire,checks);
            panel.Use(Player,true,wire);
            for(int wait=0;wait<30 && panel.HeldWire!=wire;wait++) await Task.Delay(50);
            Check(panel.HeldWire==wire,"server grants held wire "+wire,checks);
            panel.Use(Player,false,ports[wire]-1);
            for(int wait=0;wait<30 && ((connected.Value>>(wire*3))&7)!=ports[wire];wait++) await Task.Delay(50);
            Check(((connected.Value>>(wire*3))&7)==ports[wire],"connection replicated "+wire,checks);
            if(wire<3) Check(!panel.Repaired && !panel.Locked,"no partial verdict "+wire,checks);
            await Task.Delay(200);
        }
        Check(panel.Repaired,"four correct connections complete panel",checks);
        return new {checks,client=NetworkManager.Singleton.LocalClientId,side,frame=Time.frameCount};
    }

    public static object RestartSnapshot()
    {
        var mission=Mission.All.OfType<SynchronizedRestartMission>().Single();
        return new {mission.Preparations,mission.FirstSide,mission.Deadline,mission.IsCompleted,
            completed=MissionDirector.Instance.Completed,frame=Time.frameCount,
            devices=RestartDevice.All.Select(d=> {
                var display=(RestartDisplay)Field(d,"_display");
                return new {d.Side,d.CallConnected,state=((TMP_Text)Field(display,"_state")).text,
                    channels=((TMP_Text)Field(display,"_channels")).text,footer=((TMP_Text)Field(display,"_footer")).text};
            }).ToArray()};
    }

    public static async Task<object> RestartTimeout()
    {
        var checks=new List<string>();
        var mission=Mission.All.OfType<SynchronizedRestartMission>().Single();
        double pressedAt=NetworkManager.Singleton.ServerTime.Time;
        await PressRestart(0);
        Check(mission.FirstSide==0,"first press starts server window",checks);
        double deadline=mission.Deadline;
        Check(Math.Abs(deadline-pressedAt-5)<.1,"five seconds from first press",checks);
        await Task.Delay(1000);
        Check(mission.FirstSide==0,"attempt remains active before deadline",checks);
        await Task.Delay(4300);
        Check(mission.FirstSide==-1 && mission.Deadline==0,"attempt expires after real five seconds",checks);
        Check(mission.Preparations==15 && !mission.IsCompleted,"timeout preserves preparation without completion",checks);
        Check(RestartDevice.All.All(d=>d.CallConnected),"timeout retains actual call",checks);
        return new {checks,frame=Time.frameCount};
    }

    public static object RestartGuards()
    {
        var checks=new List<string>();
        var mission=Mission.All.OfType<SynchronizedRestartMission>().Single();
        foreach(var device in RestartDevice.All)
        {
            Check(!device.CallConnected,"call initially disconnected "+device.Side,checks);
            for(int step=0;step<3;step++)
            {
                Check(!device.CanUse(Player,step),"no-call use blocked "+device.Side+"/"+step,checks);
                typeof(RestartDevice).GetMethod("OperateRpc",Private).Invoke(device,new object[]{step,default(RpcParams)});
            }
        }
        Check(mission.Preparations==0 && mission.FirstSide==-1,"server rejects direct no-call RPCs",checks);
        return new {checks};
    }

    public static async Task<object> HangUpRestart(int side)
    {
        var device=RestartDevice.All.Single(d=>d.Side==side);
        var phone=TelephoneBooth.All.Single(p=>device.BelongsTo(p));
        phone.Interact(Player);
        await Task.Delay(500);
        return RestartSnapshot();
    }

    public static async Task<object> ResumeRestart(int side)
    {
        var device=RestartDevice.All.Single(d=>d.Side==side);
        var phone=TelephoneBooth.All.Single(p=>device.BelongsTo(p));
        ((TelephoneDeviceFocus)Field(phone.GetComponentInChildren<TelephoneScreen>(true),"_deviceFocus")).StartWalking();
        await Task.Delay(250);
        Move(phone.transform.TransformPoint(new Vector3(1.55f,.18f,1.35f)),device.transform.position+Vector3.up*1.4f);
        await Task.Delay(700);
        return new {side,device.CallConnected,canRestart=device.CanUse(Player,2)};
    }

    public static async Task<object> CompletedPromptPreview()
    {
        var checks=new List<string>();
        var mission=Mission.All.OfType<SynchronizedRestartMission>().Single();
        var controls=RestartDevice.All.SelectMany(d=>d.GetComponentsInChildren<RestartControl>()).ToArray();
        Check(controls.Length==6,"six live controls",checks);
        Check(controls.All(c=>c.Instruction.UnavailableEntry=="deviceCallRequired"),"unfinished devices request a call",checks);
        ((NetworkVariable<int>)Field(mission,"_preparations")).Value=15;
        ((NetworkVariable<bool>)Field(mission,"_completed")).Value=true;
        await Task.Delay(1500);
        Check(controls.All(c=>c.Instruction.UnavailableEntry==null),"completed devices do not request another call",checks);
        Check(controls.All(c=>!c.CanInteract(Player)),"completed controls stay disabled",checks);
        return new {checks,note="Server-state fixture for completed prompt regression and visual capture only; actual cooperative completion verified separately."};
    }
}
