using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FactoryEscape.Missions;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Run in an isolated Bootstrap Play session through Pipeline run_script.
public static class MissionAimChecks
{
    static readonly List<string> Passed = new();
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static FirstPersonPlayerController Player => NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FirstPersonPlayerController>();
    static Camera View => Player.GetComponentInChildren<Camera>(true);
    static SecurityCodeMission Keypad => Mission.All.OfType<SecurityCodeMission>().First();
    static ValveMission Valve => Mission.All.OfType<ValveMission>().First();
    static InteractionAimGraphic AimGraphic => Object.FindFirstObjectByType<InteractionAimGraphic>();
    static FieldInfo FieldInfo(object instance, string name)
    {
        for (var type = instance.GetType(); type != null; type = type.BaseType)
        {
            var field = type.GetField(name, Private);
            if (field != null) return field;
        }
        throw new Exception("Missing field: " + name);
    }
    static object Field(object instance, string name) => FieldInfo(instance, name).GetValue(instance);
    static void Set(object instance, string name, object value) => FieldInfo(instance, name).SetValue(instance, value);
    static NetworkVariable<T> Variable<T>(object instance, string name) => (NetworkVariable<T>)Field(instance, name);
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAILED: " + message);
        Passed.Add(message);
    }
    static void Aim(Vector3 point)
    {
        var direction = point - View.transform.position;
        Player.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.z));
        Player.FlashlightAimTransform.rotation = Quaternion.LookRotation(direction);
        View.transform.rotation = Quaternion.LookRotation(direction);
        Physics.SyncTransforms();
    }
    static void Position(Vector3 point)
    {
        var character = Player.GetComponent<CharacterController>();
        character.enabled = false;
        Player.transform.position = point;
        character.enabled = true;
        Physics.SyncTransforms();
    }
    static async Task Select(Component control)
    {
        var mission = control.GetComponentInParent<Mission>();
        // Keep the wheel below the shared 40% screen-size bracket cutoff, within E range.
        Position(mission.transform.TransformPoint(new Vector3(0f, .04f, -2.3f)));
        Aim(control.GetComponent<Collider>().bounds.center);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        await Task.Delay(140);
    }
    static void CheckSelection(Component control, string label)
    {
        var collider = control.GetComponent<Collider>();
        Check(ReferenceEquals(Player.FindInteractable(), control), label + " actual E target");
        var graphic = AimGraphic;
        Check(graphic != null && !graphic.raycastTarget, label + " visible nonblocking reticle");
        Check(ReferenceEquals(Field(graphic, "_target"), collider), label + " highlight matches E collider");
        var mesh = graphic.canvasRenderer.GetMesh();
        Check(mesh != null && mesh.vertexCount >= 164, label + " ring and corner brackets are rendered");
        Check(mesh.colors32.Skip(66).Take(66).All(c => c.r == 183 && c.g == 222 && c.b == 98), label + " usable ring is B7DE62");
        Check(mesh.vertices.Take(132).All(v => new Vector2(v.x, v.y).magnitude >= 2.9f), label + " ring center remains hollow");
    }
    static async Task CheckHidden(string label)
    {
        await Task.Delay(120);
        Check(AimGraphic == null, label + " hides reticle");
    }
    static async Task CheckNotSelected(Mission mission, string label)
    {
        await Task.Delay(120);
        var actual = Player.FindInteractionCollider();
        Check(actual == null || actual.GetComponentInParent<Mission>() != mission, label + " excludes the unavailable mission from E selection");
        var shown = AimGraphic != null ? (Collider)Field(AimGraphic, "_target") : null;
        Check(shown == null || shown.GetComponentInParent<Mission>() != mission, label + " removes its highlight");
        Check(shown == actual, label + " preserves the shared highlight of any other available target");
    }

    public static async Task<object> Start()
    {
        Application.runInBackground = true;
        for (int i = 0; i < 120 && NetworkManager.Singleton == null; i++) await Task.Delay(100);
        var net = NetworkManager.Singleton;
        net.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>().SetConnectionData("127.0.0.1", 7794, "127.0.0.1");
        Check(net.StartHost(), "isolated local Host starts");
        UnityEngine.Events.UnityAction<Scene, LoadSceneMode> loaded = null;
        loaded = (scene, mode) =>
        {
            if (scene.name != "Gameplay") return;
            SceneManager.sceneLoaded -= loaded;
            var director = Object.FindFirstObjectByType<MissionDirector>();
            var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MissionSettings>("Assets/_Project/Data/Missions/MissionSettings.asset"));
            var entries = copy.Missions.Where(e => e.Prefab.GetComponent<SecurityCodeMission>() != null || e.Prefab.GetComponent<ValveMission>() != null || e.Prefab.GetComponent<SwitchboardMission>() != null)
                .Select(e => new MissionSettings.Entry { Prefab = e.Prefab, Weight = 1, MaxPerGame = 1, MinPlayers = 1 }).ToArray();
            Set(copy, "_missions", entries);
            Set(director, "_settings", copy);
        };
        SceneManager.sceneLoaded += loaded;
        await Task.Delay(300);
        net.SceneManager.LoadScene("Gameplay", LoadSceneMode.Single);
        for (int i = 0; i < 400 && (net.LocalClient?.PlayerObject == null || !Mission.All.OfType<SecurityCodeMission>().Any() || !Mission.All.OfType<ValveMission>().Any() || !Mission.All.OfType<SwitchboardMission>().Any()); i++) await Task.Delay(100);
        await Task.Delay(700);
        foreach (var monster in Object.FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None)) monster.gameObject.SetActive(false);
        foreach (var elevator in Object.FindObjectsByType<FactoryEscape.Networking.ElevatorSync>(FindObjectsSortMode.None)) { elevator.StopAllCoroutines(); elevator.enabled = false; }
        Player.enabled = false;
        FirstPersonPlayerController.InputBlocked = false;
        Set(Player, "<IsMoving>k__BackingField", false);
        Variable<double>(Keypad, "_nextChange").Value = net.ServerTime.Time + 3600;
        Variable<double>(Valve, "_nextChange").Value = net.ServerTime.Time + 3600;
        return new { keypad = Keypad.name, valve = Valve.name, missions = Mission.All.Count, frame = Time.frameCount };
    }

    public static async Task<object> Run()
    {
        Passed.Clear();
        var saved = GameSettings.Current.Copy();
        var locale = LocalizationSettings.SelectedLocale;
        try
        {
            var buttons = Keypad.GetComponentsInChildren<KeypadButton>();
            Check(buttons.Length == 12, "all twelve keypad controls exist");
            foreach (var button in buttons)
            {
                Variable<FixedString32Bytes>(Keypad, "_input").Value = new FixedString32Bytes("12");
                await Select(button);
                CheckSelection(button, button.name);
                var kind = (KeypadButton.Key)Field(button, "_key");
                string before = Keypad.EnteredCode;
                Check(Player.TryInteract(), button.name + " E is handled");
                string expected = kind == KeypadButton.Key.Clear ? "" : kind == KeypadButton.Key.Digit ? before + (int)Field(button, "_digit") : before;
                Check(Keypad.EnteredCode == expected, button.name + " executes the highlighted key");
            }

            var sample = buttons.First(b => (KeypadButton.Key)Field(b, "_key") == KeypadButton.Key.Digit);
            await Select(sample);
            var remapped = saved.Copy();
            remapped.Keys[(int)GameControlAction.Interact] = KeyCode.F;
            GameSettings.Preview(remapped);
            foreach (var language in new[] { "ko", "en" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.Locales.First(l => l.Identifier.Code.StartsWith(language));
                await Task.Delay(160);
                var text = (TMP_Text)Field(Object.FindFirstObjectByType<HudController>(), "_interactionPrompt");
                Check(text.text.Contains("[F]") && !text.text.Contains("interactionKeypad"), language + " prompt follows remapped key");
                CheckSelection(sample, language + " remapped keypad");
            }
            GameSettings.Preview(saved);

            FirstPersonPlayerController.InputBlocked = true;
            await CheckHidden("blocked input");
            FirstPersonPlayerController.InputBlocked = false;
            await Select(sample);
            Player.GetComponent<MonsterTarget>().IsAlive = false;
            await CheckHidden("dead player");
            Player.GetComponent<MonsterTarget>().IsAlive = true;
            await Select(sample);
            Cursor.lockState = CursorLockMode.None;
            await CheckHidden("unlocked UI cursor");
            await Select(sample);

            Aim(View.transform.position - Keypad.transform.forward * 5f);
            await CheckNotSelected(Keypad, "looking away");
            Position(Keypad.transform.TransformPoint(new Vector3(0, .04f, -6f)));
            Aim(sample.GetComponent<Collider>().bounds.center);
            await CheckNotSelected(Keypad, "outside interaction distance");
            await Select(sample);
            var wall = new GameObject("Temporary aim occluder");
            try
            {
                wall.transform.position = Vector3.Lerp(View.transform.position, sample.GetComponent<Collider>().bounds.center, .5f);
                wall.AddComponent<BoxCollider>().size = new Vector3(3, 3, .25f);
                wall.transform.rotation = Quaternion.LookRotation(sample.GetComponent<Collider>().bounds.center - View.transform.position);
                Physics.SyncTransforms();
                await CheckNotSelected(Keypad, "wall occlusion");
            }
            finally { Object.DestroyImmediate(wall); }

            var enter = buttons.First(b => (KeypadButton.Key)Field(b, "_key") == KeypadButton.Key.Enter);
            Variable<FixedString32Bytes>(Keypad, "_input").Value = new FixedString32Bytes((Keypad.Code == 1111 ? 2222 : 1111).ToString());
            await Select(enter);
            CheckSelection(enter, "incorrect code still permits pressing OK");
            Player.TryInteract();
            Check(Keypad.IsLocked, "wrong code keeps existing lock behavior");
            await CheckNotSelected(Keypad, "locked keypad");
            Variable<double>(Keypad, "_lockedUntil").Value = 0;
            await Select(sample);
            CheckSelection(sample, "unlocked keypad");

            var controls = Valve.GetComponentsInChildren<ValveControl>();
            Check(controls.Length == 3, "all three valve controls exist");
            foreach (var control in controls)
            {
                await Select(control);
                CheckSelection(control, control.Kind.ToString());
                if (control.Kind == ValveMission.Action.Confirm) continue;
                Variable<float>(Valve, "_pressure").Value = 50;
                float before = Valve.Pressure;
                Check(Player.TryInteract(), control.Kind + " E is handled");
                Check(Variable<ulong>(Valve, "_worker").Value == Player.OwnerClientId, control.Kind + " starts the actual valve operation");
                typeof(ValveMission).GetMethod("OnUpdate", Private).Invoke(Valve, null);
                Check(control.Kind == ValveMission.Action.Raise ? Valve.Pressure > before : Valve.Pressure < before, control.Kind + " changes pressure in the selected direction");
                Check(Variable<ulong>(Valve, "_worker").Value == ulong.MaxValue, control.Kind + " releases when the hold key is not pressed");
            }
            var confirm = controls.First(c => c.Kind == ValveMission.Action.Confirm);
            // Freeze server cleanup while simulating a replicated remote worker.
            Valve.enabled = false;
            try
            {
                Variable<ulong>(Valve, "_worker").Value = 9001;
                await Select(confirm);
                await CheckNotSelected(Valve, "valve held by another player");
            }
            finally
            {
                Variable<ulong>(Valve, "_worker").Value = ulong.MaxValue;
                Valve.enabled = true;
            }
            Variable<float>(Valve, "_pressure").Value = Valve.Target + 10;
            await Select(confirm);
            CheckSelection(confirm, "incorrect pressure still permits confirming");
            Player.TryInteract();
            Check(Valve.IsLocked, "wrong pressure keeps existing lock behavior");
            await CheckNotSelected(Valve, "locked valve");
            Variable<double>(Valve, "_lockedUntil").Value = 0;
            await Select(confirm);
            CheckSelection(confirm, "unlocked valve");

            Variable<FixedString32Bytes>(Keypad, "_input").Value = new FixedString32Bytes(Keypad.Code.ToString());
            await Select(enter);
            Player.TryInteract();
            Check(Keypad.IsCompleted, "correct code completes through highlighted OK button");
            await CheckNotSelected(Keypad, "completed keypad");
            Variable<float>(Valve, "_pressure").Value = Valve.Target;
            await Select(confirm);
            Player.TryInteract();
            Check(Valve.IsCompleted, "correct pressure completes through highlighted confirm button");
            await CheckNotSelected(Valve, "completed valve");
            return new { count = Passed.Count, passed = Passed.ToArray(), frame = Time.frameCount };
        }
        finally
        {
            GameSettings.Preview(saved);
            LocalizationSettings.SelectedLocale = locale;
            FirstPersonPlayerController.InputBlocked = false;
            Player.GetComponent<MonsterTarget>().IsAlive = true;
            Variable<ulong>(Valve, "_worker").Value = ulong.MaxValue;
        }
    }

    public static async Task<object> PreviewKeypad()
    {
        await Select(Keypad.GetComponentsInChildren<KeypadButton>().First(b => (KeypadButton.Key)Field(b, "_key") == KeypadButton.Key.Digit && (int)Field(b, "_digit") == 5));
        return new { target = Player.FindInteractionCollider()?.name, frame = Time.frameCount };
    }
    public static async Task<object> PreviewValve()
    {
        await Select(Valve.GetComponentsInChildren<ValveControl>().First(c => c.Kind == ValveMission.Action.Confirm));
        return new { target = Player.FindInteractionCollider()?.name, frame = Time.frameCount };
    }
}
