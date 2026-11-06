using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public static class SwitchboardChecks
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

    public static object Wiring()
    {
        var passed = new List<string>();
        var mission = Mission.All.OfType<SwitchboardMission>().Single();
        var panels = (SwitchboardPanel[])Field(mission, "_panels");
        var answers = (int[,])Field(mission, "_answers");
        int before = MissionDirector.Instance.Completed;
        Assert(panels.Length == 2 && panels.All(p => p.IsSpawned), "two panels spawned", passed);
        Assert(panels[0].transform.position.y != panels[1].transform.position.y, "separate floors", passed);
        for (int side = 0; side < 2; side++)
        {
            Assert(Enumerable.Range(0, 4).Select(w => answers[side,w]).Distinct().Count() == 4, "unique sockets " + side, passed);
            Assert(Enumerable.Range(0, 4).All(w => answers[side,w] >= 1 && answers[side,w] <= 6), "range 1..6 " + side, passed);
            var panel = panels[side];
            Move(panel.transform.position - panel.transform.forward * 1.25f + Vector3.up * 0.05f, panel.transform.position + Vector3.up * 1.4f);
            Assert(!panel.CanUse(Player,false,answers[side,0]-1), "socket requires held plug " + side, passed);
            panel.Use(Player,true,0);
            Assert(panel.HeldWire==0 && panel.Holder==Player.OwnerClientId, "server owns held plug " + side, passed);
            panel.Use(Player,true,0);
            Assert(panel.HeldWire==-1, "same wire returns plug " + side, passed);
            panel.Use(Player, true, 0); panel.Use(Player, false, answers[side,0] - 1);
            Assert(panel.HeldWire==-1, "connection releases held plug " + side, passed);
            var connected = (NetworkVariable<int>)Field(panel, "_connected");
            Assert((connected.Value & 7) == answers[side,0], "correct wire accepted " + side, passed);
            int saved = connected.Value;
            int wrong = answers[side,1] % 6 + 1;
            panel.Use(Player, true, 1); panel.Use(Player, false, wrong - 1);
            Assert(panel.Locked && connected.Value == saved, "wrong locks, preserves progress " + side, passed);
            Assert(panel.HeldWire==-1, "wrong port returns plug " + side, passed);
            Assert(answers[side,0] == (connected.Value & 7), "answer unchanged after wrong " + side, passed);
            panel.Use(Player, true, 1); panel.Use(Player, false, answers[side,1] - 1);
            Assert(connected.Value == saved, "locked input rejected " + side, passed);
            ((NetworkVariable<double>)Field(panel,"_lockedUntil")).Value = 0;
            Move(panel.transform.position - panel.transform.forward * 15f, panel.transform.position + Vector3.up);
            panel.Use(Player, true, 1); panel.Use(Player, false, answers[side,1] - 1);
            Assert(connected.Value == saved, "remote input rejected " + side, passed);
            Move(panel.transform.position - panel.transform.forward * 1.25f + Vector3.up * 0.05f, panel.transform.position + Vector3.up * 1.4f);
            for (int wire = 1; wire < 4; wire++) { panel.Use(Player,true,wire); panel.Use(Player,false,answers[side,wire]-1); }
            Assert(panel.Repaired, "panel restored " + side, passed);
            Assert(mission.IsCompleted == (side == 1), "both panels needed " + side, passed);
        }
        Assert(MissionDirector.Instance.Completed == before + 1, "one common completion", passed);
        typeof(SwitchboardMission).GetMethod("CheckComplete", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(mission,null);
        Assert(MissionDirector.Instance.Completed == before + 1, "completion idempotent", passed);
        return new { passed, count = passed.Count, frame=Time.frameCount };
    }

    public static object PickNote()
    {
        var note = SwitchboardNote.All[0];
        Move(note.transform.position - note.transform.forward * 0.9f - Vector3.up * 0.5f, note.transform.position);
        note.Interact(Player);
        return new { note.Collected, phoneCount = TelephoneBooth.All.Count };
    }

    public static object ShowPanel()
    {
        var mission = Mission.All.OfType<SwitchboardMission>().Single();
        var panel = ((SwitchboardPanel[])Field(mission,"_panels"))[0];
        Move(panel.transform.position - panel.transform.forward * 2f + Vector3.up * .05f, panel.transform.position + Vector3.up * 1.25f);
        return panel.name;
    }

    public static object HoldPhone(bool assigned)
    {
        foreach (var held in TelephoneBooth.All) { if (held.Holder == Player.OwnerClientId) held.Interact(Player); }
        var note = SwitchboardNote.All[0];
        var booth = TelephoneBooth.All.First(b => note.BelongsTo(b) == assigned);
        Move(booth.transform.TransformPoint(new Vector3(0,0.15f,0.1f)), booth.transform.position + Vector3.up * 1.5f - booth.transform.forward);
        booth.Interact(Player);
        return new { assigned, holder = booth.Holder, player = Player.OwnerClientId, booth.Floor, screenOnRoot = booth.GetComponent<TelephoneScreen>() != null };
    }

    public static object RequestNote()
    {
        var held = TelephoneBooth.All.First(b=>b.Holder == Player.OwnerClientId);
        var screen = held.GetComponentInChildren<TelephoneScreen>(true);
        var memo = (TelephoneMemoView)Field(screen,"_memo");
        ((GameObject)Field(memo,"_content")).SetActive(true);
        ((TMP_Text)Field(memo,"_text")).text = "EMPTY";
        SwitchboardNote.All[0].RequestRead(held);
        return new { text = ((TMP_Text)Field(memo,"_text")).text, assigned=SwitchboardNote.All[0].BelongsTo(held) };
    }
}
