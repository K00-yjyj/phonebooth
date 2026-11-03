using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class SwitchboardInteractionProbe : MonoBehaviour, IInteractable
{
    public int Count;
    public InteractionInstruction Instruction => new("interactionWireReturn");
    public bool CanInteract(FirstPersonPlayerController player) => true;
    public void Interact(FirstPersonPlayerController player) { Count++; }
}

public static class SwitchboardControlsChecks
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly List<string> Passed = new();
    static object Field(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static FirstPersonPlayerController Player => NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
    static Camera View => Player.GetComponentInChildren<Camera>(true);
    static SwitchboardPanel Panel => Mission.All.OfType<SwitchboardMission>().First().GetComponent<SwitchboardPanel>();
    static SwitchboardControl[] Controls => (SwitchboardControl[])Field(Panel, "_controls");
    static int Connected => ((NetworkVariable<int>)Field(Panel,"_connected")).Value;
    static void Assert(bool value, string name) { if (!value) throw new Exception("FAILED: " + name); Passed.Add(name); }
    static void AssertSocketArtwork(GameObject prefab, SwitchboardControl[] controls)
    {
        var art=prefab.transform.Find("Artwork");
        var vertices=art.Find("Baked Feedback socket steel").GetComponent<MeshFilter>().sharedMesh.vertices;
        for(int port=0;port<6;port++)
        {
            Vector3 center=controls[4+port].transform.localPosition;
            var ring=vertices.Where(v=>Mathf.Abs(v.y-center.y)<.06f && Mathf.Abs(v.x-center.x)<.06f).ToArray();
            Assert(ring.Length>0,prefab.name+" visible socket exists at target "+(port+1));
            var bounds=new Bounds(ring[0],Vector3.zero);
            foreach(var point in ring)bounds.Encapsulate(point);
            Assert(Vector3.Distance(bounds.center,center)<.0001f,prefab.name+" baked socket and interaction center agree "+(port+1));
            var label=art.Find("Feedback "+(port+1)).GetComponent<TMP_Text>();
            Assert(Vector3.Distance(label.transform.localPosition,center+Vector3.left*.12f)<.0001f && label.alignment==TextAlignmentOptions.MidlineGeoAligned,prefab.name+" number is centered beside socket "+(port+1));
        }
    }
    static void Moving(bool value) => Set(Player, "<IsMoving>k__BackingField", value);
    static void Aim(Vector3 target)
    {
        var direction = target - View.transform.position;
        Player.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.z));
        Player.FlashlightAimTransform.rotation = Quaternion.LookRotation(direction);
        View.transform.rotation = Quaternion.LookRotation(direction);
        Physics.SyncTransforms();
    }
    static void Away() => Aim(View.transform.position - Panel.transform.forward * 5f);
    static async Task Grab(int wire)
    {
        await Task.Delay(200);
        Aim(Controls[wire].GetComponent<Collider>().bounds.center);
        Assert(ReferenceEquals(Player.FindInteractable(), Controls[wire]), "wire target " + wire);
        Assert(Player.TryInteract() && Panel.HeldWire == wire, "grab through common E route " + wire);
        await Task.Delay(130);
    }
    public static object Prepare()
    {
        foreach (var monster in Object.FindObjectsByType<FactoryEscape.Monster.MonsterBrain>(FindObjectsSortMode.None)) monster.gameObject.SetActive(false);
        foreach (var elevator in Object.FindObjectsByType<FactoryEscape.Networking.ElevatorSync>(FindObjectsSortMode.None)) { elevator.StopAllCoroutines(); elevator.enabled = false; }
        FirstPersonPlayerController.InputBlocked = false;
        Player.enabled = false;
        var cc = Player.GetComponent<CharacterController>();
        cc.enabled = false;
        Player.transform.position = Panel.transform.TransformPoint(new Vector3(0,.04f,-1.60f));
        cc.enabled = true;
        Moving(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Aim(Panel.transform.TransformPoint(new Vector3(0,1.4f,-.42f)));
        var lamp = new GameObject("Temporary switchboard inspection lamp").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.range = 6;
        lamp.intensity = .5f;
        lamp.transform.position = Panel.transform.TransformPoint(new Vector3(0,1.8f,-1.5f));
        return new { panel=Panel.name, player=Player.transform.position.ToString(), view=View.transform.position.ToString(), frame=Time.frameCount };
    }

    public static async Task<object> Start()
    {
        for (int i=0;i<100 && (NetworkManager.Singleton==null || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="opening");i++) await Task.Delay(100);
        var net=NetworkManager.Singleton;
        net.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>().SetConnectionData("127.0.0.1",7789,"127.0.0.1");
        if (!net.StartHost()) throw new Exception("local test host did not start");
        UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,UnityEngine.SceneManagement.LoadSceneMode> loaded=null;
        loaded=(scene,mode)=>
        {
            if(scene.name!="Gameplay")return;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded-=loaded;
            var director=Object.FindFirstObjectByType<MissionDirector>();
            var copy=Object.Instantiate(AssetDatabase.LoadAssetAtPath<MissionSettings>("Assets/_Project/Data/Missions/MissionSettings.asset"));
            var entry=copy.Missions.First(e=>e.Prefab.name.Contains("Switchboard"));
            Set(copy,"_missions",new[]{new MissionSettings.Entry{ Prefab=entry.Prefab, Weight=1, MaxPerGame=1, MinPlayers=1 }});
            Set(director,"_settings",copy);
        };
        UnityEngine.SceneManagement.SceneManager.sceneLoaded+=loaded;
        await Task.Delay(500);
        net.SceneManager.LoadScene("Gameplay",UnityEngine.SceneManagement.LoadSceneMode.Single);
        for (int i=0;i<200 && (net.LocalClient?.PlayerObject==null || !Mission.All.OfType<SwitchboardMission>().Any());i++) await Task.Delay(100);
        await Task.Delay(1000);
        return Prepare();
    }
    public static async Task<object> Run()
    {
        Passed.Clear();
        var saved = GameSettings.Current.Copy();
        try
        {
            foreach (string name in new[]{"SwitchboardMission","SwitchboardRemote","TutorialSwitchboardMission"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Missions/Switchboard/"+name+".prefab");
                var controls=(SwitchboardControl[])Field(prefab.GetComponent<SwitchboardPanel>(),"_controls");
                Assert(controls.Take(4).All(c=>c.GetComponent<Collider>().isTrigger),name+" moving plugs do not block movement");
                Assert(Enumerable.Range(4,5).All(i=>Mathf.Abs(controls[i].transform.localPosition.y-controls[i+1].transform.localPosition.y-.225f)<.0001f),name+" socket spacing 0.225m");
                Assert(controls.All(c=>c.GetComponent<InteractionHint>().RequiresAim),name+" shared aim selection retained");
                AssertSocketArtwork(prefab,controls);
            }
            await Grab(0);
            Away();
            await Task.Delay(150);
            Assert(Panel.HeldWire==0,"looking away keeps the cable");
            var aim=Object.FindFirstObjectByType<SwitchboardAimGraphic>();
            Assert(aim!=null && !aim.raycastTarget,"reticle is visible while holding and does not intercept input");
            Assert(aim.GetComponent<CanvasRenderer>()!=null && aim.canvasRenderer.GetMesh().vertexCount>=8,"reticle actually generates rendered geometry");
            Assert(Player.HasInteractionTarget(),"held cable reserves E outside a world target");
            Player.TryInteract();
            Assert(Panel.HeldWire<0 && Panel.Holder==ulong.MaxValue,"E releases while looking away");
            await Grab(0);
            Aim(Controls[4].GetComponent<Collider>().bounds.center);
            await Task.Delay(150);
            Assert(Panel.FindConnectionTarget(Player)==Controls[4],"connection uses the shared selected socket");
            Assert((Collider)Field(aim,"_target")==Controls[4].GetComponent<Collider>(),"highlight matches the actual E target");
            Assert(aim.canvasRenderer.GetMesh().vertexCount>=40,"selected socket highlight generates rendered geometry");
            Player.TryInteract();
            Assert((Connected&7)==1 && Panel.HeldWire<0,"E connects the selected socket and releases");
            int progress=Connected;
            await Grab(1);
            Vector3 before=Player.transform.position;
            Moving(true);
            await Task.Delay(170);
            Assert(Panel.HeldWire<0 && Panel.Holder==ulong.MaxValue,"movement intent releases even without displacement");
            Assert(Player.transform.position==before,"blocked-movement case did not require actual movement");
            Assert(Connected==progress,"moving preserves previously connected wires");
            Moving(false);
            await Grab(1);
            Aim(Controls[4].GetComponent<Collider>().bounds.center);
            Assert(Panel.FindConnectionTarget(Player)==null,"occupied socket is not a connection target");
            Player.TryInteract();
            Assert(Panel.HeldWire<0 && Connected==progress,"E at an occupied socket releases without overwriting progress");
            await Grab(1);
            var probeObject = new GameObject("Temporary E routing probe");
            try
            {
                probeObject.transform.position = View.transform.position - Panel.transform.forward;
                probeObject.AddComponent<BoxCollider>().size=Vector3.one*.2f;
                var probe=probeObject.AddComponent<SwitchboardInteractionProbe>();
                Aim(probeObject.transform.position);
                Assert(ReferenceEquals(Player.FindInteractable(),probe),"other world object is targetable");
                Player.TryInteract();
                Assert(Panel.HeldWire<0 && probe.Count==0,"one E releases the cable without triggering another object");
                Player.TryInteract();
                Assert(probe.Count==1,"normal E interaction resumes after release");
            }
            finally { Object.DestroyImmediate(probeObject); }
            await Grab(1);
            Away();
            var remapped=saved.Copy();
            remapped.Keys[(int)GameControlAction.Interact]=KeyCode.F;
            GameSettings.Preview(remapped);
            await Task.Delay(170);
            var hud=Object.FindFirstObjectByType<HudController>();
            var prompt=(TMP_Text)Field(hud,"_interactionPrompt");
            Assert(GameSettings.GetKey(GameControlAction.Interact)==KeyCode.F && prompt.text.Contains("[F]"),"remapped key and release hint agree");
            var en=UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales.Locales.First(l=>l.Identifier.Code.StartsWith("en"));
            var ko=UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales.Locales.First(l=>l.Identifier.Code.StartsWith("ko"));
            foreach (var locale in new[]{en,ko})
            {
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale=locale;
                await Task.Delay(180);
                Assert(prompt.text.Contains("[F]") && !prompt.text.Contains("interactionWireReturn"),"localized release hint "+locale.Identifier.Code);
            }
            GameSettings.Preview(saved);
            FirstPersonPlayerController.InputBlocked=true;
            await Task.Delay(160);
            Assert(Panel.HeldWire<0,"input blocking still releases the cable");
            Assert(Object.FindFirstObjectByType<SwitchboardAimGraphic>()==null,"reticle hides when input is blocked");
            FirstPersonPlayerController.InputBlocked=false;
            await Task.Delay(150);
            ((NetworkVariable<int>)Field(Panel,"_connected")).Value=0;
            var answers=(int[])Field(Panel.SourceMission,"_answers");
            int completed=MissionDirector.Instance.Completed;
            for(int wire=0;wire<4;wire++)
            {
                await Grab(wire);
                Aim(Controls[4+answers[wire]-1].GetComponent<Collider>().bounds.center);
                Player.TryInteract();
            }
            Assert(Panel.Repaired && Panel.SourceMission.IsCompleted,"all correct wires still complete the mission");
            Assert(MissionDirector.Instance.Completed==completed+1,"mission completion is counted once");
            return new { count=Passed.Count, passed=Passed.ToArray(), frame=Time.frameCount };
        }
        finally
        {
            Moving(false);
            FirstPersonPlayerController.InputBlocked=false;
            GameSettings.Preview(saved);
        }
    }

    public static async Task<object> Preview()
    {
        ((NetworkVariable<bool>)Field(Panel,"_repaired")).Value=false;
        ((NetworkVariable<int>)Field(Panel,"_connected")).Value=0;
        ((NetworkVariable<double>)Field(Panel,"_lockedUntil")).Value=0;
        ((NetworkVariable<bool>)Field(Panel,"_failedAttempt")).Value=false;
        Moving(false);
        await Grab(0);
        Aim(Controls[5].GetComponent<Collider>().bounds.center);
        await Task.Delay(200);
        return new { held=Panel.HeldWire, selected=Panel.FindConnectionTarget(Player)?.name, frames=Time.frameCount };
    }
}
