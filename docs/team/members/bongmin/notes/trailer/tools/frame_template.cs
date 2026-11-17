var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
string log = "";
System.Func<string, UnityEngine.Vector3, float, UnityEngine.GameObject> spawn = (path, pos, yaw) => {
  var a = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
  var g = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(a, scene);
  g.transform.position = pos; g.transform.rotation = UnityEngine.Quaternion.Euler(0, yaw, 0); return g; };
System.Action<UnityEngine.GameObject, string, string, float> pose = (g, ctrlPath, clipName, t) => {
  var c = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.RuntimeAnimatorController>(ctrlPath);
  var an = g.GetComponentInChildren<UnityEngine.Animator>(true);
  var pos = g.transform.position; var rot = g.transform.rotation;
  foreach (var cl in c.animationClips) if (cl.name == clipName) { cl.SampleAnimation(an.gameObject, t); log += "posed " + clipName + " | "; break; }
  g.transform.position = pos; g.transform.rotation = rot;
  foreach (var s in g.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true; };
try {
  spawn("CORRIDOR", UnityEngine.Vector3.zero, 0);
  spawn("Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab", new UnityEngine.Vector3(BOOTHPOS), BOOTHYAW);
  const string PC = "Assets/_Project/Art/Animations/Player/NetworkPlayer.controller";
  const string MC = "Assets/_Project/Art/Animations/Monster/Variants/Monster_SpiderCrab.controller";
  const string PP = "Assets/_Project/Prefabs/Players/BaseWorkerFullGearBoots/BaseWorkerFullGearBootsCharacter.prefab";
  const string MP = "Assets/_Project/Prefabs/Monsters/Variants/Monster_SpiderCrab.prefab";
  ACTORS
  var cgo = new UnityEngine.GameObject("C"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cgo, scene);
  var c = cgo.AddComponent<UnityEngine.Camera>(); c.scene = scene; c.fieldOfView = FOV;
  c.clearFlags = UnityEngine.CameraClearFlags.SolidColor; c.backgroundColor = UnityEngine.Color.black;
  c.transform.position = new UnityEngine.Vector3(CAMPOS); c.transform.LookAt(new UnityEngine.Vector3(CAMLOOK));
  EXTRA
  var rt = new UnityEngine.RenderTexture(1920, 1080, 24); c.targetTexture = rt; UnityEditor.Unsupported.SetOverrideLightingSettings(scene); UnityEngine.RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; UnityEngine.RenderSettings.ambientLight = new UnityEngine.Color(AMB); UnityEngine.RenderSettings.fog = false; try { c.Render(); } finally { UnityEditor.Unsupported.RestoreOverrideLightingSettings(); }
  UnityEngine.RenderTexture.active = rt;
  var t = new UnityEngine.Texture2D(1920, 1080, UnityEngine.TextureFormat.RGB24, false);
  t.ReadPixels(new UnityEngine.Rect(0, 0, 1920, 1080), 0, 0); t.Apply();
  UnityEngine.RenderTexture.active = null; c.targetTexture = null;
  System.IO.File.WriteAllBytes(@"OUT", UnityEngine.ImageConversion.EncodeToPNG(t));
  UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
} finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
return log;
