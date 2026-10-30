using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RepairVerification
{
    public static object Boot(string feature)
    {
        var listeners = (Delegate)typeof(SceneManager).GetField("sceneLoaded", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        foreach (var listener in listeners?.GetInvocationList() ?? Array.Empty<Delegate>())
        {
            if (listener.Method.DeclaringType.FullName.Contains("RepairVerification"))
                SceneManager.sceneLoaded -= (UnityEngine.Events.UnityAction<Scene, LoadSceneMode>)listener;
        }
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "Gameplay") return;
            var director = UnityEngine.Object.FindFirstObjectByType<MissionDirector>();
            var copy = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<MissionSettings>(
                "Assets/_Project/Data/Missions/MissionSettings.asset"));
            var entry = copy.Missions.First(e => e.Prefab.name.Contains(feature));
            var selected = new MissionSettings.Entry { Prefab = entry.Prefab, Weight = 1, MaxPerGame = 1, MinPlayers = 1 };
            typeof(MissionSettings).GetField("_missions", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(copy, new[] { selected });
            typeof(MissionDirector).GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(director, copy);
        };
        return NetworkManager.Singleton.SceneManager.LoadScene("Gameplay", LoadSceneMode.Single).ToString();
    }

    public static object Inspect()
    {
        foreach (var monster in UnityEngine.Object.FindObjectsByType<FactoryEscape.Monster.MonsterBrain>(FindObjectsSortMode.None))
            monster.gameObject.SetActive(false);
        return new { frame = Time.frameCount, scene = SceneManager.GetActiveScene().name,
            player = NetworkManager.Singleton.LocalClient.PlayerObject != null,
            missions = Mission.All.Select(m => new { type=m.GetType().Name, position=m.transform.position.ToString(), completed=m.IsCompleted }).ToArray(),
            phones = FactoryEscape.Telephone.TelephoneBooth.All.Count,
            completed = MissionDirector.Instance != null ? MissionDirector.Instance.Completed : -1 };
    }

    public static object ReadField(object target, string name)
    {
        return target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    public static void MovePlayer(Vector3 position, Vector3 look)
    {
        var player = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false; player.transform.position = position; cc.enabled = true;
        var direction = look - (position + Vector3.up * 1.5f);
        player.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.z));
        var camera = player.GetComponentInChildren<Camera>(true);
        camera.transform.rotation = Quaternion.LookRotation(direction);
        Physics.SyncTransforms();
    }
}
