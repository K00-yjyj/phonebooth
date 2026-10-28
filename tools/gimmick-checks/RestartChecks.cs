using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;

public static class RestartChecks
{
    static object Field(object target, string name) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    static FirstPersonPlayerController Player => NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
    static void Move(Vector3 position, Vector3 look)
    {
        var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = position; cc.enabled = true;
        var direction = look - (position + Vector3.up * 1.5f);
        Player.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.z));
        Player.GetComponentInChildren<Camera>(true).transform.rotation = Quaternion.LookRotation(direction);
        Physics.SyncTransforms();
    }
    static void Assert(bool condition, string name, List<string> passed)
    { if (!condition) throw new Exception("FAILED: " + name); passed.Add(name); }

    public static object Prepare()
    {
        var passed = new List<string>();
        var mission = Mission.All.OfType<SynchronizedRestartMission>().Single();
        var devices = (RestartDevice[])Field(mission,"_devices");
        Assert(devices.Length == 2 && devices.All(d=>d.IsSpawned), "paired devices spawned", passed);
        for(int side=0;side<2;side++)
        {
            var device=devices[side]; var phone=TelephoneBooth.All.Single(p=>device.BelongsTo(p));
            Assert(Vector3.Distance(device.transform.position, phone.transform.position) < 1.6f, "beside phone " + side, passed);
            Move(device.transform.position-device.transform.forward*1.1f+Vector3.up*.06f,device.transform.position+Vector3.up*1.4f);
            int before=mission.Preparations;
            device.Use(Player,1); device.Use(Player,2);
            Assert(mission.Preparations==before && mission.FirstSide<0, "out of order/restart blocked " + side, passed);
            device.Use(Player,0); device.Use(Player,1);
            Assert(((mission.Preparations>>(side*2))&3)==3, "preparations accepted " + side, passed);
        }
        Move(devices[0].transform.position-devices[0].transform.forward*1.1f+Vector3.up*.06f,devices[0].transform.position+Vector3.up*1.4f);
        devices[0].Use(Player,2);
        Assert(mission.FirstSide==0 && mission.Deadline>NetworkManager.Singleton.ServerTime.Time,"first restart starts window",passed);
        devices[0].Use(Player,2);
        Assert(!mission.IsCompleted,"repeat same side cannot complete",passed);
        return new {passed,count=passed.Count,deadline=mission.Deadline,frame=Time.frameCount};
    }

    public static object AfterTimeout()
    {
        var passed=new List<string>(); var mission=Mission.All.OfType<SynchronizedRestartMission>().Single();
        Assert(mission.FirstSide==-1 && mission.Deadline==0,"timeout resets attempt",passed);
        Assert(mission.Preparations==15,"timeout keeps preparation",passed);
        var devices=(RestartDevice[])Field(mission,"_devices");
        Move(devices[0].transform.position-devices[0].transform.forward*1.1f+Vector3.up*.06f,devices[0].transform.position+Vector3.up*1.4f);
        devices[0].Use(Player,2);
        Assert(mission.FirstSide==0,"retry accepted",passed);
        // Exercise the coordinator's second-identity rule without inventing a real network client.
        var operate=typeof(SynchronizedRestartMission).GetMethod("Operate",BindingFlags.Instance|BindingFlags.NonPublic);
        operate.Invoke(mission,new object[]{1,2,Player.OwnerClientId});
        Assert(!mission.IsCompleted,"one identity cannot press both sides",passed);
        int before=MissionDirector.Instance.Completed;
        operate.Invoke(mission,new object[]{1,2,123456UL});
        Assert(mission.IsCompleted && MissionDirector.Instance.Completed==before+1,"two identity coordinator completion",passed);
        operate.Invoke(mission,new object[]{1,2,123456UL});
        Assert(MissionDirector.Instance.Completed==before+1,"completion once",passed);
        return new {passed,count=passed.Count,note="Coordinator second identity is injected; separate-client RPC remains untested."};
    }

    public static object HoldPhone()
    {
        var device=RestartDevice.All[0]; var booth=TelephoneBooth.All.Single(b=>device.BelongsTo(b));
        Move(booth.transform.TransformPoint(new Vector3(0,.15f,.1f)),booth.transform.position+Vector3.up*1.5f-booth.transform.forward);
        booth.Interact(Player);
        return new {holder=booth.Holder,player=Player.OwnerClientId};
    }

    public static object DeviceView()
    {
        var booth=TelephoneBooth.All.First(b=>b.Holder==Player.OwnerClientId);
        var screen=booth.GetComponentInChildren<TelephoneScreen>(true);
        var focus=(TelephoneDeviceFocus)Field(screen,"_deviceFocus");
        focus.StartWalking();
        return new { walking=focus.Walking, keptReceiver=booth.Holder==Player.OwnerClientId, inputBlocked=FirstPersonPlayerController.InputBlocked };
    }
}
