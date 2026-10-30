using System;
using System.Linq;
using System.Reflection;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

public static class SwitchboardArtChecks
{
    static object Field(object target,string name) => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    public static object Targeting()
    {
        var player=NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
        var camera=player.GetComponentInChildren<Camera>(true);
        var results=new System.Collections.Generic.List<string>();
        foreach(var panel in UnityEngine.Object.FindObjectsByType<SwitchboardPanel>(FindObjectsSortMode.None))
        {
            var connected=(NetworkVariable<int>)Field(panel,"_connected");
            int previous=connected.Value;
            var held=(NetworkVariable<int>)Field(panel,"_heldWire");
            var holder=(NetworkVariable<ulong>)Field(panel,"_holder");
            int previousHeld=held.Value;
            ulong previousHolder=holder.Value;
            try
            {
                connected.Value=0;
                held.Value=-1; holder.Value=ulong.MaxValue;
                var cc=player.GetComponent<CharacterController>(); cc.enabled=false;
                player.transform.position=panel.transform.TransformPoint(new Vector3(0,.12f,-1.15f));
                cc.enabled=true;
                camera.transform.position=panel.transform.TransformPoint(new Vector3(0,1.65f,-1.15f));
                Physics.SyncTransforms();
                panel.Use(player,true,0);
                foreach(var control in panel.GetComponentsInChildren<SwitchboardControl>())
                {
                    var collider=control.GetComponent<Collider>();
                    camera.transform.LookAt(collider.bounds.center);
                    var target=InteractionTargeting.FindTarget(player,camera);
                    if(target!=collider) throw new Exception(panel.name+" / "+control.name+" selected "+(target==null?"nothing":target.name));
                    results.Add(panel.name+" / "+control.name);
                }
            }
            finally
            {
                connected.Value=previous;
                held.Value=previousHeld;
                holder.Value=previousHolder;
            }
        }
        return new {count=results.Count,passed=results};
    }
}
