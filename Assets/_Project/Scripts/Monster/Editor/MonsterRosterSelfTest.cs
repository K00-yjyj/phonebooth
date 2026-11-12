using System.Text;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    // 괴물 선택·추격·공격 비율을 서버와 같은 함수로 검증한다. 고정 시드라 실행할 때마다 같은 결과가 나와야 한다.
    // 실패하면 Debug.LogError를 남기고 false를 돌려준다(Unity 테스트 패키지가 없어 메뉴·eval로 돌린다).
    public static class MonsterRosterSelfTest
    {
        private const int Seed = 563;
        private const int Samples = 200000;

        // 표본 20만 개의 표준오차는 13.33%에서 약 0.08%p라 허용 오차 0.5%p면 우연히 실패하지 않는다.
        private const float Tolerance = 0.005f;

        [MenuItem("Factory Escape/Monster/Run Roster Self Test")]
        public static void RunFromMenu()
        {
            Debug.Log(Run());
        }

        public static string Run()
        {
            var roster = MonsterRoster.Load();
            var report = new StringBuilder();
            bool passed = roster != null && roster.Count == 7;
            report.AppendLine($"roster entries={(roster != null ? roster.Count : 0)}");
            if (roster != null)
            {
                passed &= CheckRound(roster, 0, new[] { 1f, 0f, 0f, 0f, 0f, 0f, 0f }, report);
                float variant = 0.8f / 6f;
                var later = new[] { 0.2f, variant, variant, variant, variant, variant, variant };
                passed &= CheckRound(roster, 1, later, report);
                passed &= CheckRound(roster, 4, later, report);
                passed &= CheckFixedSeed(roster, report);
            }

            passed &= CheckMotion("chase", 0.4f, 1, new[] { 0.6f, 0.4f }, report);
            passed &= CheckMotion("attack", 0.35f, 1, new[] { 0.65f, 0.35f }, report);
            passed &= CheckMotion(
                "attack(2 special)",
                0.35f,
                2,
                new[] { 0.65f, 0.175f, 0.175f },
                report
            );
            passed &= CheckMotion("attack(no special)", 0.35f, 0, new[] { 1f }, report);
            report.Insert(0, passed ? "PASS\n" : "FAIL\n");
            if (!passed)
            {
                Debug.LogError(report.ToString());
            }

            return report.ToString();
        }

        private static bool CheckRound(
            MonsterRoster roster,
            int completed,
            float[] expected,
            StringBuilder report
        )
        {
            var random = new System.Random(Seed + completed);
            var counts = new int[roster.Count];
            for (int i = 0; i < Samples; i++)
            {
                counts[roster.PickIndex(completed, random.NextDouble())]++;
            }

            bool ok = true;
            report.Append($"round {completed + 1}:");
            for (int i = 0; i < counts.Length; i++)
            {
                float rate = counts[i] / (float)Samples;
                ok &= Mathf.Abs(rate - expected[i]) <= Tolerance;
                ok &= Mathf.Abs(roster.Chance(i, completed) - expected[i]) <= 0.0001f;
                report.Append($" {roster[i].Prefab.name}={rate * 100f:F2}%");
            }

            report.AppendLine(ok ? " ok" : " MISMATCH");
            return ok;
        }

        // 같은 시드는 같은 괴물 순서를 낸다. 서버가 같은 입력이면 같은 결과를 내는지 확인한다.
        private static bool CheckFixedSeed(MonsterRoster roster, StringBuilder report)
        {
            string first = Sequence(roster);
            string second = Sequence(roster);
            bool ok =
                first == second
                && roster.PickIndex(0, 0.999) == 0
                && roster.PickIndex(1, 0d) == 0
                && roster.PickIndex(1, 0.21) == 1
                && roster.PickIndex(1, 0.999) == 6;
            report.AppendLine($"fixed seed {Seed}: {first} {(ok ? "ok" : "MISMATCH")}");
            return ok;
        }

        private static string Sequence(MonsterRoster roster)
        {
            var random = new System.Random(Seed);
            var builder = new StringBuilder();
            for (int round = 0; round < 10; round++)
            {
                builder.Append(roster.PickIndex(round, random.NextDouble()));
            }

            return builder.ToString();
        }

        private static bool CheckMotion(
            string label,
            float chance,
            int count,
            float[] expected,
            StringBuilder report
        )
        {
            var random = new System.Random(Seed);
            var counts = new int[count + 1];
            for (int i = 0; i < Samples; i++)
            {
                counts[
                    MonsterVariantMotion.Roll(
                        chance,
                        count,
                        random.NextDouble(),
                        random.NextDouble()
                    )
                ]++;
            }

            bool ok = true;
            report.Append($"{label}:");
            for (int i = 0; i < counts.Length; i++)
            {
                float rate = counts[i] / (float)Samples;
                ok &= Mathf.Abs(rate - expected[i]) <= Tolerance;
                report.Append($" {(i == 0 ? "normal" : "special" + i)}={rate * 100f:F2}%");
            }

            report.AppendLine(ok ? " ok" : " MISMATCH");
            return ok;
        }
    }
}
