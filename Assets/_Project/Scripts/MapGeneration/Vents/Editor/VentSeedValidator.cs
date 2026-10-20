using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FactoryEscape.Monster;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Vents.Editor
{
    // Play 없이 Seed별 배치와 NavMesh 진입 가능성을 검사한다.
    // TryGenerate가 씬의 생성물을 지우고 다시 만들기 때문에, 끝나면 씬을 디스크에서 다시 읽어 되돌린다.
    // 씬을 저장하지 않고, 기존 NavMesh 데이터도 건드리지 않는다. 임시 NavMesh는 더했다가 다시 뺀다.
    public static class VentSeedValidator
    {
        private const int FirstSeed = 1;
        private const int LastSeed = 20;
        private const string OutputFolder = "outputs/review/vent-seeds";
        private const float NavSampleRadius = 0.3f;

        // 임시 맵 층 높이 9m의 절반보다 작게 잡아 같은 층 Waypoint만 고른다.
        private const float SameFloorHeight = 4.5f;

        [MenuItem("Tools/PHONE BOOTH/Vents/Validate Seeds With NavMesh")]
        public static void Validate()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                Warn("저장된 씬에서 실행하세요. 검사가 끝나면 씬을 디스크에서 다시 읽습니다.");
                return;
            }

            if (scene.isDirty)
            {
                Warn("저장되지 않은 변경이 있습니다. 저장하거나 되돌린 뒤 다시 실행하세요.");
                return;
            }

            var generator = UnityEngine.Object.FindFirstObjectByType<VentPlacementGenerator>();
            if (generator == null)
            {
                Warn("씬에 VentPlacementGenerator가 없습니다.");
                return;
            }

            var navMeshSource = UnityEngine.Object.FindFirstObjectByType<MonsterSandboxNavMesh>();
            if (navMeshSource == null)
            {
                Warn("씬에 MonsterSandboxNavMesh가 없어 임시 NavMesh를 만들 수 없습니다.");
                return;
            }

            string scenePath = scene.path;
            int originalSeed = generator.Seed;
            var rows = new List<Result>();
            NavMeshDataInstance navMesh = default;
            try
            {
                navMesh = AddTemporaryNavMesh(navMeshSource);
                RunSeeds(generator, rows);
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                // 씬을 다시 읽기 전에 원래 Seed로 되돌린다. 다시 읽기가 막혀도 배치가 그대로 남는다.
                generator.TryGenerate(originalSeed, out _);
                if (navMesh.valid)
                {
                    navMesh.Remove();
                }

                // 저장하지 않고 다시 읽는다. 디스크의 씬 파일은 그대로다.
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }

            Report(rows);
        }

        private static NavMeshDataInstance AddTemporaryNavMesh(MonsterSandboxNavMesh source)
        {
            // 봉민님 컴포넌트의 설정을 읽기만 한다. ApplyModifiedProperties는 호출하지 않는다.
            var serialized = new SerializedObject(source);
            Vector3 buildSize = serialized.FindProperty("_buildSize").vector3Value;

            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                source.transform,
                ~0,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                new List<NavMeshBuildMarkup>(),
                sources
            );
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                sources,
                new Bounds(source.transform.position, buildSize),
                Vector3.zero,
                Quaternion.identity
            );
            return NavMesh.AddNavMeshData(data);
        }

        private static void RunSeeds(VentPlacementGenerator generator, List<Result> rows)
        {
            for (int seed = FirstSeed; seed <= LastSeed; seed++)
            {
                EditorUtility.DisplayProgressBar(
                    "환풍구 Seed 검사",
                    $"Seed {seed} / {LastSeed}",
                    (float)(seed - FirstSeed) / (LastSeed - FirstSeed + 1)
                );

                var result = new Result { Seed = seed };
                if (!generator.TryGenerate(seed, out string report))
                {
                    result.Report = report;
                    rows.Add(result);
                    continue;
                }

                result.Generated = true;
                result.Report = report;

                string signature = generator.CurrentLayoutSignature();
                result.Reproducible =
                    generator.TryGenerate(seed, out _)
                    && string.Equals(
                        signature,
                        generator.CurrentLayoutSignature(),
                        StringComparison.Ordinal
                    );

                MeasurePaths(result);
                rows.Add(result);
            }
        }

        // 괴물이 각 환풍구까지 실제로 걸어갈 수 있는지 본다.
        // 다른 층 환풍구 사이는 Warp로 이동하므로 NavMesh 경로가 없는 것이 정상이고, 검사하지 않는다.
        private static void MeasurePaths(Result result)
        {
            VentModule[] vents = UnityEngine.Object.FindObjectsByType<VentModule>(
                FindObjectsSortMode.None
            );
            MonsterWaypoint[] waypoints = UnityEngine.Object.FindObjectsByType<MonsterWaypoint>(
                FindObjectsSortMode.None
            );
            result.Vents = vents.Length;

            var failures = new List<string>();
            foreach (VentModule vent in vents)
            {
                Vector3 access = vent.MonsterAccessPosition;
                if (!NavMesh.SamplePosition(access, out _, NavSampleRadius, NavMesh.AllAreas))
                {
                    result.OffNavMesh++;
                    failures.Add($"{vent.name}: 진입 지점이 NavMesh 밖");
                    continue;
                }

                foreach (MonsterWaypoint waypoint in waypoints)
                {
                    if (Mathf.Abs(waypoint.Position.y - access.y) > SameFloorHeight)
                    {
                        continue;
                    }

                    result.PathsChecked++;
                    NavMeshPathStatus status = DescribePath(waypoint.Position, access);
                    if (status == NavMeshPathStatus.PathComplete)
                    {
                        result.PathComplete++;
                    }
                    else
                    {
                        result.PathBroken++;
                        failures.Add($"{waypoint.name} -> {vent.name}: {status}");
                    }
                }
            }

            result.PathFailures = failures;
        }

        private static NavMeshPathStatus DescribePath(Vector3 from, Vector3 to)
        {
            if (
                !NavMesh.SamplePosition(from, out NavMeshHit start, 1f, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(
                    to,
                    out NavMeshHit end,
                    NavSampleRadius,
                    NavMesh.AllAreas
                )
            )
            {
                return NavMeshPathStatus.PathInvalid;
            }

            var path = new NavMeshPath();
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            return path.status;
        }

        private static void Report(List<Result> rows)
        {
            int passed = rows.Count(r => r.IsPass);
            var builder = new StringBuilder();
            int failed = rows.Count - passed;
            builder.AppendLine(
                $"[VentSeeds] Seed {FirstSeed}~{LastSeed} 검사: 통과 {passed} / 실패 {failed}"
            );
            builder.AppendLine("  seed  배치  재현  환풍구  NavMesh밖  경로완전/검사  비고");
            foreach (Result row in rows)
            {
                builder.AppendLine(
                    $"  {row.Seed, 4}  {(row.Generated ? "OK" : "FAIL"), 4}  "
                        + $"{(row.Reproducible ? "OK" : "--"), 4}  {row.Vents, 6}  "
                        + $"{row.OffNavMesh, 9}  {row.PathComplete, 7}/{row.PathsChecked, -5}  "
                        + $"{row.Note}"
                );
            }

            builder.AppendLine(
                "  미검증: 층간 환풍구 경로는 Warp 이동이라 NavMesh 경로가 없는 것이 정상입니다."
            );
            builder.AppendLine(
                "  미검증: 실제 Play 동작(왕복, 장시간 안정성)은 VentTravelProbe로 확인하세요."
            );

            string csv = WriteCsv(rows);
            if (csv != null)
            {
                builder.AppendLine($"  기록 파일: {csv}");
            }

            string text = builder.ToString();
            if (passed == rows.Count && rows.All(r => r.OffNavMesh == 0 && r.PathBroken == 0))
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text);
            }
        }

        private static string WriteCsv(List<Result> rows)
        {
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string folder = Path.Combine(projectRoot, OutputFolder);
                Directory.CreateDirectory(folder);
                string path = Path.Combine(
                    folder,
                    $"vent-seeds-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
                );
                var builder = new StringBuilder();
                builder.AppendLine(
                    "seed,generated,reproducible,vents,offNavMesh,pathComplete,"
                        + "pathBroken,pathsChecked,report,pathFailures"
                );
                foreach (Result row in rows)
                {
                    builder.AppendLine(
                        string.Join(
                            ",",
                            row.Seed.ToString(CultureInfo.InvariantCulture),
                            row.Generated ? "1" : "0",
                            row.Reproducible ? "1" : "0",
                            row.Vents.ToString(CultureInfo.InvariantCulture),
                            row.OffNavMesh.ToString(CultureInfo.InvariantCulture),
                            row.PathComplete.ToString(CultureInfo.InvariantCulture),
                            row.PathBroken.ToString(CultureInfo.InvariantCulture),
                            row.PathsChecked.ToString(CultureInfo.InvariantCulture),
                            Quote(row.Report),
                            Quote(string.Join(" | ", row.PathFailures))
                        )
                    );
                }

                File.WriteAllText(path, builder.ToString());
                return path;
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"[VentSeeds] CSV를 쓰지 못했습니다: {exception.Message}");
                return null;
            }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\n", " ").Replace("\"", "\"\"") + "\"";
        }

        private static void Warn(string message)
        {
            EditorUtility.DisplayDialog("환풍구 Seed 검사", message, "확인");
            Debug.LogWarning($"[VentSeeds] {message}");
        }

        private sealed class Result
        {
            public int Seed;
            public bool Generated;
            public bool Reproducible;
            public int Vents;
            public int OffNavMesh;
            public int PathComplete;
            public int PathBroken;
            public int PathsChecked;
            public string Report = string.Empty;
            public List<string> PathFailures = new List<string>();

            public bool IsPass => Generated && Reproducible && OffNavMesh == 0 && PathBroken == 0;

            public string Note =>
                IsPass
                    ? string.Empty
                    : string.Join(" | ", PathFailures.Take(2).DefaultIfEmpty(Report));
        }
    }
}
