using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;

public static class RestartArtChecks
{
    static FirstPersonPlayerController Player => NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
    static SynchronizedRestartMission Mission => FactoryEscape.Missions.Mission.All.OfType<SynchronizedRestartMission>().Single();
    static object Field(object target, string name) => target.GetType().GetField(name, BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    static void Check(bool value, string name, List<string> passed)
    {
        if (!value) throw new Exception("FAILED: " + name);
        passed.Add(name);
    }

    public static async Task<object> Enter(int side)
    {
        foreach(var held in TelephoneBooth.All.Where(b=>b.Holder==Player.OwnerClientId).ToArray()) held.Interact(Player);
        var device=RestartDevice.All.Single(d=>d.Side==side);
        var phone=TelephoneBooth.All.Single(b=>device.BelongsTo(b));
        var cc=Player.GetComponent<CharacterController>(); cc.enabled=false;
        Player.transform.position=phone.transform.TransformPoint(new Vector3(0,.28f,.28f));
        Player.transform.rotation=phone.transform.rotation*Quaternion.Euler(0,180,0);
        typeof(FirstPersonPlayerController).GetField("_verticalVelocity",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(Player,0f);
        cc.enabled=true; Physics.SyncTransforms();
        await Task.Delay(650);
        phone.Interact(Player);
        await Task.Delay(250);
        if(phone.Holder!=Player.OwnerClientId) throw new Exception("Receiver not held at stable booth position.");
        var screen=phone.GetComponentInChildren<TelephoneScreen>(true);
        var focus=(TelephoneDeviceFocus)Field(screen,"_deviceFocus");
        focus.StartWalking();
        await Task.Delay(1100);
        await Walk(phone, new Vector3(0,.18f,1.65f));
        await Walk(phone, new Vector3(1.55f,.18f,1.35f));
        if(phone.Holder!=Player.OwnerClientId || FirstPersonPlayerController.InputBlocked || Cursor.lockState!=CursorLockMode.Locked)
            throw new Exception("Walking lost the receiver or input at side "+side+", local "+phone.transform.InverseTransformPoint(Player.transform.position)+", holder="+phone.Holder+", blocked="+FirstPersonPlayerController.InputBlocked+", cursor="+Cursor.lockState);
        return new { side,held=phone.Holder==Player.OwnerClientId,focus=focus.Walking,frame=Time.frameCount };
    }

    public static async Task Walk(TelephoneBooth phone, Vector3 local)
    {
        var cc=Player.GetComponent<CharacterController>();
        var target=phone.transform.TransformPoint(local);
        for(int i=0;i<200;i++)
        {
            var offset=target-Player.transform.position; offset.y=0;
            if(offset.magnitude<.06f) return;
            cc.Move(Vector3.ClampMagnitude(offset,.04f)+Vector3.down*.03f);
            await Task.Delay(16);
        }
        throw new Exception("Blocked path at "+phone.transform.InverseTransformPoint(Player.transform.position)+" toward "+local);
    }

    static void Reach(RestartDevice device, int step, List<string> passed)
    {
        var control=device.GetComponentsInChildren<RestartControl>().Single(c=>(int)Field(c,"_step")==step);
        var collider=control.GetComponent<Collider>();
        var camera=Player.GetComponentInChildren<Camera>(true);
        Vector3 target=collider.bounds.center;
        camera.transform.rotation=Quaternion.LookRotation(target-camera.transform.position);
        Vector3 viewport=camera.WorldToViewportPoint(target);
        Check(viewport.z>0 && viewport.x>.02f && viewport.x<.98f && viewport.y>.02f && viewport.y<.98f,"control visible "+device.Side+"/"+step,passed);
        var delta=target-camera.transform.position;
        bool hit=Physics.Raycast(camera.transform.position,delta.normalized,out var result,delta.magnitude+.2f,~0,QueryTriggerInteraction.Ignore);
        Check(hit && result.collider==collider,"view ray reaches "+device.Side+"/"+step+" (hit "+(hit?result.collider.name:"none")+")",passed);
        Check(InteractionTargeting.CanReach(Player,Player.transform.position+Vector3.up*1.5f,collider,out _),"server reach "+device.Side+"/"+step,passed);
        if(control.CanInteract(Player)) Check(Player.FindInteractionCollider()==collider,"normal targeting "+device.Side+"/"+step,passed);
    }

    public static async Task<object> Prepare()
    {
        var passed=new List<string>();
        Check(RestartDevice.All.Count==2,"two variants spawned",passed);
        Check(RestartDevice.All.Select(d=>d.name).Distinct().Count()==2,"power and pressure models differ",passed);
        for(int side=0;side<2;side++)
        {
            await Enter(side);
            var device=RestartDevice.All.Single(d=>d.Side==side);
            var phone=TelephoneBooth.All.Single(b=>device.BelongsTo(b));
            var local=phone.transform.InverseTransformPoint(device.transform.position);
            var wall=Physics.RaycastAll(device.transform.position+Vector3.up*1.5f,-phone.transform.forward,1f)
                .Where(h=>h.collider.name.StartsWith("Wall_Part")).OrderBy(h=>h.distance).First();
            Check(Mathf.Abs(local.x-1.8f)<.05f && Mathf.Abs(wall.distance-.43f)<.03f,"mounted on adjacent wall "+side,passed);
            int before=Mission.Preparations;
            device.Use(Player,1); device.Use(Player,2);
            Check(Mission.Preparations==before && Mission.FirstSide<0,"order and early restart blocked "+side+" (before="+before+", after="+Mission.Preparations+", first="+Mission.FirstSide+")",passed);
            for(int step=0;step<2;step++)
            {
                Reach(device,step,passed);
                device.Use(Player,step);
                Check((Mission.Preparations & (1<<(side*2+step)))!=0,"physical control accepted "+side+"/"+step,passed);
            }
            Reach(device,2,passed);
            Check(phone.Holder==Player.OwnerClientId,"receiver stays held "+side,passed);
        }
        await Enter(0);
        var first=RestartDevice.All.Single(d=>d.Side==0);
        first.Use(Player,2);
        Check(Mission.FirstSide==0,"first restart starts window",passed);
        first.Use(Player,2);
        Check(!Mission.IsCompleted,"same side cannot finish",passed);
        return new {count=passed.Count,passed,frame=Time.frameCount};
    }

    public static async Task<object> PrepareControlled()
    {
        bool enabled=Player.enabled;
        Player.enabled=false;
        ((NetworkVariable<int>)Field(Mission,"_preparations")).Value=0;
        typeof(SynchronizedRestartMission).GetMethod("ClearAttempt",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Mission,null);
        try { return await Prepare(); }
        finally { Player.enabled=enabled; }
    }

    public static object AfterTimeout()
    {
        var passed=new List<string>();
        Check(Mission.FirstSide==-1 && Mission.Deadline==0,"timeout resets attempt",passed);
        Check(Mission.Preparations==15,"preparations preserved",passed);
        RestartDevice.All.Single(d=>d.Side==0).Use(Player,2);
        Check(Mission.FirstSide==0,"retry from held phone accepted",passed);
        var method=typeof(SynchronizedRestartMission).GetMethod("Operate",BindingFlags.Instance|BindingFlags.NonPublic);
        method.Invoke(Mission,new object[]{1,2,Player.OwnerClientId});
        Check(!Mission.IsCompleted,"same player cannot finish both",passed);
        int count=MissionDirector.Instance.Completed;
        method.Invoke(Mission,new object[]{1,2,123456UL});
        Check(Mission.IsCompleted && MissionDirector.Instance.Completed==count+1,"coordinator completes once",passed);
        method.Invoke(Mission,new object[]{1,2,123456UL});
        Check(MissionDirector.Instance.Completed==count+1,"completion idempotent",passed);
        return new {count=passed.Count,passed,note="Second identity injected at coordinator; separate-client RPC not tested."};
    }

    public static async Task<object> LayoutAndReceiver()
    {
        var passed=new List<string>();
        foreach(var device in RestartDevice.All.OrderBy(d=>d.Side))
        {
            await Enter(device.Side);
            var phone=TelephoneBooth.All.Single(b=>device.BelongsTo(b));
            var door=phone.GetComponentInChildren<TelephoneBoothDoor>();
            Check(door.IsOpen,"door opened by walking action "+device.Side,passed);
            var closed=(Quaternion)Field(door,"_closedRotation");
            var opened=(Quaternion)Field(door,"_openedRotation");
            var leaf=(Collider)Field(door,"_collider");
            try
            {
                for(int i=0;i<=20;i++)
                {
                    door.transform.localRotation=Quaternion.Slerp(closed,opened,i/20f);
                    Physics.SyncTransforms();
                    foreach(var obstacle in device.GetComponentsInChildren<Collider>())
                        if(!obstacle.isTrigger && Physics.ComputePenetration(leaf,leaf.transform.position,leaf.transform.rotation,
                            obstacle,obstacle.transform.position,obstacle.transform.rotation,out _,out float depth) && depth>.002f)
                            throw new Exception("Door intersects "+obstacle.name);
                }
            }
            finally { door.transform.localRotation=opened; Physics.SyncTransforms(); }
            Check(true,"21 door sweep samples clear "+device.Side,passed);
            await Walk(phone,new Vector3(0,.18f,1.65f));
            await Walk(phone,new Vector3(0,.18f,.32f));
            Check((bool)typeof(TelephoneBooth).GetMethod("IsInside",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(phone,new object[]{Player.transform.position}),"walked back inside "+device.Side,passed);
            Check(phone.Holder==Player.OwnerClientId,"receiver held throughout round trip "+device.Side,passed);
            phone.Interact(Player); await Task.Delay(150);
            Check(phone.Holder!=Player.OwnerClientId && !TelephoneDeviceFocus.IsWalking(Player),"hangup resets walking focus "+device.Side,passed);
            await Enter(device.Side);
            await Walk(phone,new Vector3(1.55f,.18f,2.2f)); await Task.Delay(200);
            Check(phone.Holder!=Player.OwnerClientId && !TelephoneDeviceFocus.IsWalking(Player),"leaving service area hangs up "+device.Side,passed);
        }
        var ordinary=TelephoneBooth.All.First(b=>!RestartDevice.All.Any(d=>d.BelongsTo(b)));
        var cc=Player.GetComponent<CharacterController>(); cc.enabled=false;
        Player.transform.position=ordinary.transform.TransformPoint(new Vector3(0,.28f,.28f)); cc.enabled=true;
        await Task.Delay(650); ordinary.Interact(Player); await Task.Delay(200);
        Check(ordinary.Holder==Player.OwnerClientId && FirstPersonPlayerController.InputBlocked,"ordinary phone still focuses screen",passed);
        cc.enabled=false; Player.transform.position=ordinary.transform.TransformPoint(new Vector3(1.55f,.18f,1.35f)); cc.enabled=true;
        await Task.Delay(250);
        Check(ordinary.Holder!=Player.OwnerClientId && !ordinary.CanInteract(Player),"ordinary phone keeps original boundary",passed);
        return new {count=passed.Count,passed,note="Actual CharacterController.Move and existing interaction RPCs; no keyboard injection or second voice client."};
    }
}
